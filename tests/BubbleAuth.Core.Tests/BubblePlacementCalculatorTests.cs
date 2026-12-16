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

    [Theory]
    [InlineData(0, 0, 1920, 1040, 38, 38, 24, 20, 1858, 982)]
    [InlineData(0, 0, 1920, 1040, 138, 34, 24, 20, 1758, 986)]
    [InlineData(0, 0, 1920, 1152, 188, 103, 30, 25, 1702, 1024)]
    [InlineData(80, 40, 1840, 1040, 150, 82, 24, 20, 1746, 978)]
    public void DefaultPositionAnchorsBottomRightInWorkArea(
        int workX, int workY, int workW, int workH,
        int bubbleW, int bubbleH, int rightMargin, int bottomMargin,
        int expectedX, int expectedY)
    {
        var point = BubblePlacementCalculator.CalculateDefaultBubblePosition(
            new(bubbleW, bubbleH), new(workX, workY, workW, workH), rightMargin, bottomMargin);
        Assert.Equal(new PixelPoint(expectedX, expectedY), point);
    }

    [Fact]
    public void DefaultPositionClampsSmallWorkAreaAndRejectsNegativeMargins()
    {
        var clamped = BubblePlacementCalculator.CalculateDefaultBubblePosition(
            new(100, 70), new(100, 50, 120, 90), 50, 50);
        Assert.Equal(new PixelPoint(100, 50), clamped);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BubblePlacementCalculator.CalculateDefaultBubblePosition(new(40, 40), Primary, -1, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BubblePlacementCalculator.CalculateDefaultBubblePosition(new(40, 40), Primary, 24, -1));
    }

    [Fact]
    public void FlyoutOpensAboveBottomRightDefaultBubble()
    {
        var bubbleSize = new PixelSize(150, 82);
        var defaultPos = BubblePlacementCalculator.CalculateDefaultBubblePosition(bubbleSize, Primary, 24, 20);
        var flyoutPos = BubblePlacementCalculator.CalculateFlyoutPosition(
            new(defaultPos.X, defaultPos.Y, bubbleSize.Width, bubbleSize.Height),
            new(260, 280), Primary, 4);
        Assert.Equal(new PixelPoint(1636, 654), flyoutPos);
    }
}
