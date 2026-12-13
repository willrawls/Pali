namespace Pali.Core;

public static class ApiKeySetup
{
    public static void SaveKey(string projectRoot, string key)
    {
        key = key.Trim();
        if (!key.StartsWith("sk-", StringComparison.Ordinal) || key.Length < 20 || key.Any(char.IsWhiteSpace))
            throw new ArgumentException("Paste the complete OpenAI secret key. It starts with sk- and contains no spaces or line breaks.");
        if (File.Exists(Path.Combine(projectRoot, "Pali.installed"))) { UserKeyStore.Save(key); return; }
        var file = Path.Combine(projectRoot, ".env.local");
        // Refuse redirected destinations, and preserve unrelated environment entries and comments.
        if (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("The key file must be a regular local file.");
        var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : [];
        lines.RemoveAll(line => line.TrimStart().StartsWith("OPENAI_API_KEY=", StringComparison.Ordinal)
            || line.Split('=', 2)[0].Trim() == "OPENAI_API_KEY");
        lines.Add("OPENAI_API_KEY=" + key);
        AtomicFile.Write(file, string.Join(Environment.NewLine, lines) + Environment.NewLine);
    }
}
