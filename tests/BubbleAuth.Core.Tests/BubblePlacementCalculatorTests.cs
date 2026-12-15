using BubbleAuth.Core.Layout;

namespace BubbleAuth.Core.Tests;

public class BubblePlacementCalculatorTests
{
    private static readonly PixelRect Primary = new(0, 0, 1920, 1040);
    private static readonly PixelRect Left = new(-1440, -100, 1440, 900);
    private static readonly PixelRect Right = new(1920, 0, 2560, 1400);

    [Theory]
    [InlineData(-1440, -50, -1440, -50)]
    [InlineData(-1450, -120, -1440, -100)]
    [InlineData(-10, 0, 0, 0)]
    [InlineData(4400, 1390, 4400, 1340)]
    public void ChoosesMonitorByVisibleArea(int x, int y, int expectedX, int expectedY)
    {
        var rect = BubblePlacementCalculator.ClampBubbleToMonitors(new(x, y, 60, 60), [Left, Primary, Right], Primary);
        Assert.Equal(new PixelRect(expectedX, expectedY, 60, 60), rect);
    }

    [Fact]
    public void DisconnectedMonitorFallsBackToPrimary()
    {
        var rect = BubblePlacementCalculator.ClampBubbleToMonitors(new(-1440, 120, 50, 50), [Primary, Right], Primary);
        Assert.Equal(new PixelRect(0, 120, 50, 50), rect);
    }

    [Theory]
    [InlineData(-1440, -100, -1440, -32)]
    [InlineData(-60, -100, -300, -32)]
    [InlineData(-1440, 740, -1440, 532)]
    [InlineData(-60, 740, -300, 532)]
    public void FlyoutFlipsInsideEachCorner(int x, int y, int expectedX, int expectedY) =>
        Assert.Equal(new PixelPoint(expectedX, expectedY),
            BubblePlacementCalculator.CalculateFlyoutPosition(new(x, y, 60, 60), new(300, 200), Left, 8));
}
