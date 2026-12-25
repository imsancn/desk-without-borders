// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

using Microsoft.Win32;
using MouseWithoutBorders.Class;

namespace MouseWithoutBorders.Theme;

internal interface IThemeAware
{
    void ApplyTheme(ThemePalette palette);
}

internal static class ThemeManager
{
    private const string PersonalizeSubKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";

    private static readonly Lock SyncLock = new Lock();
    private static readonly ConditionalWeakTable<System.Windows.Forms.Form, CornerPreferenceState> ChromeAttachedForms = new ConditionalWeakTable<System.Windows.Forms.Form, CornerPreferenceState>();

    private static bool _systemEventsHooked;
    private static AppThemeMode _currentMode = AppThemeMode.System;
    private static ThemePalette _currentPalette = ThemePalette.Light;

    internal static event EventHandler ThemeChanged;

    internal static AppThemeMode CurrentMode
    {
        get
        {
            lock (SyncLock)
            {
                return _currentMode;
            }
        }
    }

    internal static ThemePalette Current
    {
        get
        {
            lock (SyncLock)
            {
                return _currentPalette;
            }
        }
    }

    internal static bool IsSystemDarkTheme()
    {
        try
        {
            RegistryKey key = null;
            if (Program.IsRunningAsSystem())
            {
                try
                {
                    var sid = Program.GetInteractiveSessionUserSid(System.Diagnostics.Process.GetCurrentProcess().SessionId);
                    key = Registry.Users.OpenSubKey($@"{sid.Value}\{PersonalizeSubKey}", writable: false);
                }
                catch
                {
                    key = null;
                }
            }

            key ??= Registry.CurrentUser.OpenSubKey(PersonalizeSubKey, writable: false);
            using (key)
            {
                object value = key?.GetValue(AppsUseLightThemeValue);
                if (value is int intValue)
                {
                    return intValue == 0;
                }

                if (value != null && int.TryParse(value.ToString(), out int parsed))
                {
                    return parsed == 0;
                }
            }
        }
        catch (Exception)
        {
        }

        return false;
    }

    internal static void Initialize(string mode)
    {
        AppThemeMode parsed = AppThemeModeExtensions.Parse(mode);
        ThemePalette resolved = ResolvePalette(parsed);
        bool hookNeeded = false;

        lock (SyncLock)
        {
            _currentMode = parsed;
            _currentPalette = resolved;
            if (!_systemEventsHooked)
            {
                _systemEventsHooked = true;
                hookNeeded = true;
            }
        }

        if (hookNeeded)
        {
            try
            {
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            }
            catch (Exception)
            {
                lock (SyncLock)
                {
                    _systemEventsHooked = false;
                }
            }
        }
    }

    internal static void SetMode(AppThemeMode mode, bool persist = false)
    {
        ThemePalette nextPalette = ResolvePalette(mode);
        bool paletteChanged;

        lock (SyncLock)
        {
            _currentMode = mode;
            paletteChanged = !ReferenceEquals(_currentPalette, nextPalette);
            _currentPalette = nextPalette;
        }

        if (persist)
        {
            Setting.Values.ThemeMode = mode.ToSettingString();
        }

        if (paletteChanged)
        {
            RaiseThemeChanged();
        }
    }

    internal static void NotifySettingsReloaded(string mode)
    {
        SetMode(AppThemeModeExtensions.Parse(mode), persist: false);
    }

    internal static void ApplyFormChrome(System.Windows.Forms.Form form, bool smallCorners = false)
    {
        if (form == null || form.IsDisposed)
        {
            return;
        }

        ThemePalette palette = Current;
        form.BackColor = palette.WindowBg;
        form.ForeColor = palette.Text;

        CornerPreferenceState state = ChromeAttachedForms.GetValue(form, _ => new CornerPreferenceState());
        state.SmallCorners = smallCorners;

        if (form.IsHandleCreated)
        {
            DwmHelper.ApplyDarkTitleBar(form.Handle, palette.IsDark);
            DwmHelper.ApplyRoundedCorners(form.Handle, smallCorners);
        }

        if (!state.HandleCreatedHooked)
        {
            state.HandleCreatedHooked = true;
            form.HandleCreated += (sender, _) =>
            {
                if (sender is System.Windows.Forms.Form f && !f.IsDisposed)
                {
                    ThemePalette active = Current;
                    DwmHelper.ApplyDarkTitleBar(f.Handle, active.IsDark);
                    DwmHelper.ApplyRoundedCorners(f.Handle, state.SmallCorners);
                }
            };
        }
    }

    internal static void ApplyThemeRecursive(System.Windows.Forms.Control root, ThemePalette palette = null)
    {
        if (root == null || root.IsDisposed)
        {
            return;
        }

        ThemePalette active = palette ?? Current;

        if (root is IThemeAware themeAware)
        {
            themeAware.ApplyTheme(active);
        }

        foreach (System.Windows.Forms.Control child in root.Controls)
        {
            ApplyThemeRecursive(child, active);
        }
    }

    private static ThemePalette ResolvePalette(AppThemeMode mode)
    {
        return mode switch
        {
            AppThemeMode.Dark => ThemePalette.Dark,
            AppThemeMode.Light => ThemePalette.Light,
            _ => IsSystemDarkTheme() ? ThemePalette.Dark : ThemePalette.Light,
        };
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.VisualStyle)
        {
            return;
        }

        bool paletteChanged;
        lock (SyncLock)
        {
            if (_currentMode != AppThemeMode.System)
            {
                return;
            }

            ThemePalette nextPalette = ResolvePalette(AppThemeMode.System);
            paletteChanged = !ReferenceEquals(_currentPalette, nextPalette);
            _currentPalette = nextPalette;
        }

        if (paletteChanged)
        {
            RaiseThemeChanged();
        }
    }

    private static void RaiseThemeChanged()
    {
        EventHandler handler = ThemeChanged;
        if (handler == null)
        {
            return;
        }

        foreach (EventHandler subscriber in handler.GetInvocationList())
        {
            try
            {
                subscriber(null, EventArgs.Empty);
            }
            catch (ObjectDisposedException)
            {
                ThemeChanged -= subscriber;
            }
        }
    }

    private sealed class CornerPreferenceState
    {
        internal bool SmallCorners;
        internal bool HandleCreatedHooked;
    }
}
