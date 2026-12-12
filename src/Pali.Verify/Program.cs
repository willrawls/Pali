using Pali.Core;

var root = ProjectPaths.FindRoot(Directory.GetCurrentDirectory());
var index = new CanonIndex(Path.Combine(Settings.DataDirectory, "canon-v2.db"));
var count = await index.EnsureBuiltAsync(Path.Combine(root, "upload_sources"));
Console.WriteLine($"Indexed {count:N0} passages.");
var questions = new[] { "mindfulness of breathing", "not self anatta", "dependent origination", "loving kindness metta", "monastic rules vinaya" };
foreach (var question in questions)
{
    var matches = index.Search(question, humanOnly: true);
    if (matches.Count == 0) throw new Exception("No human source found: " + question);
    Console.WriteLine($"{question}: {matches.Count} results; {matches[0].Reference}");
}
if (args.Contains("--live"))
{
    var key = ProjectPaths.ReadApiKey(root) ?? throw new Exception("Project-specific key not configured.");
    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
    var settings = Settings.Load(Path.Combine(Settings.DataDirectory, "settings.json"));
    var evidence = index.Search("mindfulness of breathing", true);
    var answer = await new ScholarService(http).AskAsync(key, settings, [new("user", "I have finished high school and am completely new to Theravada. I want to follow the path. What is one manageable step I can take this week?")], evidence, default);
    Console.WriteLine(answer.Text);
}
