using System.Security.Cryptography;
using System.Text;
namespace Pali.Core;

public static class UserKeyStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Pali.OpenAI.v1");
    public static string FilePath => Path.Combine(Settings.DataDirectory, OperatingSystem.IsWindows() ? "openai-key.bin" : "openai-key.txt");
    public static string? Read()
    {
        if (!File.Exists(FilePath)) return null;
        if (OperatingSystem.IsWindows()) return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Entropy, DataProtectionScope.CurrentUser));
        return File.ReadAllText(FilePath).Trim();
    }
    public static void Save(string key)
    {
        Validate(key);
        Directory.CreateDirectory(Settings.DataDirectory);
        if (OperatingSystem.IsWindows()) File.WriteAllBytes(FilePath, ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), Entropy, DataProtectionScope.CurrentUser));
        else
        {
            // Restrict access before writing plaintext, including when replacing an existing key.
            using var file = new FileStream(FilePath, new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
            File.SetUnixFileMode(FilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            file.Write(Encoding.UTF8.GetBytes(key.Trim()));
        }
    }
    public static void Validate(string key)
    {
        key = key.Trim();
        if (!key.StartsWith("sk-", StringComparison.Ordinal) || key.Length < 20 || key.Any(char.IsWhiteSpace))
            throw new ArgumentException("Enter a complete OpenAI project secret key, starting with sk- and without spaces or line breaks.");
    }
}
