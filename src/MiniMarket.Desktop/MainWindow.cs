using System.Text.Json;
using MiniMarket.Infrastructure.Devices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MiniMarket.Desktop;

internal sealed class MainWindow : Form
{
    private readonly Uri address;
    private readonly string secret;
    private readonly string dataDirectory;
    private readonly DesktopErrorLog log;
    private readonly WebView2 view = new() { Dock = DockStyle.Fill };
    private readonly NotifyIcon tray;
    private readonly System.Windows.Forms.Timer activationTimer = new() { Interval = 300 };
    private readonly Icon marketIcon;
    private readonly ScannerRegistration scanner;
    private readonly ReleaseUpdates updates;
    private readonly ReceiptPrinter receiptPrinter = new();
    private readonly WindowsPrinterStatusService printers = new();
    private readonly System.Windows.Forms.Timer scannerTimer = new() { Interval = 25000 };
    private string? registration;
    private nint scanDevice;
    private int scanKeys;
    private long lastScanKey;
    private bool fullscreen;
    private FormWindowState previousState;
    public bool RestartRequested { get; private set; }

    public MainWindow(Uri address, string secret, string dataDirectory, EventWaitHandle activation, DesktopErrorLog log)
    {
        this.address = address;
        this.secret = secret;
        this.dataDirectory = dataDirectory;
        this.log = log;
        scanner = new ScannerRegistration(dataDirectory);
        updates = new ReleaseUpdates(dataDirectory);
        FormClosed += (_, _) => { if (!RestartRequested) updates.OnExit(); };
        scannerTimer.Tick += (_, _) => FinishRegistration(null, "No se recibió la lectura. Verifica que el escáner envíe Enter.");

        Text = "YOVI Market";
        using var iconStream = typeof(MainWindow).Assembly.GetManifestResourceStream("MiniMarket.ico")!;
        marketIcon = new Icon(iconStream);
        Icon = marketIcon;
        Width = 1360;
        Height = 900;
        MinimumSize = new Size(720, 520);
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(view);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir YOVI Market", null, (_, _) => ShowWindow());
        menu.Items.Add("Pantalla completa (F11)", null, (_, _) => { ShowWindow(); ToggleFullscreen(); });
        menu.Items.Add("Reiniciar", null, (_, _) => RequestRestart());
        menu.Items.Add("Salir", null, (_, _) => Close());
        tray = new NotifyIcon { Text = Text, Icon = marketIcon, Visible = true, ContextMenuStrip = menu };
        tray.DoubleClick += (_, _) => ShowWindow();
        Resize += (_, _) => { if (WindowState == FormWindowState.Minimized) Hide(); };
        activationTimer.Tick += (_, _) => { if (activation.WaitOne(0)) ShowWindow(); };
        activationTimer.Start();
        Shown += InitializeView;
    }

