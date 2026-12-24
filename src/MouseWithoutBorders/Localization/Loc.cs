// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System.Globalization;

using MouseWithoutBorders.Class;

namespace MouseWithoutBorders.Localization;

internal static class Loc
{
    internal static bool IsEnglish => LanguageManager.IsEnglish;

    internal static string AppName => T("桌无界", "Desk without Borders");

    internal static string AppShortName => T("桌无界", "DWB");

    internal static string AppFullTitle => T("桌无界 (Desk without Borders)", "Desk without Borders");

    internal static string T(string zh, string en) => LanguageManager.IsEnglish ? en : zh;

    internal static string F(string zhFormat, string enFormat, params object[] args)
    {
        return string.Format(CultureInfo.CurrentCulture, LanguageManager.IsEnglish ? enFormat : zhFormat, args);
    }

    internal static string EasyMouseOptionName(EasyMouseOption opt)
    {
        return opt switch
        {
            EasyMouseOption.Enable => T("启用", "Enable"),
            EasyMouseOption.Disable => T("禁用", "Disable"),
            EasyMouseOption.Ctrl => T("按住 Ctrl", "Ctrl"),
            EasyMouseOption.Shift => T("按住 Shift", "Shift"),
            _ => T("启用", "Enable"),
        };
    }
}
