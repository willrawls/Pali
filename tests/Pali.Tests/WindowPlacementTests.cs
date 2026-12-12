using Pali.Desktop;
using Xunit;

namespace Pali.Tests;

public sealed class WindowPlacementTests
{
    [Theory]
    [InlineData(0, 0, 1920, 1040, 240, 40, 1440, 960)]
    [InlineData(-1920, 0, 1920, 1040, -1680, 40, 1440, 960)]
    [InlineData(100, 40, 1920, 1040, 340, 80, 1440, 960)]
    [InlineData(0, 0, 900, 1400, 0, 220, 900, 960)]
    [InlineData(0, 40, 1280, 680, 0, 40, 1280, 680)]
    public void OpensCenteredAndFitsTheDisplayWorkArea(int x, int y, int width, int height, int expectedX, int expectedY, int expectedWidth, int expectedHeight)
    {
        var actual = WindowPlacement.CenterInWorkArea(x, y, width, height);
        Assert.Equal(new WindowRectangle(expectedX, expectedY, expectedWidth, expectedHeight), actual);
    }
}
