namespace BubbleAuth.Core.Layout;

public readonly record struct PixelPoint(int X, int Y);
public readonly record struct PixelSize(int Width, int Height);
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    internal long Right => (long)X + Width;
    internal long Bottom => (long)Y + Height;
}

public static class BubblePlacementCalculator
{
    public static PixelRect ClampBubbleToMonitors(PixelRect bubble, IReadOnlyList<PixelRect> monitorWorkAreas,
        PixelRect primaryWorkArea)
    {
        var target = primaryWorkArea;
        long largest = 0;
        foreach (var monitor in monitorWorkAreas)
        {
            long width = Math.Max(0, Math.Min(bubble.Right, monitor.Right) - Math.Max(bubble.X, monitor.X));
            long height = Math.Max(0, Math.Min(bubble.Bottom, monitor.Bottom) - Math.Max(bubble.Y, monitor.Y));
            long overlap = width * height;
            if (overlap > largest || (overlap > 0 && overlap == largest && monitor == primaryWorkArea))
            {
                largest = overlap;
                target = monitor;
            }
        }
        var position = ClampPoint(bubble.X, bubble.Y, new(bubble.Width, bubble.Height), target);
        return bubble with { X = position.X, Y = position.Y };
    }

    public static PixelPoint CalculateFlyoutPosition(PixelRect bubble, PixelSize flyoutSize,
        PixelRect activeMonitorWorkArea, int gapPx)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(gapPx);
        var area = activeMonitorWorkArea;
        long x = (long)bubble.X + flyoutSize.Width <= area.Right ? bubble.X : bubble.Right - flyoutSize.Width;
        long below = bubble.Bottom + gapPx;
        long above = (long)bubble.Y - gapPx - flyoutSize.Height;
        long spaceBelow = area.Bottom - below;
        long spaceAbove = (long)bubble.Y - gapPx - area.Y;
        long y = spaceBelow >= flyoutSize.Height || spaceBelow >= spaceAbove ? below : above;
        return ClampPoint(x, y, flyoutSize, area);
    }

    /// <summary>Calculates the default bottom-right primary work-area position for a bubble.</summary>
    public static PixelPoint CalculateDefaultBubblePosition(PixelSize bubbleSize, PixelRect primaryWorkArea,
        int rightMarginPx, int bottomMarginPx)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rightMarginPx);
        ArgumentOutOfRangeException.ThrowIfNegative(bottomMarginPx);
        long x = primaryWorkArea.Right - bubbleSize.Width - rightMarginPx;
        long y = primaryWorkArea.Bottom - bubbleSize.Height - bottomMarginPx;
        return ClampPoint(x, y, bubbleSize, primaryWorkArea);
    }

    private static PixelPoint ClampPoint(long x, long y, PixelSize size, PixelRect area)
    {
        if (size.Width <= 0 || size.Height <= 0 || size.Width > area.Width || size.Height > area.Height)
            throw new ArgumentOutOfRangeException(nameof(size), "The rectangle must fit inside the work area.");
        return new(checked((int)Math.Clamp(x, area.X, area.Right - size.Width)),
            checked((int)Math.Clamp(y, area.Y, area.Bottom - size.Height)));
    }
}
