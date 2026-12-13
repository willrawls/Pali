using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
namespace Pali.CrossPlatform;
internal static class Program
{
    [STAThread] public static void Main(string[] args) => AppBuilder.Configure<PaliApplication>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}
public sealed class PaliApplication : Application
{
    public override void Initialize() { RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light; Styles.Add(new FluentTheme()); }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) desktop.MainWindow = new GuideWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
