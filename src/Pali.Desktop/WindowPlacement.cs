namespace Pali.Desktop;

internal readonly record struct WindowRectangle(int X, int Y, int Width, int Height);

internal static class WindowPlacement
{
    public static WindowRectangle CenterInWorkArea(int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "The display work area must have positive dimensions.");
        var windowWidth = Math.Min(1440, width);
        var windowHeight = Math.Min(960, height);
        return new(x + (width - windowWidth) / 2, y + (height - windowHeight) / 2, windowWidth, windowHeight);
    }
}