    private async void InitializeView(object? sender, EventArgs args)
    {
        try
        {
            var profile = Path.Combine(dataDirectory, "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: profile);
            await view.EnsureCoreWebView2Async(environment);
            var browser = view.CoreWebView2;
            browser.Settings.AreDevToolsEnabled = false;
            browser.Settings.AreBrowserAcceleratorKeysEnabled = false;
            browser.Settings.IsStatusBarEnabled = false;
            browser.NavigationStarting += (_, navigation) =>
            {
                navigation.Cancel = !IsLocal(navigation.Uri);
                if (!navigation.Cancel && registration is not null)
                    FinishRegistration(null, "Registro cancelado.");
            };
            browser.NewWindowRequested += (_, request) => request.Handled = true;
            browser.PermissionRequested += (_, permission) => permission.State = CoreWebView2PermissionState.Deny;
            browser.ProcessFailed += (_, error) => log.Write($"WebView2: {error.ProcessFailedKind}");
            browser.WebMessageReceived += (_, message) =>
            {
                if (!IsLocal(message.Source)) return;
                if (message.WebMessageAsJson == "\"fullscreen\"") BeginInvoke(ToggleFullscreen);
                if (message.WebMessageAsJson == "\"restart\"") BeginInvoke(RequestRestart);
                if (message.WebMessageAsJson.StartsWith('{')) HandleDeviceMessage(message.WebMessageAsJson, message.Source);
            };
            var cookie = browser.CookieManager.CreateCookie(Program.SessionCookie, secret, address.Host, "/");
            cookie.IsHttpOnly = true;
            cookie.SameSite = CoreWebView2CookieSameSiteKind.Strict;
            browser.CookieManager.AddOrUpdateCookie(cookie);
            await browser.AddScriptToExecuteOnDocumentCreatedAsync("""
                window.addEventListener('keydown', event => {
                  if (event.key === 'F11' && !event.repeat) {
                    event.preventDefault();
                    window.chrome.webview.postMessage('fullscreen');
                  }
                });
                """);
            browser.CookieManager.DeleteCookies(MiniMarket.API.StoreAccess.Cookie, address.AbsoluteUri);
            browser.Navigate(new Uri(address, "login.html").AbsoluteUri);
            if (updates.Enabled) _ = updates.CheckAsync(false);
        }
        catch (Exception error) when (!IsDisposed)
        {
            log.Write(error.ToString());
            MessageBox.Show("No se pudo abrir la interfaz. Revisa el registro de MiniMarket.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    private async void HandleDeviceMessage(string json, string source)
    {
        string? id = null;
        try
        {
            using var document = JsonDocument.Parse(json);
            var request = document.RootElement;
            id = request.GetProperty("id").GetString();
            if (!Guid.TryParse(id, out _)) return;
            var type = request.GetProperty("type").GetString();
            if (type is "devices.register" or "devices.serial" or "devices.clear" &&
                new Uri(source).AbsolutePath != "/settings.html") return;
            switch (type)
            {
                case "updates.status":
                    Reply(id, new { updates.Enabled, updates.VersionLabel });
                    break;
                case "updates.configure":
                    if (new Uri(source).AbsolutePath != "/settings.html") return;
                    updates.Configure(request.GetProperty("enabled").GetBoolean());
                    Reply(id, new { updates.Enabled });
                    break;
                case "updates.check":
                    if (new Uri(source).AbsolutePath != "/settings.html") return;
                    Reply(id, await updates.CheckAsync(true));
                    break;
                case "receipt.print":
                    var origin = new Uri(source).AbsolutePath;
                    if (origin is not ("/pos.html" or "/sales.html" or "/settings.html") ||
                        !IsLocal(view.CoreWebView2.Source) || new Uri(view.CoreWebView2.Source).AbsolutePath != origin ||
                        json.Length > 3_000_000)
                        throw new InvalidOperationException("Vuelve a abrir el recibo antes de imprimir.");
                    await receiptPrinter.PrintAsync(view.CoreWebView2, request);
                    Reply(id, new { submitted = true });
                    break;
                case "devices.printers":
                    var result = await Task.Run(() => printers.GetPrintersAsync());
                    Reply(id, result);
                    break;
                case "devices.scanner":
                    Reply(id, scanner.Status());
                    break;
                case "devices.ports":
                    Reply(id, ScannerRegistration.Ports());
                    break;
                case "devices.register":
                    if (registration is not null || !ScannerRegistration.SetCapture(Handle, true))
                        throw new InvalidOperationException("No se pudo iniciar el registro del escáner.");
                    registration = id;
                    scanKeys = 0;
                    scannerTimer.Start();
                    break;
                case "devices.serial":
                    scanner.SaveSerial(request.GetProperty("port").GetString() ?? "");
                    Reply(id, scanner.Status());
                    break;
                case "devices.clear":
                    scanner.Clear();
                    Reply(id, scanner.Status());
                    break;
            }
        }
        catch (Exception error)
        {
            if (IsDisposed) return;
            log.Write(error.ToString());
            Reply(id, null, error is InvalidOperationException
                ? error.Message : "Windows no pudo consultar o guardar el dispositivo.");
        }
    }

    private void Reply(string? id, object? value, string? error = null)
    {
        if (IsDisposed || view.IsDisposed || view.CoreWebView2 is not { } browser || !IsLocal(browser.Source)) return;
        browser.PostWebMessageAsJson(JsonSerializer.Serialize(new { id, value, error },
            new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x00FF && registration is not null && ScannerRegistration.IsActiveWindow(Handle) &&
            ScannerRegistration.ReadKeyboardEvent(message.LParam) is { } key)
        {
            var now = Environment.TickCount64;
            if (scanDevice != key.Device || now - lastScanKey > 400) scanKeys = 0;
            scanDevice = key.Device;
            lastScanKey = now;
            if (key.Enter)
            {
                if (scanKeys >= 3 && ScannerRegistration.DevicePath(key.Device) is { } path)
                    FinishRegistration(path, null);
                scanKeys = 0;
            }
            else scanKeys++;
        }
        base.WndProc(ref message);
    }

    private void FinishRegistration(string? path, string? error)
    {
        if (registration is not { } id) return;
        registration = null;
        scannerTimer.Stop();
        ScannerRegistration.SetCapture(Handle, false);
        try
        {
            if (path is not null) scanner.SaveKeyboard(path);
            Reply(id, error is null ? scanner.Status() : null, error);
        }
        catch (Exception exception)
        {
            log.Write(exception.ToString());
            Reply(id, null, exception is InvalidOperationException
                ? exception.Message : "No se pudo guardar el escáner.");
        }
    }

    private bool IsLocal(string url) => Uri.TryCreate(url, UriKind.Absolute, out var target) &&
        target.Scheme == address.Scheme && target.Host == address.Host && target.Port == address.Port;

    private void ShowWindow()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (keyData != Keys.F11) return base.ProcessCmdKey(ref message, keyData);
        ToggleFullscreen();
        return true;
    }

    private void ToggleFullscreen()
    {
        if (!fullscreen)
        {
            previousState = WindowState;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = previousState;
        }

        fullscreen = !fullscreen;
    }

    private void RequestRestart()
    {
        RestartRequested = true;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (registration is not null) FinishRegistration(null, "Registro cancelado.");
            scannerTimer.Dispose();
            activationTimer.Dispose();
            tray.Visible = false;
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
        }
        base.Dispose(disposing);
        if (disposing) marketIcon.Dispose();
    }
}
