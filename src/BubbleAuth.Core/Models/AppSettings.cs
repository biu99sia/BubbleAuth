namespace BubbleAuth.Core.Models;

public sealed class AppSettings
{
    private double bubbleOpacity = 0.94;
    private int hoverExpandDelayMs = 150;
    private int hoverCollapseGraceMs = 250;
    private int clipboardClearSeconds = 15;
    private int idleAutoLockMinutes;
    private string language = "auto";

    public int? LastPhysicalX { get; set; }
    public int? LastPhysicalY { get; set; }
    private IReadOnlyList<Guid> pinned = Array.Empty<Guid>();
    public IReadOnlyList<Guid> PinnedAccountIds
    {
        get => pinned;
        set => pinned = Array.AsReadOnly((value ?? Array.Empty<Guid>()).Distinct().Take(3).ToArray());
    }
    public double BubbleOpacity
    {
        get => bubbleOpacity;
        set => bubbleOpacity = double.IsNaN(value) ? 0.94 : Math.Clamp(value, 0.35, 1.0);
    }
    public int HoverExpandDelayMs
    {
        get => hoverExpandDelayMs;
        set => hoverExpandDelayMs = Math.Clamp(value, 0, 5000);
    }
    public int HoverCollapseGraceMs
    {
        get => hoverCollapseGraceMs;
        set => hoverCollapseGraceMs = Math.Clamp(value, 50, 5000);
    }
    public int ClipboardClearSeconds
    {
        get => clipboardClearSeconds;
        set => clipboardClearSeconds = Math.Clamp(value, 1, 3600);
    }
    public bool CaptureProtectionEnabled { get; set; } = true;
    public bool LockOnSessionSwitch { get; set; } = true;
    public int IdleAutoLockMinutes
    {
        get => idleAutoLockMinutes;
        set => idleAutoLockMinutes = Math.Clamp(value, 0, 1440);
    }
    public bool AutoStartEnabled { get; set; }
    public bool PromptUnlockOnLaunch { get; set; } = true;
    public string Language
    {
        get => language;
        set => language = NormalizeLanguage(value);
    }

    public static string NormalizeLanguage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "auto";
        string trimmed = value.Trim();
        if (trimmed.Equals("auto", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("system", StringComparison.OrdinalIgnoreCase))
            return "auto";
        if (trimmed.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return "zh";
        if (trimmed.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return "en";
        return "en";
    }

    public static string ResolveLanguage(string? setting, string? systemCultureName)
    {
        string normalized = NormalizeLanguage(setting);
        if (normalized is "en" or "zh") return normalized;
        return !string.IsNullOrWhiteSpace(systemCultureName) &&
               systemCultureName.Trim().StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? "zh"
            : "en";
    }
}
