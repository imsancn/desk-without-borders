// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;

namespace MouseWithoutBorders.Theme;

internal enum AppThemeMode
{
    System,
    Light,
    Dark,
}

internal static class AppThemeModeExtensions
{
    internal static AppThemeMode Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return AppThemeMode.System;
        }

        if (string.Equals(value.Trim(), "Light", StringComparison.OrdinalIgnoreCase))
        {
            return AppThemeMode.Light;
        }

        if (string.Equals(value.Trim(), "Dark", StringComparison.OrdinalIgnoreCase))
        {
            return AppThemeMode.Dark;
        }

        return AppThemeMode.System;
    }

    internal static string Normalize(string value)
    {
        return Parse(value).ToSettingString();
    }

    internal static string ToSettingString(this AppThemeMode mode)
    {
        return mode switch
        {
            AppThemeMode.Light => "Light",
            AppThemeMode.Dark => "Dark",
            _ => "System",
        };
    }
}
