using System.Text.Json;

namespace Pali.Core;

public sealed record Passage(string Id, string Reference, string Text, string Source, bool AiAssisted, string? Url);
public sealed record Turn(string Role, string Text, List<Passage>? Sources = null);
public sealed record ScholarAnswer(string Text, List<Passage> Sources);
public sealed class Settings
{
    public string Model { get; set; } = "gpt-5.4";
    public bool HumanTranslationsOnly { get; set; }
    public int MaximumOutputTokens { get; set; } = 3000;
    public static string DataDirectory
    {
        get
        {
#if DEBUG
            var smoke = Environment.GetEnvironmentVariable("PALI_SMOKE_DATA_DIRECTORY");
            if (!string.IsNullOrWhiteSpace(smoke)) return Path.GetFullPath(smoke);
#endif
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pali");
        }
    }
    public static Settings Load(string path) => File.Exists(path) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new() : new();
    public void Save(string path) => AtomicFile.Write(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}

public static class AtomicFile
{
    public static void Write(string path, string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, contents, new System.Text.UTF8Encoding(false));
        File.Move(temporary, path, true);
    }
}

public static class ProjectPaths
{
    public static string FindRoot(string start)
    {
        var configured = Environment.GetEnvironmentVariable("PALI_HOME");
        if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(Path.Combine(configured, "upload_sources"))) return configured;
        for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "upload_sources"))) return d.FullName;
        throw new DirectoryNotFoundException("Canon not found. Set PALI_HOME to the Pali folder containing upload_sources.");
    }

    // Project-specific key wins over a pre-existing global key. Never copy it to output or logs.
    public static string? ReadApiKey(string root)
    {
        var file = Path.Combine(root, ".env.local");
        if (File.Exists(file))
            foreach (var line in File.ReadLines(file))
            {
                var pair = line.Trim().Split('=', 2);
                if (pair.Length == 2 && pair[0].Trim() == "OPENAI_API_KEY")
                {
                    var value = pair[1].Trim().Trim('"', '\'');
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
            }
        return File.Exists(Path.Combine(root, "Pali.installed")) ? UserKeyStore.Read() : null; // Installed credentials are per-user; never fall back to an unrelated global key.
    }
}
