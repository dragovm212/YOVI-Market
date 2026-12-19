using System.Security.Cryptography;
using System.Text;
using MiniMarket.API;

namespace MiniMarket.Desktop;

// Only this Windows profile can unlock the saved key. It never enters the inventory database.
internal sealed class WindowsGeminiVault(string folder) : IGeminiVault
{
    private readonly string file = Path.Combine(folder, "gemini.bin");
    private readonly object gate = new();

    public string? Read()
    {
        lock (gate)
        {
            if (!File.Exists(file)) return null;
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser);
            try { return Encoding.UTF8.GetString(bytes); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
    }

    public void Save(string? key)
    {
        lock (gate)
        {
            if (key == null) { File.Delete(file); return; }
            Directory.CreateDirectory(folder);
            var bytes = Encoding.UTF8.GetBytes(key);
            var temp = file + ".new";
            try
            {
                File.WriteAllBytes(temp, ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser));
                File.Move(temp, file, overwrite: true);
            }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
    }
}
