using System.Text.Json;
using BubbleAuth.Core.Models;

namespace BubbleAuth.Core.Tests;

public class AppSettingsTests
{
    [Fact]
    public void CaptureProtectionDefaultsOffWhenMissingFromExistingSettings()
    {
        Assert.False(JsonSerializer.Deserialize<AppSettings>("{}")!.CaptureProtectionEnabled);
    }

    [Fact]
    public void EnforcesPinsOnAssignmentAndDeserialization()
    {
        Guid[] ids = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();
        Guid[] input = [ids[0], ids[0], ids[1], ids[2], ids[3], ids[4]];
        var settings = new AppSettings { PinnedAccountIds = input };
        input[0] = ids[4];
        Assert.Equal(ids[..3], settings.PinnedAccountIds);
        var json = JsonSerializer.Serialize(new { PinnedAccountIds = ids });
        Assert.Equal(ids[..3], JsonSerializer.Deserialize<AppSettings>(json)!.PinnedAccountIds);
    }

    [Fact]
    public void ClampsOutOfRangeNumericSettings()
    {
        Check(0, -5, 10, 0.05, -1, (1, 0, 50, 0.35, 0));
        Check(int.MaxValue, 99999, 99999, 2.0, 99999, (3600, 5000, 5000, 1.0, 1440));

        static void Check(int clipboard, int expand, int collapse, double opacity, int idle, (int, int, int, double, int) expected)
        {
            var assigned = new AppSettings
            {
                ClipboardClearSeconds = clipboard, HoverExpandDelayMs = expand, HoverCollapseGraceMs = collapse,
                BubbleOpacity = opacity, IdleAutoLockMinutes = idle
            };
            var json = JsonSerializer.Serialize(new
            {
                ClipboardClearSeconds = clipboard, HoverExpandDelayMs = expand, HoverCollapseGraceMs = collapse,
                BubbleOpacity = opacity, IdleAutoLockMinutes = idle
            });
            var loaded = JsonSerializer.Deserialize<AppSettings>(json)!;
            foreach (var settings in new[] { assigned, loaded })
                Assert.Equal(expected, (settings.ClipboardClearSeconds, settings.HoverExpandDelayMs,
                    settings.HoverCollapseGraceMs, settings.BubbleOpacity, settings.IdleAutoLockMinutes));
        }
    }

    [Fact]
    public void NormalizesResolvesAndPersistsLanguageSetting()
    {
        var defaults = new AppSettings();
        Assert.Equal("auto", defaults.Language);
        Assert.Equal("zh", AppSettings.ResolveLanguage("auto", "zh-CN"));
        Assert.Equal("zh", AppSettings.ResolveLanguage("auto", "zh-TW"));
        Assert.Equal("en", AppSettings.ResolveLanguage("auto", "en-US"));
        Assert.Equal("en", AppSettings.ResolveLanguage("auto", "ja-JP"));
        Assert.Equal("en", AppSettings.ResolveLanguage("auto", "ms-MY"));
        Assert.Equal("en", AppSettings.ResolveLanguage("auto", ""));
        Assert.Equal("en", new AppSettings { Language = "en-US" }.Language);
        Assert.Equal("zh", new AppSettings { Language = "zh-Hans" }.Language);
        Assert.Equal("en", new AppSettings { Language = "fr-FR" }.Language);
        Assert.Equal("auto", new AppSettings { Language = "" }.Language);

        foreach (var lang in new[] { "auto", "en", "zh" })
        {
            var json = JsonSerializer.Serialize(new AppSettings { Language = lang });
            Assert.Equal(lang, JsonSerializer.Deserialize<AppSettings>(json)!.Language);
        }
    }

    [Fact]
    public void PersistsSettingsAcrossStoreInstances()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new AppSettingsStore(path);
            var defaults = store.Load();
            Assert.Equal((0.94, 150, 250, 15), (defaults.BubbleOpacity, defaults.HoverExpandDelayMs,
                defaults.HoverCollapseGraceMs, defaults.ClipboardClearSeconds));
            Assert.Equal((false, true, 0, false, true), (defaults.CaptureProtectionEnabled,
                defaults.LockOnSessionSwitch, defaults.IdleAutoLockMinutes, defaults.AutoStartEnabled, defaults.PromptUnlockOnLaunch));
            var updated = new AppSettings { LastPhysicalX = -1440, LastPhysicalY = 200,
                PinnedAccountIds = [Guid.NewGuid()], CaptureProtectionEnabled = true, IdleAutoLockMinutes = 10 };
            store.Save(updated);
            var loaded = new AppSettingsStore(path).Load();
            Assert.Equal(JsonSerializer.Serialize(updated), JsonSerializer.Serialize(loaded));
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
    }
}
