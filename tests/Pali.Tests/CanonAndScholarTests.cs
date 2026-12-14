using System.Net;
using System.Text;
using System.Text.Json;
using Pali.Core;
using Xunit;

namespace Pali.Tests;

public sealed class CanonAndScholarTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "PaliTests-" + Guid.NewGuid());
    public CanonAndScholarTests() => Directory.CreateDirectory(root);
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(root, true); }

    [Fact] public async Task IndexPreservesReferencesAndFiltersAi()
    {
        File.WriteAllText(Path.Combine(root, "Human_test.txt"), "===== mn118 | sujato | https://suttacentral.net/mn118/en/sujato =====\n[mn118:1.1] Mindfulness of breathing is fruitful.\n");
        File.WriteAllText(Path.Combine(root, "Bilingual_test.txt"), "===== en/md/Mūla/Sutta Piṭaka/Breath.md =====\n> **ānāpānasati**\nMindfulness breathing meditation practice.\n");
        var index = new CanonIndex(Path.Combine(root, "canon.db"));
        Assert.Equal(2, await index.EnsureBuiltAsync(root));
        Assert.Equal(2, await index.EnsureBuiltAsync(root));
        var human = Assert.Single(index.Search("mindfulness of breathing", true));
        Assert.Contains("mn118", human.Reference); Assert.False(human.AiAssisted);
        Assert.Contains("[mn118:1.1]", human.Text); Assert.Equal("https://suttacentral.net/mn118/en/sujato", human.Url);
        Assert.Equal(2, index.Search("breathing", false).Count);
    }
    [Fact] public async Task MixedBookBundleKeepsTranslationKindsSeparate()
    {
        File.WriteAllText(Path.Combine(root, "Book_MN.txt"), "===== E-Pitaka/MN | AI-ASSISTED ENGLISH =====\nBreathing meditation in the English edition.\n===== mn118 | sujato | https://suttacentral.net/mn118/en/sujato | HUMAN ENGLISH =====\n[mn118:1] Breathing meditation is fruitful.\n===== E-Pitaka/MN2 | AI-ASSISTED ENGLISH =====\nBreathing meditation continues.\n");
        var index = new CanonIndex(Path.Combine(root, "canon.db"));
        Assert.Equal(3, await index.EnsureBuiltAsync(root));
        var human = Assert.Single(index.Search("breathing", true));
        Assert.False(human.AiAssisted); Assert.Contains("mn118", human.Reference);
        Assert.Equal("https://suttacentral.net/mn118/en/sujato", human.Url);
        Assert.Equal(2, index.Search("breathing").Count(p => p.AiAssisted));
    }
    [Fact] public async Task FailedRebuildPreservesPreviousIndex()
    {
        var file = Path.Combine(root, "Human_test.txt"); File.WriteAllText(file, "===== sn1 | sujato =====\n[sn1:1] Wisdom and compassion\n");
        var index = new CanonIndex(Path.Combine(root, "canon.db")); await index.EnsureBuiltAsync(root);
        File.AppendAllText(file, "Changed\n");
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => index.EnsureBuiltAsync(root, cancellation: cancellation.Token));
        Assert.Single(index.Search("wisdom"));
    }
    [Theory]
    [InlineData("\" OR body:* NOT SQL --")]
    [InlineData("ānāpānasati and dukkha")]
    [InlineData("[MN118] mindfulness")]
    public async Task SearchHandlesPunctuationAndDiacritics(string question)
    {
        File.WriteAllText(Path.Combine(root, "Human_test.txt"), "===== mn118 | sujato =====\n[mn118:1] Ānāpānasati: mindfulness of breathing. Dukkha.\n");
        var index = new CanonIndex(Path.Combine(root, "canon.db")); await index.EnsureBuiltAsync(root);
        _ = index.Search(question);
    }
    [Fact] public void KeyComesOnlyFromProjectAndIsNeverWrittenElsewhere()
    {
        Assert.Null(ProjectPaths.ReadApiKey(root));
        File.WriteAllText(Path.Combine(root, ".env.local"), "# Local\nOPENAI_API_KEY='test-project-value'\n");
        Assert.Equal("test-project-value", ProjectPaths.ReadApiKey(root));
    }
    [Fact] public void SavingAKeyPreservesUnrelatedEntriesAndReplacesOnlyTheKey()
    {
        var file = Path.Combine(root, ".env.local");
        File.WriteAllText(file, "# Local settings\nPALI_HOME=somewhere\nOPENAI_API_KEY = old-value\nOPENAI_API_KEY=duplicate-value\n");
        ApiKeySetup.SaveKey(root, "sk-test-not-a-real-key-1234567890");
        Assert.Equal("sk-test-not-a-real-key-1234567890", ProjectPaths.ReadApiKey(root));
        var contents = File.ReadAllText(file);
        Assert.Contains("# Local settings", contents); Assert.Contains("PALI_HOME=somewhere", contents);
        Assert.Single(File.ReadAllLines(file), line => line.StartsWith("OPENAI_API_KEY="));
        Assert.DoesNotContain("old-value", contents); Assert.DoesNotContain("duplicate-value", contents);
    }
    [Theory]
    [InlineData("not-a-key")]
    [InlineData("sk-short")]
    [InlineData("sk-test-key-with-a-line\nOTHER=value")]
    public void InvalidKeyDoesNotOverwriteTheWorkingKey(string invalid)
    {
        var file = Path.Combine(root, ".env.local");
        const string original = "OPENAI_API_KEY=sk-test-existing-fixture-1234567890\n";
        File.WriteAllText(file, original);
        var error = Assert.Throws<ArgumentException>(() => ApiKeySetup.SaveKey(root, invalid));
        Assert.Equal(original, File.ReadAllText(file)); Assert.DoesNotContain(invalid, error.Message);
    }
    [Fact] public void SplitFileContinuationDoesNotLosePlainText()
    {
        var file = Path.Combine(root, "Human_continuation.txt");
        File.WriteAllText(file, "PALI CANON — HUMAN ENGLISH\nPart 2 of 3. A book can continue across parts.\n\ncontinuing a legacy prose passage about wisdom\n\n===== mn1 | translator =====\nAnother passage\n");
        var passages = CanonIndex.ReadPassages(file).ToArray();
        Assert.Equal(2, passages.Length);
        Assert.Contains("continuing a legacy", passages[0].Text);
    }
    [Fact] public async Task RequestContainsEvidenceAndDisablesRemoteStorage()
    {
        string? body = null;
        var http = new HttpClient(new FakeHandler(async req => { body = await req.Content!.ReadAsStringAsync(); return Json("""{"status":"completed","output":[{"type":"reasoning"},{"content":[{"type":"output_text","text":"Consider the breath [1]."}]}]}"""); }));
        var source = new Passage("id", "MN 118", "Mindfulness of breathing", "fixture.txt", false, "https://suttacentral.net/mn118");
        var result = await new ScholarService(http).AskAsync("test-only", new Settings(), [new("user", "How do I meditate?")], [source], default);
        Assert.Contains("[1]", result.Text); Assert.Single(result.Sources);
        using var doc = JsonDocument.Parse(body!); Assert.False(doc.RootElement.GetProperty("store").GetBoolean());
        Assert.Contains("MN 118", body); Assert.DoesNotContain("test-only", body);
        Assert.Contains("not an ordained human", doc.RootElement.GetProperty("instructions").GetString());
    }
    [Fact] public async Task ApiErrorsDoNotExposeResponseOrKey()
    {
        var http = new HttpClient(new FakeHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("sensitive-body") })));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => new ScholarService(http).AskAsync("sensitive-key", new(), [new("user", "Hello")], [], default));
        Assert.DoesNotContain("sensitive", error.Message);
    }
    [Fact] public async Task IncompleteResponseIsNotPassedOffAsComplete()
    {
        var http = new HttpClient(new FakeHandler(_ => Task.FromResult(Json("""{"status":"incomplete","output":[{"content":[{"type":"output_text","text":"cut off"}]}]}"""))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ScholarService(http).AskAsync("test-only", new(), [new("user", "Hello")], [], default));
    }
    private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
    private sealed class FakeHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> action) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => action(request); }
}
