using System.Globalization;
using BubbleAuth.Core.Models;

namespace BubbleAuth.App.Localization;

internal static class AppStrings
{
    internal static string EffectiveLanguage { get; private set; } =
        AppSettings.ResolveLanguage("auto", CultureInfo.CurrentUICulture.Name);

    internal static bool IsEnglish => EffectiveLanguage != "zh";

    internal static void Set(string? setting, string? systemCultureName = null) =>
        EffectiveLanguage = AppSettings.ResolveLanguage(setting, systemCultureName ?? CultureInfo.CurrentUICulture.Name);

    internal static string T(string zh, string en) => IsEnglish ? en : zh;
}
