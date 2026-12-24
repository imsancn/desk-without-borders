// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System.Drawing;

namespace MouseWithoutBorders.Theme;

internal sealed class ThemePalette
{
    private ThemePalette(
        bool isDark,
        Color windowBg,
        Color sidebarBg,
        Color cardBg,
        Color cardSubBg,
        Color border,
        Color text,
        Color mutedText,
        Color accent,
        Color accentHover,
        Color accentSoft,
        Color accentFore,
        Color success,
        Color successBg,
        Color successSolid,
        Color successSolidHover,
        Color warn,
        Color warnBg,
        Color warnBorder,
        Color error,
        Color errorBg,
        Color errorBorder,
        Color inputBg,
        Color hoverBg,
        Color pressedBg,
        Color disabledBg,
        Color disabledText,
        Color separator)
    {
        IsDark = isDark;
        WindowBg = windowBg;
        SidebarBg = sidebarBg;
        CardBg = cardBg;
        CardSubBg = cardSubBg;
        Border = border;
        Text = text;
        MutedText = mutedText;
        Accent = accent;
        AccentHover = accentHover;
        AccentSoft = accentSoft;
        AccentFore = accentFore;
        Success = success;
        SuccessBg = successBg;
        SuccessSolid = successSolid;
        SuccessSolidHover = successSolidHover;
        Warn = warn;
        WarnBg = warnBg;
        WarnBorder = warnBorder;
        Error = error;
        ErrorBg = errorBg;
        ErrorBorder = errorBorder;
        InputBg = inputBg;
        HoverBg = hoverBg;
        PressedBg = pressedBg;
        DisabledBg = disabledBg;
        DisabledText = disabledText;
        Separator = separator;
    }

    internal static ThemePalette Light { get; } = new ThemePalette(
        isDark: false,
        windowBg: ColorTranslator.FromHtml("#F3F5F8"),
        sidebarBg: ColorTranslator.FromHtml("#EAEEF4"),
        cardBg: ColorTranslator.FromHtml("#FFFFFF"),
        cardSubBg: ColorTranslator.FromHtml("#F8FAFC"),
        border: ColorTranslator.FromHtml("#DCE2EC"),
        text: ColorTranslator.FromHtml("#1B2430"),
        mutedText: ColorTranslator.FromHtml("#5F6B7A"),
        accent: ColorTranslator.FromHtml("#0067C0"),
        accentHover: ColorTranslator.FromHtml("#00559E"),
        accentSoft: ColorTranslator.FromHtml("#E6F2FC"),
        accentFore: ColorTranslator.FromHtml("#FFFFFF"),
        success: ColorTranslator.FromHtml("#0F7B0F"),
        successBg: ColorTranslator.FromHtml("#E7F6E7"),
        successSolid: ColorTranslator.FromHtml("#10893E"),
        successSolidHover: ColorTranslator.FromHtml("#0D7233"),
        warn: ColorTranslator.FromHtml("#9D5D00"),
        warnBg: ColorTranslator.FromHtml("#FFF4CE"),
        warnBorder: ColorTranslator.FromHtml("#F0D78C"),
        error: ColorTranslator.FromHtml("#C42B1C"),
        errorBg: ColorTranslator.FromHtml("#FDE7E9"),
        errorBorder: ColorTranslator.FromHtml("#F1B3AD"),
        inputBg: ColorTranslator.FromHtml("#FFFFFF"),
        hoverBg: ColorTranslator.FromHtml("#E5EAF1"),
        pressedBg: ColorTranslator.FromHtml("#D8E0EA"),
        disabledBg: ColorTranslator.FromHtml("#E8ECF1"),
        disabledText: ColorTranslator.FromHtml("#9AA4B2"),
        separator: ColorTranslator.FromHtml("#E2E7EF"));

    internal static ThemePalette Dark { get; } = new ThemePalette(
        isDark: true,
        windowBg: ColorTranslator.FromHtml("#1E2024"),
        sidebarBg: ColorTranslator.FromHtml("#16181C"),
        cardBg: ColorTranslator.FromHtml("#282B31"),
        cardSubBg: ColorTranslator.FromHtml("#22252A"),
        border: ColorTranslator.FromHtml("#3A3F49"),
        text: ColorTranslator.FromHtml("#F3F5F8"),
        mutedText: ColorTranslator.FromHtml("#A4AEBC"),
        accent: ColorTranslator.FromHtml("#4CC2FF"),
        accentHover: ColorTranslator.FromHtml("#6AD0FF"),
        accentSoft: ColorTranslator.FromHtml("#223645"),
        accentFore: ColorTranslator.FromHtml("#0D1520"),
        success: ColorTranslator.FromHtml("#6CCB5F"),
        successBg: ColorTranslator.FromHtml("#223526"),
        successSolid: ColorTranslator.FromHtml("#1F9A4B"),
        successSolidHover: ColorTranslator.FromHtml("#25B057"),
        warn: ColorTranslator.FromHtml("#FCE100"),
        warnBg: ColorTranslator.FromHtml("#363218"),
        warnBorder: ColorTranslator.FromHtml("#665E22"),
        error: ColorTranslator.FromHtml("#FF99A4"),
        errorBg: ColorTranslator.FromHtml("#3E2429"),
        errorBorder: ColorTranslator.FromHtml("#743A43"),
        inputBg: ColorTranslator.FromHtml("#1F2227"),
        hoverBg: ColorTranslator.FromHtml("#32363E"),
        pressedBg: ColorTranslator.FromHtml("#3D424C"),
        disabledBg: ColorTranslator.FromHtml("#2B2E35"),
        disabledText: ColorTranslator.FromHtml("#6B7482"),
        separator: ColorTranslator.FromHtml("#343942"));

    internal bool IsDark { get; }

    internal Color WindowBg { get; }

    internal Color SidebarBg { get; }

    internal Color CardBg { get; }

    internal Color CardSubBg { get; }

    internal Color Border { get; }

    internal Color Text { get; }

    internal Color MutedText { get; }

    internal Color Accent { get; }

    internal Color AccentHover { get; }

    internal Color AccentSoft { get; }

    internal Color AccentFore { get; }

    internal Color Success { get; }

    internal Color SuccessBg { get; }

    internal Color SuccessSolid { get; }

    internal Color SuccessSolidHover { get; }

    internal Color Warn { get; }

    internal Color WarnBg { get; }

    internal Color WarnBorder { get; }

    internal Color Error { get; }

    internal Color ErrorBg { get; }

    internal Color ErrorBorder { get; }

    internal Color InputBg { get; }

    internal Color HoverBg { get; }

    internal Color PressedBg { get; }

    internal Color DisabledBg { get; }

    internal Color DisabledText { get; }

    internal Color Separator { get; }

    internal static Font CreateUiFont(float sizePt, FontStyle style = FontStyle.Regular)
    {
        return new Font("Microsoft YaHei UI", sizePt, style, GraphicsUnit.Point);
    }

    internal static Font CreateMonoFont(float sizePt, FontStyle style = FontStyle.Regular)
    {
        return new Font("Consolas", sizePt, style, GraphicsUnit.Point);
    }
}
