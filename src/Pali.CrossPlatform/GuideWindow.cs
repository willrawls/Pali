using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Pali.Core;

namespace Pali.CrossPlatform;

public sealed class GuideWindow : Window
{
    private readonly StackPanel conversation = new() { Spacing = 20 };
    private readonly ScrollViewer scroll;
    private readonly List<Border> turnCards = [];
    private readonly Border conversationTail = new();
    private Border? pendingReply;
    private Border? scrollTarget;
    private readonly TextBox question = new() { PlaceholderText = "What would you like to explore?", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 70, MaxHeight = 160 };
    private readonly TextBlock status = new() { Text = "Preparing the local canon…", FontSize = 12 };
    private readonly Button send = new() { Content = "Send", IsEnabled = false };
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(3) };
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? pending;
    private readonly List<Turn> history = [];
    private readonly string chatFile = Path.Combine(Settings.DataDirectory, "conversation.json");
    private readonly string settingsFile = Path.Combine(Settings.DataDirectory, "settings.json");
    private Settings settings = new();
    private CanonIndex? index;
    private string? root;
    private bool ready;
    private static readonly IBrush Ink = Brush.Parse("#284037");

    public GuideWindow()
    {
        Title = "Pali · Walk the path"; Width = 1280; Height = 850; MinWidth = 880; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Brush.Parse("#EAF0E6");
        var layout = new Grid { ColumnDefinitions = new("0.36*,0.64*") };
        var scene = new Grid();
        var file = Path.Combine(AppContext.BaseDirectory, "Assets", "ocean-monk.png");
        if (File.Exists(file)) scene.Children.Add(new Image { Source = new Bitmap(file), Stretch = Stretch.UniformToFill });
        scene.Children.Add(new Border { Background = Brush.Parse("#400E2829") });
        scene.Children.Add(new TextBlock { Text = "P Ā L I", Margin = new(28), FontSize = 32, Foreground = Brushes.White });
        scene.Children.Add(new TextBlock { Text = "Meet each question\nwith an open mind.", Margin = new(28, 0, 28, 48), VerticalAlignment = VerticalAlignment.Bottom, FontSize = 28, FontFamily = new("Georgia"), Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
        layout.Children.Add(scene);
        var pane = new Grid { RowDefinitions = new("Auto,*,Auto"), Margin = new(28) };
        var heading = new StackPanel { Spacing = 8 };
        heading.Children.Add(new TextBlock { Text = "Venerable Sāgara", FontSize = 28, FontFamily = new("Georgia"), Foreground = Ink });
        heading.Children.Add(new TextBlock { Text = "An AI companion for the Theravada path", FontSize = 13, Foreground = Ink });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        actions.Children.Add(Button("New conversation", async () => await BeginAgain()));
        actions.Children.Add(Button("Settings / OpenAI setup", async () => await Configure()));
        actions.Children.Add(Button("Stop", () => { pending?.Cancel(); return Task.CompletedTask; }));
        heading.Children.Add(actions); pane.Children.Add(heading);
        scroll = new ScrollViewer { Content = conversation, Margin = new(0, 24, 0, 24) }; Grid.SetRow(scroll, 1); pane.Children.Add(scroll);
        var composer = new StackPanel { Spacing = 10 }; composer.Children.Add(status); composer.Children.Add(question);
        send.Click += async (_, _) => await Ask(); composer.Children.Add(send);
        composer.Children.Add(new TextBlock { Text = "AI companion · Not a human monk or a substitute for a teacher", FontSize = 10, Foreground = Ink });
        Grid.SetRow(composer, 2); pane.Children.Add(composer); Grid.SetColumn(pane, 1); layout.Children.Add(pane); Content = layout;
        scroll.SizeChanged += (_, _) => Dispatcher.UIThread.Post(UpdateTrailingSpace, DispatcherPriority.Loaded);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers == KeyModifiers.Alt && e.Key is Key.Up or Key.Down)
            { NavigatePrompt(e.Key == Key.Up ? -1 : 1); e.Handled = true; }
        }, RoutingStrategies.Tunnel);
        question.KeyDown += async (_, e) => { if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift)) { e.Handled = true; await Ask(); } };
        Opened += async (_, _) => await Initialize(); Closed += (_, _) => { lifetime.Cancel(); pending?.Cancel(); http.Dispose(); };
    }
    private async Task Initialize()
    {
        try
        {
            root = ProjectPaths.FindRoot(AppContext.BaseDirectory); settings = Settings.Load(settingsFile);
            index = new CanonIndex(Path.Combine(Settings.DataDirectory, "canon-v2.db"));
            await index.EnsureBuiltAsync(Path.Combine(root, "upload_sources"), cancellation: lifetime.Token);
            if (File.Exists(chatFile)) history.AddRange(JsonSerializer.Deserialize<List<Turn>>(await File.ReadAllTextAsync(chatFile)) ?? []);
            Render(); ready = true; send.IsEnabled = true; status.Text = "Ready when you are";
            if (ProjectPaths.ReadApiKey(root) == null) await Configure();
        }
        catch (Exception ex) { status.Text = "Setup needs attention: " + ex.Message; }
    }
    private static Button Button(string text, Func<Task> action)
    {
        var button = new Button { Content = text, Padding = new(12, 8) }; button.Click += async (_, _) => await action(); return button;
    }
    private static TextBlock Text(string text, int size = 16) => new() { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = size, Foreground = Ink };
    private void Render()
    {
        conversation.Children.Clear(); turnCards.Clear(); pendingReply = null; scrollTarget = null;
        if (history.Count == 0)
        {
            conversation.Children.Add(Text("Take the next step, one day at a time.", 28));
            conversation.Children.Add(Text("You do not need to know Buddhist terms or have meditation experience. Bring what is happening in your life, and we can explore a kind, practical way forward."));
            foreach (var text in new[] { "I am new to Theravada. Where do I begin?", "How can I meet anxiety with kindness?", "Help me start a gentle daily practice" }) conversation.Children.Add(Button(text, async () => { question.Text = text; await Ask(); }));
        }
        conversation.Children.Add(conversationTail);
        foreach (var turn in history) AddTurnCard(turn, scrollToTurn: false);
        ScrollToTarget();
    }
    private void AddTurnCard(Turn turn, bool scrollToTurn = true)
    {
        var block = new StackPanel { Spacing = 8 }; block.Children.Add(Text(turn.Role == "user" ? "YOU" : "VENERABLE SĀGARA", 11)); block.Children.Add(Text(turn.Text));
        if (turn.Sources is { Count: > 0 }) block.Children.Add(Button("Teachings behind this reply", async () => await Sources(turn.Sources)));
        var card = turn.Role == "assistant" && pendingReply != null ? pendingReply : new Border();
        card.Child = block; card.Padding = new(16); card.CornerRadius = new(16);
        card.Background = Brush.Parse(turn.Role == "user" ? "#DEE8D8" : "#F5F7F0");
        if (card.Parent != conversation) conversation.Children.Insert(conversation.Children.Count - 1, card);
        if (turn.Role == "assistant") pendingReply = null;
        turnCards.Add(card); scrollTarget = card;
        if (scrollToTurn) ScrollToTarget();
    }
    private void ShowPendingReply()
    {
        var block = new StackPanel { Spacing = 8 }; block.Children.Add(Text("VENERABLE SĀGARA", 11)); block.Children.Add(Text("Taking a moment with your question…"));
        pendingReply = new Border { Child = block, Padding = new(16), CornerRadius = new(16), Background = Brush.Parse("#F5F7F0") };
        conversation.Children.Insert(conversation.Children.Count - 1, pendingReply);
        scrollTarget = pendingReply; ScrollToTarget();
    }
    private void UpdateTrailingSpace()
    {
        scroll.UpdateLayout();
        var last = pendingReply ?? turnCards.LastOrDefault();
        var height = last == null ? 0 : ConversationViewport.TrailingSpace(scroll.Viewport.Height, last.Bounds.Height);
        if (double.IsNaN(conversationTail.Height) || Math.Abs(conversationTail.Height - height) > 0.5) conversationTail.Height = height;
        scroll.UpdateLayout();
    }
    private void ScrollToTarget()
    {
        Dispatcher.UIThread.Post(() =>
        {
            UpdateTrailingSpace();
            var offset = scrollTarget?.Parent == conversation ? ConversationViewport.OffsetForTop(scrollTarget.Bounds.Y, scroll.Extent.Height, scroll.Viewport.Height) : 0;
            scroll.Offset = new Vector(scroll.Offset.X, offset);
        }, DispatcherPriority.Loaded);
    }
    private void NavigatePrompt(int direction)
    {
        if (turnCards.Count == 0) return;
        UpdateTrailingSpace();
        var current = 0;
        for (var i = 0; i < turnCards.Count; i++) if (turnCards[i].Bounds.Y <= scroll.Offset.Y + 1) current = i;
        if (pendingReply != null && pendingReply.Bounds.Y <= scroll.Offset.Y + 1) current = history.Count;
        if (ConversationViewport.FindPrompt(history, current, direction) is { } target)
        { scrollTarget = turnCards[target]; ScrollToTarget(); }
    }
    private async Task Ask()
    {
        if (!ready || pending != null || string.IsNullOrWhiteSpace(question.Text)) return;
        var key = ProjectPaths.ReadApiKey(root!); if (key == null) { await Configure(); return; }
        var text = question.Text.Trim(); if (text.Length > 12000) { status.Text = "Please keep your question below 12,000 characters."; return; }
        history.Add(new("user", text)); question.Text = ""; AddTurnCard(history[^1], scrollToTurn: false); ShowPendingReply(); send.IsEnabled = false;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token); pending = cancellation;
        try
        {
            status.Text = "Reflecting on a helpful next step…";
            var matches = await Task.Run(() => index!.Search(string.Join(" ", history.Where(t => t.Role == "user").TakeLast(2).Select(t => t.Text)), settings.HumanTranslationsOnly), cancellation.Token);
            var answer = await new ScholarService(http).AskAsync(key, settings, history, matches, cancellation.Token);
            history.Add(new("assistant", answer.Text, answer.Sources)); Save(); AddTurnCard(history[^1]); status.Text = "Ready when you are";
        }
        catch (Exception ex) { if (history.LastOrDefault()?.Role == "user") history.RemoveAt(history.Count - 1); question.Text = text; Render(); status.Text = ex is OperationCanceledException ? "Paused. Your question is ready to send again." : ex.Message; }
        finally { pending = null; send.IsEnabled = true; }
    }
    private void Save() => AtomicFile.Write(chatFile, JsonSerializer.Serialize(history.TakeLast(60)));
    private async Task BeginAgain()
    {
        if (pending != null || history.Count == 0) return;
        var confirm = new Window { Title = "Begin again?", Width = 400, Height = 180, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel { Margin = new(20), Spacing = 14 }; panel.Children.Add(Text("Archive the current conversation and start fresh?"));
        panel.Children.Add(Button("Begin again", () => { AtomicFile.Write(Path.Combine(Settings.DataDirectory, "archive", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".json"), JsonSerializer.Serialize(history)); history.Clear(); Save(); Render(); confirm.Close(); return Task.CompletedTask; })); confirm.Content = panel; await confirm.ShowDialog(this);
    }
    private async Task Sources(List<Passage> sources)
    {
        var window = new Window { Title = "Teachings behind this reply", Width = 720, Height = 650, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel { Margin = new(24), Spacing = 20 };
        foreach (var (source, i) in sources.Select((s, i) => (s, i)))
        {
            panel.Children.Add(Text($"[{i + 1}] {source.Reference}", 18)); panel.Children.Add(Text(source.AiAssisted ? "AI-assisted English" : "Human English translation", 12)); panel.Children.Add(Text(source.Text));
            if (Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) && uri.Scheme == "https") panel.Children.Add(Button("Read at the source", () => { Open(uri.ToString()); return Task.CompletedTask; }));
        }
        window.Content = new ScrollViewer { Content = panel }; await window.ShowDialog(this);
    }
    private async Task Configure()
    {
        if (pending != null) return;
        var window = new Window { Title = "Pali settings / OpenAI setup", Width = 540, Height = 580, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel { Margin = new(24), Spacing = 14 };
        var model = new TextBox { Text = settings.Model, PlaceholderText = "OpenAI model" }; var key = new TextBox { PasswordChar = '●', PlaceholderText = "New OpenAI secret key (leave blank to keep current)" };
        var human = new CheckBox { Content = "Use human translations only", IsChecked = settings.HumanTranslationsOnly }; var message = Text("Questions, recent conversation and selected canon excerpts are sent directly to OpenAI. API usage has its own billing. On macOS/Linux your key is kept in a user-only (0600) local file.", 13);
        panel.Children.Add(Text("A few practical things", 24)); panel.Children.Add(Button("Open step-by-step key setup", () => { Open(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "openai-setup.html")).AbsoluteUri); return Task.CompletedTask; }));
        panel.Children.Add(Text("OpenAI model", 12)); panel.Children.Add(model); panel.Children.Add(human); panel.Children.Add(key); panel.Children.Add(message);
        var save = Button("Save and test", async () =>
        {
            try
            {
                settings.Model = model.Text?.Trim() ?? ""; settings.HumanTranslationsOnly = human.IsChecked == true; settings.Save(settingsFile);
                if (!string.IsNullOrWhiteSpace(key.Text)) UserKeyStore.Save(key.Text); key.Text = "";
                var current = ProjectPaths.ReadApiKey(root!) ?? throw new InvalidOperationException("Create a key using the setup checklist, then paste it above.");
                message.Text = "Checking the connection…";
                await new ScholarService(http).AskAsync(current, settings, new Turn[] { new("user", "Say one short greeting.") }, [], lifetime.Token);
                message.Text = "Connected. Close this window to begin.";
            }
            catch (Exception ex) { key.Text = ""; message.Text = ex.Message; }
        }); panel.Children.Add(save); window.Content = panel; await window.ShowDialog(this);
    }
    private static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
}
