#if DEBUG
using System.Net;
using System.Text.Json;
namespace Pali.Desktop;

internal sealed class OfflineScrollHandler : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(2500, cancellationToken);
        var text = "BEGINNING OF THE OFFLINE TEST REPLY. This first paragraph must be visible.\n\n" +
            string.Join("\n\n", Enumerable.Range(1, 45).Select(i => $"Paragraph {i}. This is a deliberately long test reply. Read the beginning before scrolling down. The offline test never contacts OpenAI.")) +
            "\n\nEND OF THE OFFLINE TEST REPLY.";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new
        {
            status = "completed",
            output = new[] { new { content = new[] { new { type = "output_text", text } } } }
        })) };
    }
}
public sealed partial class MainWindow
{
    private void RecordScrollSmoke()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PALI_SMOKE_DATA_DIRECTORY")) || scrollTarget?.Parent != Conversation) return;
        var index = turnCards.IndexOf(scrollTarget);
        Pali.Core.AtomicFile.Write(Path.Combine(Pali.Core.Settings.DataDirectory, "viewport.json"), JsonSerializer.Serialize(new
        {
            offset = ConversationScroll.VerticalOffset, top = TurnTop(scrollTarget),
            viewport = ConversationScroll.ViewportHeight, extent = ConversationScroll.ExtentHeight,
            target = index, role = index >= 0 && index < history.Count ? history[index].Role : "pending",
            turns = history.Count
        }));
    }
}
#endif
