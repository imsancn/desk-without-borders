// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Globalization;
using System.Threading;

using MouseWithoutBorders.Class;

namespace MouseWithoutBorders.Localization;

internal interface ILanguageAware
{
    void ApplyLanguage();
}

internal static class LanguageManager
{
    private static readonly Lock SyncLock = new Lock();

    private static AppLanguage _currentMode = AppLanguage.System;
    private static AppLanguage _effectiveLanguage = ResolveSystemLanguage();

    internal static event EventHandler LanguageChanged;

    internal static AppLanguage CurrentMode
    {
        get
        {
            lock (SyncLock)
            {
                return _currentMode;
            }
        }
    }

    internal static AppLanguage EffectiveLanguage
    {
        get
        {
            lock (SyncLock)
            {
                return _effectiveLanguage;
            }
        }
    }

    internal static bool IsEnglish => EffectiveLanguage == AppLanguage.EnUs;

    internal static void Initialize(string settingValue)
    {
        AppLanguage parsed = AppLanguageExtensions.Parse(settingValue);
        AppLanguage resolved = ResolveEffectiveLanguage(parsed);

        lock (SyncLock)
        {
            _currentMode = parsed;
            _effectiveLanguage = resolved;
        }
    }

    internal static void SetLanguage(AppLanguage mode, bool persist = false)
    {
        AppLanguage nextEffective = ResolveEffectiveLanguage(mode);
        bool changed;

        lock (SyncLock)
        {
            changed = _currentMode != mode || _effectiveLanguage != nextEffective;
            _currentMode = mode;
            _effectiveLanguage = nextEffective;
        }

        if (persist)
        {
            Setting.Values.Language = mode.ToSettingString();
        }

        if (changed)
        {
            RaiseLanguageChanged();
        }
    }

    internal static void NotifySettingsReloaded(string settingValue)
    {
        SetLanguage(AppLanguageExtensions.Parse(settingValue), persist: false);
    }

    private static AppLanguage ResolveEffectiveLanguage(AppLanguage mode)
    {
        return mode switch
        {
            AppLanguage.ZhCn => AppLanguage.ZhCn,
            AppLanguage.EnUs => AppLanguage.EnUs,
            _ => ResolveSystemLanguage(),
        };
    }

    private static AppLanguage ResolveSystemLanguage()
    {
        return string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "zh", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.ZhCn
            : AppLanguage.EnUs;
    }

    private static void RaiseLanguageChanged()
    {
        EventHandler handler = LanguageChanged;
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
                LanguageChanged -= subscriber;
            }
        }
    }
}
