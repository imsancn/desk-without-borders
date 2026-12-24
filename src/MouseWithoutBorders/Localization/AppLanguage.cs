// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;

namespace MouseWithoutBorders.Localization;

internal enum AppLanguage
{
    System,
    ZhCn,
    EnUs,
}

internal static class AppLanguageExtensions
{
    internal static AppLanguage Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return AppLanguage.System;
        }

        string trimmed = value.Trim();
        if (string.Equals(trimmed, "zh", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "zh-CN", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "zh-Hans", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.ZhCn;
        }

        if (string.Equals(trimmed, "en", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "en-US", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.EnUs;
        }

        return AppLanguage.System;
    }

    internal static string Normalize(string value)
    {
        return Parse(value).ToSettingString();
    }

    internal static string ToSettingString(this AppLanguage language)
    {
        return language switch
        {
            AppLanguage.ZhCn => "zh-CN",
            AppLanguage.EnUs => "en-US",
            _ => "System",
        };
    }
}
