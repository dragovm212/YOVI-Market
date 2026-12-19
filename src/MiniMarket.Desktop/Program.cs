using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Core;
using MiniMarket.API;
using WindowsApplication = System.Windows.Forms.Application;

namespace MiniMarket.Desktop;

internal static class Program
{
    internal static readonly Uri Address = new("http://127.0.0.1:17836/");
    internal const string SessionCookie = "MiniMarket.DesktopSession";

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var user = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
        var instance = $"Local\\MiniMarket.{user}";
        using var activation = new EventWaitHandle(false, EventResetMode.AutoReset, instance + ".Activate");
        using var mutex = new Mutex(true, instance, out var first);
        if (!first)
        {
            activation.Set();
            return;
        }

        var dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiniMarket");
        using var log = new DesktopErrorLog(Path.Combine(dataDirectory, "logs"));
        WindowsApplication.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        WindowsApplication.ThreadException += (_, args) =>
        {
            log.Write(args.Exception.ToString());
            MessageBox.Show("Ocurrió un error. Revisa el registro de MiniMarket.", "YOVI Market", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        try
        {
            Directory.CreateDirectory(dataDirectory);
            CoreWebView2Environment.GetAvailableBrowserVersionString();
            bool restart;
            do
            {
                var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                var host = Task.Run(() => StartHostAsync(dataDirectory, secret, log)).GetAwaiter().GetResult();
                try
                {
                    using var window = new MainWindow(Address, secret, dataDirectory, activation, log);
                    WindowsApplication.Run(window);
                    restart = window.RestartRequested;
                }
                finally
                {
                    Task.Run(async () =>
                    {
                        try { await host.StopAsync(); }
                        finally { await host.DisposeAsync(); }
                    }).GetAwaiter().GetResult();
                }
            } while (restart);
        }
        catch (Exception error)
        {
            log.Write(error.ToString());
            var message = error is WebView2RuntimeNotFoundException
                ? "Instala Microsoft Edge WebView2 Runtime y vuelve a abrir MiniMarket."
                : $"MiniMarket no pudo iniciar. Revisa el registro en {log.FilePath}.";
            MessageBox.Show(message, "YOVI Market", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static async Task<WebApplication> StartHostAsync(string dataDirectory, string secret, DesktopErrorLog log)
    {
        var network = new MarketNetwork(dataDirectory, AppContext.BaseDirectory);
        var options = new WebApplicationOptions
        {
            ApplicationName = typeof(MiniMarketHost).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory
        };
        WebApplication app;
        if (network.Options.Role == "caja")
        {
            app = NetworkHost.CreateRegister(options, network, secret, log);
        }
        else
        {
            var certificate = network.Options.Role == "principal" ? network.LoadCertificate() : null;
            app = await MiniMarketHost.CreateAsync(options, builder =>
            {
                builder.Services.AddSingleton<IGeminiVault>(new WindowsGeminiVault(dataDirectory));
                builder.WebHost.ConfigureKestrel(kestrel =>
                {
                    kestrel.Listen(System.Net.IPAddress.Loopback, Address.Port);
                    if (certificate is not null)
                        kestrel.Listen(System.Net.IPAddress.Any, MarketNetwork.Port, listen => listen.UseHttps(certificate));
                });
                builder.Configuration["ConnectionStrings:MiniMarket"] =
                    new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                    {
                        DataSource = Path.Combine(dataDirectory, "minimarket.db")
                    }.ConnectionString;
                builder.Logging.ClearProviders();
                builder.Logging.AddProvider(log);
            }, host => NetworkHost.Protect(host, network, secret));
            NetworkHost.ConfigureLocalEndpoints(app, network);
            app.Lifetime.ApplicationStopped.Register(() => certificate?.Dispose());
        }
        try
        {
            await app.StartAsync();
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }
}
