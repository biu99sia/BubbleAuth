using Microsoft.Win32;

namespace BubbleAuth.App.Services;

internal static class AutoStartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return string.Equals(key?.GetValue("BubbleAuth") as string, $"\"{Environment.ProcessPath}\"", StringComparison.OrdinalIgnoreCase);
    }
    internal static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue("BubbleAuth", $"\"{Environment.ProcessPath}\"", RegistryValueKind.String);
        else key.DeleteValue("BubbleAuth", false);
    }
}
