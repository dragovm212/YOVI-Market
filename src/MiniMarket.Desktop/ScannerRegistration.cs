using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace MiniMarket.Desktop;

internal sealed class ScannerRegistration(string dataDirectory)
{
    private string FilePath => Path.Combine(dataDirectory, "scanner.json");
    private ScannerDevice? Device => File.Exists(FilePath)
        ? JsonSerializer.Deserialize<ScannerDevice>(File.ReadAllText(FilePath))
        : null;

    public object Status()
    {
        var device = Device;
        if (device is null) return new { state = "unknown", label = "Sin registrar", detail = "Registra tu escáner en Configuración." };
        var present = device.Kind == "serial"
            ? Ports().Contains(device.Id, StringComparer.OrdinalIgnoreCase)
            : KeyboardPaths().Contains(device.Id, StringComparer.OrdinalIgnoreCase);
        return new
        {
            state = present ? "ready" : "error",
            label = present ? "Detectado" : "Desconectado",
            detail = present
                ? $"Windows detecta {device.Label}. Prueba una lectura para comprobar el funcionamiento."
                : $"Windows ya no detecta {device.Label}. Revisa la conexión o vuelve a registrarlo."
        };
    }

    public static string[] Ports()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
        return key?.GetValueNames().Select(name => key.GetValue(name) as string).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray() ?? [];
    }

    public void SaveSerial(string port)
    {
        if (!Ports().Contains(port, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Windows no detecta ese puerto.");
        Save(new ScannerDevice("serial", port, $"el puerto {port}"));
    }

    public void SaveKeyboard(string path)
    {
        if (!path.Contains("VID_", StringComparison.OrdinalIgnoreCase) ||
            !path.Contains("PID_", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El dispositivo no expone una identificación USB compatible.");
        Save(new ScannerDevice("keyboard", path, "el lector USB registrado"));
    }

    public void Clear() => File.Delete(FilePath);

    private void Save(ScannerDevice device)
    {
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(device));
        File.Move(temporary, FilePath, overwrite: true);
    }

    public static bool SetCapture(nint window, bool enabled)
    {
        var entry = new RawInputDevice(1, 6, enabled ? 0x100u : 1u, enabled ? window : nint.Zero);
        return RegisterRawInputDevices([entry], 1, (uint)Marshal.SizeOf<RawInputDevice>());
    }

    public static bool IsActiveWindow(nint window) => GetForegroundWindow() == window;

    public static (nint Device, bool Enter)? ReadKeyboardEvent(nint input)
    {
        var size = 0u;
        var headerSize = (uint)Marshal.SizeOf<RawInputHeader>();
        if (GetRawInputData(input, 0x10000003, null, ref size, headerSize) != 0 ||
            size < headerSize + 16 || size > 128)
            return null;
        var data = new byte[size];
        if (GetRawInputData(input, 0x10000003, data, ref size, headerSize) != size
            || BitConverter.ToUInt32(data, 0) != 1
            || (BitConverter.ToUInt16(data, (int)headerSize + 2) & 1) != 0)
            return null;
        var key = BitConverter.ToUInt16(data, (int)headerSize + 6);
        if (key is 16 or 17 or 18 or 255) return null;
        return ((nint)BitConverter.ToInt64(data, 8), key == 13);
    }

    private static IEnumerable<string> KeyboardPaths()
    {
        var count = 0u;
        var size = (uint)Marshal.SizeOf<RawDeviceList>();
        if (GetRawInputDeviceList(null, ref count, size) == uint.MaxValue)
            throw new InvalidOperationException("Windows no pudo enumerar los lectores USB.");
        if (count == 0) return [];
        var devices = new RawDeviceList[count];
        var listed = GetRawInputDeviceList(devices, ref count, size);
        if (listed == uint.MaxValue)
            throw new InvalidOperationException("Windows no pudo enumerar los lectores USB.");
        return devices.Take((int)listed).Where(device => device.Type == 1)
            .Select(device => DevicePath(device.Handle)).OfType<string>().ToArray();
    }

    public static string? DevicePath(nint device)
    {
        var size = 0u;
        if (device == 0 || GetRawInputDeviceInfo(device, 0x20000007, null, ref size) == uint.MaxValue || size == 0)
            return null;
        var name = new StringBuilder((int)size);
        return GetRawInputDeviceInfo(device, 0x20000007, name, ref size) == uint.MaxValue ? null : name.ToString();
    }

    private sealed record ScannerDevice(string Kind, string Id, string Label);
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct RawInputDevice(ushort Page, ushort Usage, uint Flags, nint Window);
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct RawDeviceList(nint Handle, uint Type);
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct RawInputHeader(uint Type, uint Size, nint Device, nint Parameter);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices([In] RawInputDevice[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputDeviceList([Out] RawDeviceList[]? devices, ref uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint input, uint command, [Out] byte[]? data, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(nint device, uint command, StringBuilder? data, ref uint size);
}
