using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Pali.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI;

namespace Pali.Desktop;

public sealed partial class MainWindow : Window
{
    private readonly List<Turn> history = [];
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(3) };
    private readonly string settingsPath = Path.Combine(Settings.DataDirectory, "settings.json");
    private readonly string chatPath = Path.Combine(Settings.DataDirectory, "conversation.json");
    private Settings settings = new();
    private CanonIndex? index;
    private string? projectRoot;
    private CancellationTokenSource? pending;
    private readonly CancellationTokenSource lifetime = new();
    private bool ready;
    private int passageCount;
    private (Border Card, bool Assistant)? lastDisplayedTurn;

    public MainWindow()
    {
        InitializeComponent();
        // Position before Activate so the first visible frame is already centered.
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var bounds = WindowPlacement.CenterInWorkArea(workArea.X, workArea.Y, workArea.Width, workArea.Height);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(bounds.X, bounds.Y, bounds.Width, bounds.Height));
        Closed += (_, _) => { lifetime.Cancel(); pending?.Cancel(); http.Dispose(); };
        var image = Path.Combine(AppContext.BaseDirectory, "Assets", "ocean-monk.png");
        if (File.Exists(image)) Ocean.Source = new BitmapImage(new Uri(image));
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (index != null) return;
        SetBusy(true);
        try
        {
            settings = Settings.Load(settingsPath);
            projectRoot = ProjectPaths.FindRoot(AppContext.BaseDirectory);
            index = new CanonIndex(Path.Combine(Settings.DataDirectory, "canon-v2.db"));
            passageCount = await index.EnsureBuiltAsync(Path.Combine(projectRoot, "upload_sources"), new Progress<string>(s => Status.Text = s), lifetime.Token);
            if (File.Exists(chatPath))
            {
                var turns = JsonSerializer.Deserialize<List<Turn>>(await File.ReadAllTextAsync(chatPath, lifetime.Token));
                if (turns != null) foreach (var turn in turns.TakeLast(60)) { history.Add(turn); AddTurn(turn, scroll: false); }
            }
            ScrollToLastTurn();
            ready = true;
            ShowReady();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Status.Text = "Setup needs attention. Open Settings for details."; await Notice("Could not prepare the canon", ex.Message); }
        finally { SetBusy(false); }
        if (ready && (ProjectPaths.ReadApiKey(projectRoot!) == null || Environment.GetCommandLineArgs().Contains("--setup")))
            await ShowApiSetupAsync(openChecklist: true);
    }

    private void ShowReady()
    {
        var needsKey = ProjectPaths.ReadApiKey(projectRoot!) == null;
        Status.Text = needsKey ? "Connect OpenAI to begin · A setup checklist is available" : "Ready when you are";
        SetupButton.Visibility = needsKey ? Visibility.Visible : Visibility.Collapsed;
    }
    private void SetBusy(bool busy)
    {
        Busy.IsActive = busy; Busy.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        SendButton.IsEnabled = ready && !busy;
        CancelButton.Visibility = busy && ready ? Visibility.Visible : Visibility.Collapsed;
        Question.IsEnabled = !busy || !ready;
    }

    private async void Send(object sender, RoutedEventArgs e) => await SendQuestion();
    private async void Starter(object sender, RoutedEventArgs e)
    {
        if (!ready || pending != null) return;
        Question.Text = ((Button)sender).Content.ToString(); await SendQuestion();
    }
    private async void QuestionKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && !Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
        { e.Handled = true; await SendQuestion(); }
    }
    private async Task SendQuestion()
    {
        var question = Question.Text.Trim();
        if (!ready || pending != null || string.IsNullOrWhiteSpace(question)) return;
        if (question.Length > 12000) { await Notice("A little shorter", "Please keep each question under 12,000 characters."); return; }
        var key = ProjectPaths.ReadApiKey(projectRoot!);
        if (key == null) { await ShowApiSetupAsync(openChecklist: true); return; }
        pending = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        SetBusy(true); Question.Text = "";
        var turn = new Turn("user", question); history.Add(turn); AddTurn(turn);
        try
        {
            Status.Text = "Taking a moment with your question…";
            var token = pending.Token;
            var retrievalQuery = string.Join(" ", history.Where(t => t.Role == "user").TakeLast(2).Select(t => t.Text));
            var sources = await Task.Run(() => index!.Search(retrievalQuery, settings.HumanTranslationsOnly), token);
            Status.Text = "Reflecting on a helpful next step…";
            var answer = await new ScholarService(http).AskAsync(key, settings, history, sources, token);
            var response = new Turn("assistant", answer.Text, answer.Sources); history.Add(response); AddTurn(response);
            SaveConversation(); ShowReady();
        }
        catch (OperationCanceledException)
        {
            RemoveUnansweredTurn(turn); Question.Text = question; Status.Text = "Paused. Your question is ready to send again.";
        }
        catch (Exception ex)
        {
            RemoveUnansweredTurn(turn); Question.Text = question;
            Status.Text = "The reply could not be completed. Your question is preserved.";
            await Notice("A pause in the conversation", ex is HttpRequestException ? "Could not reach OpenAI. Check the connection and try again." : ex.Message);
        }
        finally { pending.Dispose(); pending = null; SetBusy(false); Question.Focus(FocusState.Programmatic); }
    }

    private void RemoveUnansweredTurn(Turn turn)
    {
        if (history.Count > 0 && ReferenceEquals(history[^1], turn)) history.RemoveAt(history.Count - 1);
        RenderConversation();
    }
    private void RenderConversation()
    {
        lastDisplayedTurn = null;
        Conversation.Children.Clear(); Conversation.Children.Add(Welcome);
        Welcome.Visibility = history.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var turn in history) AddTurn(turn, scroll: false);
        ScrollToLastTurn();
    }
    private void SaveConversation() => AtomicFile.Write(chatPath, JsonSerializer.Serialize(history.TakeLast(60)));

    private void AddTurn(Turn turn, bool scroll = true)
    {
        Welcome.Visibility = Visibility.Collapsed;
        var user = turn.Role == "user";
        var block = new StackPanel { Spacing = 10 };
        block.Children.Add(new TextBlock { Text = user ? "YOU" : "VENERABLE SĀGARA", FontSize = 10, CharacterSpacing = 130, Foreground = Brush(user ? "718070" : "577451") });
        block.Children.Add(new TextBlock { Text = turn.Text, FontSize = user ? 15 : 16, FontFamily = new(user ? "Segoe UI" : "Georgia"), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, LineHeight = user ? 24 : 29, Foreground = Brush("283F36") });
        if (!user)
        {
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var copy = new Button { Content = "Copy", Padding = new Thickness(12, 5, 12, 5), FontSize = 11 };
            copy.Click += (_, _) => { var data = new DataPackage(); data.SetText(turn.Text); Clipboard.SetContent(data); Status.Text = "Answer copied."; };
            actions.Children.Add(copy);
            if (turn.Sources is { Count: > 0 })
            {
                var sources = new Button { Content = "Teachings behind this reply", Padding = new Thickness(12, 5, 12, 5), FontSize = 11 };
                sources.Click += async (_, _) => await ShowSources(turn.Sources);
                actions.Children.Add(sources);
            }
            block.Children.Add(actions);
        }
        var card = new Border { Child = block, Padding = new Thickness(user ? 20 : 2, 16, user ? 20 : 2, 16), CornerRadius = new CornerRadius(18), Background = user ? Brush("E7EDE2") : new SolidColorBrush(Colors.Transparent) };
        Conversation.Children.Add(card);
        lastDisplayedTurn = (card, !user);
        if (scroll) ScrollToLastTurn();
    }

    private void ScrollToLastTurn()
    {
        // Queue after the composer is enabled/focused and the reply has its final height.
        DispatcherQueue.TryEnqueue(() =>
        {
            ConversationScroll.UpdateLayout();
            var offset = 0d;
            if (lastDisplayedTurn is { } displayed && displayed.Card.Parent == Conversation)
            {
                var top = displayed.Card.TransformToVisual(Conversation).TransformPoint(new Windows.Foundation.Point()).Y
                    + ConversationScroll.Padding.Top;
                offset = ConversationViewport.OffsetForTurn(displayed.Assistant, top,
                    ConversationScroll.ExtentHeight, ConversationScroll.ViewportHeight);
            }
            ConversationScroll.ChangeView(null, offset, null, disableAnimation: true);
        });
    }

    private async Task ShowSources(List<Passage> passages)
    {
        var stack = new StackPanel { Spacing = 24, MaxWidth = 720 };
        stack.Children.Add(new TextBlock { Text = "These passages were retrieved for this reply. A retrieved passage supports a claim only where the answer explicitly and accurately cites it.", TextWrapping = TextWrapping.Wrap, FontSize = 13 });
        for (int i = 0; i < passages.Count; i++)
        {
            var p = passages[i]; var entry = new StackPanel { Spacing = 8 };
            entry.Children.Add(new TextBlock { Text = $"[{i + 1}] {p.Reference}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            entry.Children.Add(new TextBlock { Text = p.AiAssisted ? "AI-ASSISTED ENGLISH · E-Piṭaka" : "HUMAN ENGLISH TRANSLATION · SuttaCentral", FontSize = 10, Foreground = Brush(p.AiAssisted ? "896A3F" : "507157"), TextWrapping = TextWrapping.Wrap });
            entry.Children.Add(new TextBlock { Text = p.Text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontFamily = new("Georgia"), LineHeight = 24 });
            if (Uri.TryCreate(p.Url, UriKind.Absolute, out var uri) && uri.Scheme == "https") entry.Children.Add(new HyperlinkButton { Content = "Read at the source ↗", NavigateUri = uri, HorizontalAlignment = HorizontalAlignment.Left });
            stack.Children.Add(entry);
        }
        await new ContentDialog { RequestedTheme = ElementTheme.Light, XamlRoot = Root.XamlRoot, Title = "Close to the source", Content = new ScrollViewer { Content = stack, MaxHeight = 560 }, CloseButtonText = "Return to conversation" }.ShowAsync();
    }

    private async void OpenSettings(object sender, RoutedEventArgs e)
    {
        if (pending != null) return;
        var model = new TextBox { Header = "OpenAI model", Text = settings.Model, PlaceholderText = "An available Responses API model" };
        var human = new ToggleSwitch { Header = "Canon retrieval", OnContent = "Human translations only", OffContent = "Human translations preferred; AI-assisted English allowed", IsOn = settings.HumanTranslationsOnly };
        var panel = new StackPanel { Spacing = 18, Width = 420 };
        panel.Children.Add(model); panel.Children.Add(human);
        panel.Children.Add(new TextBlock { Text = "Questions, recent conversation, and up to eight retrieved excerpts are sent to OpenAI when you send a message. The complete canon is searched locally. Responses API storage is disabled. Conversation history is saved locally on this computer.", TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        panel.Children.Add(new TextBlock { Text = "Canon: " + (projectRoot ?? "Not located") + "\nLocal history and settings: " + Settings.DataDirectory, TextWrapping = TextWrapping.Wrap, FontSize = 11 });
        var dialog = new ContentDialog { RequestedTheme = ElementTheme.Light, XamlRoot = Root.XamlRoot, Title = "A few practical things", Content = panel, PrimaryButtonText = "Save", SecondaryButtonText = "OpenAI setup", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary };
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(model.Text))
        { settings.Model = model.Text.Trim(); settings.HumanTranslationsOnly = human.IsOn; settings.Save(settingsPath); if (ready) ShowReady(); }
        else if (result == ContentDialogResult.Secondary) await ShowApiSetupAsync(openChecklist: true);
    }
    private async void OpenApiSetup(object sender, RoutedEventArgs e) => await ShowApiSetupAsync(openChecklist: true);

    private async Task ShowApiSetupAsync(bool openChecklist)
    {
        if (projectRoot == null || pending != null) return;
        if (openChecklist)
        {
            try
            {
                var page = await Windows.Storage.StorageFile.GetFileFromPathAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "openai-setup.html"));
                if (!await Launcher.LaunchFileAsync(page))
                    await Notice("Open the setup checklist", "Open Assets/openai-setup.html beside the app to follow the clickable setup steps.");
            }
            catch (Exception) { await Notice("Open the setup checklist", "Open Assets/openai-setup.html beside the app to follow the clickable setup steps."); }
        }
        var existingKey = ProjectPaths.ReadApiKey(projectRoot);
        var panel = new StackPanel { Spacing = 14, Width = 460 };
        panel.Children.Add(new TextBlock { Text = "The browser checklist walks you through your account, API billing and creating a key. Return here to save it privately and test the connection.", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = existingKey == null ? "No key is configured for this Pali installation." : "A key is already configured. Leave this field empty to test it without replacing it.", TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        var keyBox = new PasswordBox { Header = "OpenAI secret key", PlaceholderText = "Paste your new key here", PasswordRevealMode = PasswordRevealMode.Hidden };
        panel.Children.Add(keyBox);
        panel.Children.Add(new TextBlock { Text = "The key is saved only in this installation's .env.local file. It is not placed in the browser checklist, conversation, or Git. Testing sends a short request to OpenAI and may incur a small API charge.", TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        var feedback = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 }; panel.Children.Add(feedback);
        var dialog = new ContentDialog { RequestedTheme = ElementTheme.Light, XamlRoot = Root.XamlRoot, Title = "Connect OpenAI", Content = panel, PrimaryButtonText = "Save and test", CloseButtonText = "Later" };
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            var deferral = args.GetDeferral(); dialog.IsPrimaryButtonEnabled = false;
            try
            {
                if (!string.IsNullOrWhiteSpace(keyBox.Password)) ApiKeySetup.SaveKey(projectRoot, keyBox.Password);
                keyBox.Password = "";
                var key = ProjectPaths.ReadApiKey(projectRoot) ?? throw new InvalidOperationException("Create a key using the checklist, then paste it above.");
                feedback.Text = "Checking the connection…";
                var answer = await new ScholarService(http).AskAsync(key, settings, new Turn[] { new("user", "Reply with one short greeting for a new Theravada practitioner.") }, [], lifetime.Token);
                feedback.Text = "Connected. Return to your conversation whenever you are ready.";
                dialog.CloseButtonText = "Begin"; dialog.PrimaryButtonText = "Test again"; ShowReady();
            }
            catch (Exception ex)
            {
                keyBox.Password = "";
                feedback.Text = ex is HttpRequestException ? "Could not reach OpenAI. Check your internet connection and try again." : ex.Message;
                ShowReady();
            }
            finally { dialog.IsPrimaryButtonEnabled = true; deferral.Complete(); }
        };
        await dialog.ShowAsync();
        keyBox.Password = "";
    }

    private async void NewConversation(object sender, RoutedEventArgs e)
    {
        if (pending != null || history.Count == 0) return;
        var result = await new ContentDialog { RequestedTheme = ElementTheme.Light, XamlRoot = Root.XamlRoot, Title = "Begin again?", Content = "The current conversation will be archived locally, and a fresh conversation opened.", PrimaryButtonText = "Begin again", CloseButtonText = "Stay here" }.ShowAsync();
        if (result != ContentDialogResult.Primary) return;
        try
        {
            var archive = Path.Combine(Settings.DataDirectory, "archive", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".json");
            AtomicFile.Write(archive, JsonSerializer.Serialize(history)); history.Clear(); SaveConversation(); RenderConversation(); ShowReady();
        }
        catch (Exception ex) { await Notice("Could not save the archive", ex.Message); }
    }
    private void Stop(object sender, RoutedEventArgs e) => pending?.Cancel();
    private async Task Notice(string title, string message) => await new ContentDialog { RequestedTheme = ElementTheme.Light, XamlRoot = Root.XamlRoot, Title = title, Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 480 }, CloseButtonText = "Return" }.ShowAsync();
    private static SolidColorBrush Brush(string hex) => new(Color.FromArgb(255, Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16)));
}
