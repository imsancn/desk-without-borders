// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.IO.Abstractions;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows.Forms;

using global::PowerToys.GPOWrapper;
using Microsoft.PowerToys.Settings.UI.Library;
using Microsoft.PowerToys.Settings.UI.Library.Utilities;

// <summary>
//     Application settings.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using Microsoft.Win32;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;
using Settings.UI.Library.Attributes;

using Lock = System.Threading.Lock;
using Volatile = System.Threading.Volatile;
using SettingsHelper = Microsoft.PowerToys.Settings.UI.Library.Utilities.Helper;

[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Properties.Setting.Values.#LoadIntSetting(System.String,System.Int32)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Properties.Setting.Values.#SaveSetting(System.String,System.Object)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Properties.Setting.Values.#LoadStringSetting(System.String,System.String)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Properties.Setting.Values.#SaveSettingQWord(System.String,System.Int64)", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders.Class
{
    internal class Settings
    {
        internal bool Changed;

        private readonly SettingsUtils _settingsUtils;
        private readonly Lock _loadingSettingsLock = new Lock();
        private readonly Lock _pairingKeyLock = new Lock();
        private readonly Lock _reloadLock = new Lock();
        private readonly Lock _writeLock = new Lock();
        private InputSettings _input;

        internal InputSettings Input => Volatile.Read(ref _input);

        private void PublishInput() => Volatile.Write(ref _input, new InputSettings(_properties));
        private readonly IFileSystemWatcher _watcher;
        private readonly TaskScheduler _saveScheduler = TaskScheduler.Default;
        private readonly IPairingKeyCodec _pairingKeyCodec;
        private long _saveSequence;
        private long _settledSaveSequence;
        private string _lastWrittenJson;
        private Task _lastSaveTask = Task.CompletedTask;

        private MouseWithoutBordersProperties _properties;
        private MouseWithoutBordersSettings _settings;

        internal static bool IsProtectedMode
        {
            get
            {
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                return identity.IsSystem;
            }
        }

        // Avoid instantly saving every change to the file when updating properties.
        public bool PauseInstantSaving { get; set; }

        internal void UpdateSettingsFromJson()
        {
            lock (_reloadLock)
            {
                try
                {
                    if (_properties == null)
                    {
                        MouseWithoutBordersSettings settings = null;
                        string loadedJson = null;

                        if (!_settingsUtils.SettingsExists(MouseWithoutBordersSettings.ModuleName))
                        {
                            if (!Common.RunOnLogonDesktop && _settingsUtils.SettingsExists("MouseWithoutBorders"))
                            {
                                try
                                {
                                    var legacyJson = _settingsUtils.ReadSettingsJson("MouseWithoutBorders");
                                    var legacySettings = _settingsUtils.DeserializeSettings<MouseWithoutBordersSettings>(legacyJson);
                                    if (legacySettings != null)
                                    {
                                        legacySettings.Name = MouseWithoutBordersSettings.ModuleName;
                                        settings = legacySettings;
                                        loadedJson = settings.ToSnapshotJson();
                                        _settingsUtils.SaveSettings(loadedJson, MouseWithoutBordersSettings.ModuleName);
                                        EventLogger.LogEvent("Migrated legacy settings from MouseWithoutBorders to DWB.");
                                    }
                                }
                                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
                                {
                                    EventLogger.LogEvent($"Failed to migrate legacy settings from MouseWithoutBorders to DWB: {ex.Message}", System.Diagnostics.EventLogEntryType.Warning);
                                }
                            }

                            if (settings == null)
                            {
                                settings = new MouseWithoutBordersSettings();
                                loadedJson = settings.ToSnapshotJson();
                                if (!Common.RunOnLogonDesktop)
                                {
                                    _settingsUtils.SaveSettings(loadedJson, MouseWithoutBordersSettings.ModuleName);
                                }
                            }
                        }
                        else
                        {
                            try
                            {
                                loadedJson = _settingsUtils.ReadSettingsJson(MouseWithoutBordersSettings.ModuleName);
                                settings = _settingsUtils.DeserializeSettings<MouseWithoutBordersSettings>(loadedJson);
                                if (settings == null)
                                {
                                    throw new JsonException("Deserialized settings was null.");
                                }
                            }
                            catch (JsonException ex)
                            {
                                EventLogger.LogEvent($"Settings JSON corrupted, backing up and recreating defaults: {ex.Message}", System.Diagnostics.EventLogEntryType.Warning);
                                if (!Common.RunOnLogonDesktop)
                                {
                                    try
                                    {
                                        string settingsPath = _settingsUtils.GetSettingsFilePath(MouseWithoutBordersSettings.ModuleName);
                                        string backupPath = settingsPath + ".corrupt." + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".bak";
                                        File.Copy(settingsPath, backupPath, overwrite: true);
                                    }
                                    catch
                                    {
                                        // Best-effort backup.
                                    }
                                }

                                settings = new MouseWithoutBordersSettings();
                                loadedJson = settings.ToSnapshotJson();
                                if (!Common.RunOnLogonDesktop)
                                {
                                    _settingsUtils.SaveSettings(loadedJson, MouseWithoutBordersSettings.ModuleName);
                                }
                            }
                        }

                        if (settings != null)
                        {
                            if (IsProtectedMode && !Common.RunOnLogonDesktop && settings.Properties != null)
                            {
                                string rawKey = settings.Properties.SecurityKey?.Value;
                                if (!string.IsNullOrEmpty(rawKey) && !PairingKeyCodec.IsEncryptedValue(rawKey))
                                {
                                    try
                                    {
                                        settings.Properties.SecurityKey.Value = _pairingKeyCodec.Encrypt(rawKey);
                                        loadedJson = settings.ToSnapshotJson();
                                        _settingsUtils.SaveSettings(loadedJson, MouseWithoutBordersSettings.ModuleName);
                                        Logger.Log("Migrated plaintext pairing key to DPAPI for service mode.");
                                    }
                                    catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
                                    {
                                        Logger.Log($"Failed to migrate plaintext pairing key for service mode: {ex.Message}");
                                    }
                                }
                            }

                            ApplyLoadedSettings(
                                settings,
                                () => CustomCursor.ShowFakeMouseCursor(int.MinValue, int.MinValue),
                                () => MachineStuff.MachineMatrix = null,
                                MachineStuff.SendMachineMatrix,
                                SaveSettings,
                                loadedJson);
                        }
                    }
                    else
                    {
                        long sequence;
                        InputSettings input;
                        lock (_loadingSettingsLock)
                        {
                            sequence = _saveSequence;
                            input = _input;
                            if (PauseInstantSaving || sequence > _settledSaveSequence)
                            {
                                return;
                            }
                        }

                        var rawJson = _settingsUtils.ReadSettingsJson(MouseWithoutBordersSettings.ModuleName);
                        if (string.IsNullOrWhiteSpace(rawJson))
                        {
                            return;
                        }

                        lock (_loadingSettingsLock)
                        {
                            if (string.Equals(rawJson, _lastWrittenJson, StringComparison.Ordinal))
                            {
                                return;
                            }
                        }

                        var settings = _settingsUtils.DeserializeSettings<MouseWithoutBordersSettings>(rawJson);
                        if (settings != null)
                        {
                            ApplyLoadedSettings(
                                settings,
                                () => CustomCursor.ShowFakeMouseCursor(int.MinValue, int.MinValue),
                                () => MachineStuff.MachineMatrix = null,
                                MachineStuff.SendMachineMatrix,
                                SaveSettings,
                                rawJson,
                                sequence,
                                input);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
                {
                    EventLogger.LogEvent($"Failed to read settings: {ex.Message}", System.Diagnostics.EventLogEntryType.Error);
                }
            }
        }

        // Exercise the reload ordering with substitute cursor/cache/network/save effects in tests.
        // Production supplies the real effects above; adoption and comparison stay in this path.
        internal void ApplyLoadedSettings(
            MouseWithoutBordersSettings settings,
            Action hideFakeMouseCursor,
            Action invalidateMachineMatrix,
            Action sendMachineMatrix,
            Action saveSettings,
            string loadedJson = null,
            long? expectedSequence = null,
            InputSettings expectedInput = null)
        {
            var next = settings.Properties;
            next.ThemeMode ??= new StringProperty("System");
            next.Language ??= new StringProperty("System");
            next.FileTransferCachePath ??= new StringProperty(string.Empty);
            next.DebugOverlayOpacity ??= new IntProperty(94);
            next.DebugOverlayTopMost ??= new BoolProperty(true);
            string previousTheme, nextTheme, previousLang, nextLang;
            bool debugChanged, debugMode, overlayPrefsChanged, matrixChanged, sendMatrix, hideCursor;
            lock (_loadingSettingsLock)
            {
                // File IO and deserialization raced a local edit. The editor owns
                // the newer state even if its save has already finished.
                if (expectedSequence.HasValue && (PauseInstantSaving || expectedSequence != _saveSequence ||
                    !ReferenceEquals(expectedInput, _input)))
                {
                    return;
                }

                var previous = _properties;
                _settings = settings;
                _properties = next;
                _lastWrittenJson = loadedJson ?? _lastWrittenJson;
                PublishInput();
                if (previous == null)
                {
                    return;
                }

                previousTheme = AppThemeModeExtensions.Normalize(previous.ThemeMode?.Value);
                nextTheme = AppThemeModeExtensions.Normalize(next.ThemeMode?.Value);
                previousLang = AppLanguageExtensions.Normalize(previous.Language?.Value);
                nextLang = AppLanguageExtensions.Normalize(next.Language?.Value);
                debugMode = next.DebugMode;
                debugChanged = previous.DebugMode != debugMode;
                overlayPrefsChanged =
                    previous.DebugOverlayOpacity?.Value != next.DebugOverlayOpacity.Value ||
                    previous.DebugOverlayTopMost?.Value != next.DebugOverlayTopMost.Value;
                hideCursor = previous.DrawMouseCursor && !next.DrawMouseCursor;
                matrixChanged = !previous.MachineMatrixString.SequenceEqual(next.MachineMatrixString);
                sendMatrix = matrixChanged || previous.WrapMouse != next.WrapMouse || previous.MatrixOneRow != next.MatrixOneRow;
            }

            // Matrix and pairing code can acquire the settings lock themselves.
            // No UI, disk, or connection callbacks under the publication lock.
            if (!string.Equals(previousTheme, nextTheme, StringComparison.Ordinal))
            {
                ThemeManager.NotifySettingsReloaded(nextTheme);
            }

            if (!string.Equals(previousLang, nextLang, StringComparison.Ordinal))
            {
                LanguageManager.NotifySettingsReloaded(nextLang);
            }

            if (debugChanged)
            {
                PerformanceDiagnostics.SetEnabled(debugMode);
            }

            if (overlayPrefsChanged)
            {
                FrmDebugOverlay.ApplySettingsIfVisible();
            }

            if (hideCursor)
            {
                hideFakeMouseCursor();
            }

            if (matrixChanged)
            {
                invalidateMachineMatrix();
            }

            if (UpdateRuntimeKey())
            {
                SocketStuff.InvalidKeyFound = false;
                SocketStuff.InvalidKeyFoundOnClientSocket = false;
                InitAndCleanup.ReopenSocketDueToReadError = true;
                Common.ReopenSockets(true);
            }

            if (sendMatrix)
            {
                sendMachineMatrix();
                saveSettings();
            }
        }

        public void SaveSettings()
        {
            SaveSettings(synchronous: false);
        }

        public void SaveSettings(bool synchronous)
        {
            if (!Common.RunOnLogonDesktop)
            {
                SaveSettingsToJson(synchronous);
            }
        }

        internal void FlushPendingSaves(int timeoutMs = 2000)
        {
            Task pending;
            lock (_loadingSettingsLock)
            {
                pending = _lastSaveTask;
            }

            if (pending == null || pending.IsCompleted)
            {
                return;
            }

            try
            {
                _ = pending.Wait(timeoutMs);
            }
            catch (Exception ex)
            {
                Logger.Log($"FlushPendingSaves error: {ex.Message}");
            }
        }

        private void WriteSnapshotWithRetry(string serializedSettings, long sequence)
        {
            // Only writers can wait for file IO and retries. A failed write must
            // neither poison the watcher's self-write filter nor leave it paused.
            lock (_writeLock)
            {
                lock (_loadingSettingsLock)
                {
                    if (sequence <= _settledSaveSequence)
                    {
                        return;
                    }
                }

                bool saved = false;
                try
                {
                    for (int i = 0; i < 5; ++i)
                    {
                        try
                        {
                            _settingsUtils.SaveSettings(serializedSettings, MouseWithoutBordersSettings.ModuleName);
                            saved = true;
                            return;
                        }
                        catch (UnauthorizedAccessException ex)
                        {
                            Logger.Log($"Failed to write settings (access denied): {ex.Message}");
                            EventLogger.LogEvent($"Failed to write settings: {ex.Message}", System.Diagnostics.EventLogEntryType.Error);
                            return;
                        }
                        catch (IOException ex)
                        {
                            Logger.Log($"Failed to write settings (attempt {i + 1}/5): {ex.Message}");
                            EventLogger.LogEvent($"Failed to write settings: {ex.Message}", System.Diagnostics.EventLogEntryType.Error);
                            if (i < 4)
                            {
                                Thread.Sleep(500);
                            }
                        }
                    }
                }
                finally
                {
                    lock (_loadingSettingsLock)
                    {
                        _settledSaveSequence = sequence;
                        if (saved)
                        {
                            _lastWrittenJson = serializedSettings;
                        }
                    }
                }
            }
        }

        private void SaveSettingsToJson(bool synchronous = false)
        {
            string serializedSettings;
            long sequence;
            lock (_loadingSettingsLock)
            {
                var currentSettings = _settings;
                var settingsToSave = new MouseWithoutBordersSettings
                {
                    Name = currentSettings.Name,
                    Version = currentSettings.Version,
                    Properties = (MouseWithoutBordersProperties)_properties.Clone(),
                };

                // Capture immutable JSON before a reload or later mutation can replace the queued snapshot.
                serializedSettings = settingsToSave.ToSnapshotJson();
                sequence = ++_saveSequence;
            }

            if (synchronous)
            {
                WriteSnapshotWithRetry(serializedSettings, sequence);
                return;
            }

            Task saveTask = Task.Factory.StartNew(
                () => WriteSnapshotWithRetry(serializedSettings, sequence),
                System.Threading.CancellationToken.None,
                TaskCreationOptions.None,
                _saveScheduler);

            lock (_loadingSettingsLock)
            {
                if (_saveSequence == sequence)
                {
                    _lastSaveTask = saveTask;
                }
            }
        }

        internal Settings(IPairingKeyCodec pairingKeyCodec)
        {
            ArgumentNullException.ThrowIfNull(pairingKeyCodec);
            _pairingKeyCodec = pairingKeyCodec;
            _settingsUtils = SettingsUtils.Default;

            // Perform initial load before attaching watcher to avoid startup self-reload races.
            UpdateSettingsFromJson();

            _watcher = SettingsHelper.GetFileWatcher(MouseWithoutBordersSettings.ModuleName, "settings.json", () =>
            {
                try
                {
                    UpdateSettingsFromJson();
                }
                catch (Exception ex)
                {
                    EventLogger.LogEvent($"Failed to update settings: {ex.Message}", System.Diagnostics.EventLogEntryType.Error);
                }
            });
        }

        // Initialize the same settings state without starting a file watcher or network work.
        internal Settings(SettingsUtils settingsUtils, MouseWithoutBordersSettings settings, IPairingKeyCodec pairingKeyCodec, TaskScheduler saveScheduler = null)
        {
            ArgumentNullException.ThrowIfNull(pairingKeyCodec);
            _pairingKeyCodec = pairingKeyCodec;
            _settingsUtils = settingsUtils;
            _settings = settings;
            _properties = settings.Properties;
            _saveScheduler = saveScheduler ?? TaskScheduler.Default;
            PublishInput();
        }

        internal string Username { get; set; }

        internal string ThemeMode
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return AppThemeModeExtensions.Normalize(_properties?.ThemeMode?.Value);
                }
            }

            set
            {
                string normalized = AppThemeModeExtensions.Normalize(value);
                lock (_loadingSettingsLock)
                {
                    string current = AppThemeModeExtensions.Normalize(_properties?.ThemeMode?.Value);
                    if (!string.Equals(current, normalized, StringComparison.Ordinal))
                    {
                        _properties.ThemeMode = new StringProperty(normalized);
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal string Language
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return AppLanguageExtensions.Normalize(_properties?.Language?.Value);
                }
            }

            set
            {
                string normalized = AppLanguageExtensions.Normalize(value);
                lock (_loadingSettingsLock)
                {
                    string current = AppLanguageExtensions.Normalize(_properties?.Language?.Value);
                    if (!string.Equals(current, normalized, StringComparison.Ordinal))
                    {
                        _properties.Language = new StringProperty(normalized);
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal string FileTransferCachePath
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return FileTransferPathHelper.NormalizeConfiguredPath(_properties?.FileTransferCachePath?.Value);
                }
            }

            set
            {
                string normalized = FileTransferPathHelper.NormalizeConfiguredPath(value);
                lock (_loadingSettingsLock)
                {
                    string current = FileTransferPathHelper.NormalizeConfiguredPath(_properties?.FileTransferCachePath?.Value);
                    if (!string.Equals(current, normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        _properties.FileTransferCachePath = new StringProperty(normalized);
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal bool IsMyKeyRandom { get; set; }

        internal string MachineMatrixString
        {
            get => Input.MachineMatrixString;

            set => SetMachineMatrix(value.Split(","));
        }

        internal void SetMachineMatrix(IEnumerable<string> machineNames, bool? oneRow = null, bool? wrap = null)
        {
            lock (_loadingSettingsLock)
            {
                _properties.ReplaceMachineMatrixString(machineNames);
                _properties.MatrixOneRow = oneRow ?? _properties.MatrixOneRow;
                _properties.WrapMouse = wrap ?? _properties.WrapMouse;
                PublishInput();
                if (!PauseInstantSaving)
                {
                    SaveSettings();
                }
            }
        }

        internal string MachinePoolString
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.MachinePool.Value;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (!value.Equals(_properties.MachinePool.Value, StringComparison.OrdinalIgnoreCase))
                    {
                        _properties.MachinePool.Value = value;
                    }
                }
            }
        }

        internal string MyID => Application.ProductName + " Application";

        internal string MyIdEx => Application.ProductName + " Application-Ex";

        internal bool ShareClipboard
        {
            get
            {
                if (GPOWrapper.GetConfiguredMwbClipboardSharingEnabledValue() == GpoRuleConfigured.Disabled)
                {
                    return false;
                }

                lock (_loadingSettingsLock)
                {
                    return _properties.ShareClipboard;
                }
            }

            set
            {
                if (ShareClipboardIsGpoConfigured)
                {
                    return;
                }

                lock (_loadingSettingsLock)
                {
                    if (_properties.ShareClipboard != value)
                    {
                        _properties.ShareClipboard = value;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal bool ShareClipboardIsGpoConfigured => GPOWrapper.GetConfiguredMwbClipboardSharingEnabledValue() == GpoRuleConfigured.Disabled;

        internal bool TransferFile
        {
            get => !TransferFileIsGpoConfigured && Input.TransferFile;

            set
            {
                if (TransferFileIsGpoConfigured)
                {
                    return;
                }

                lock (_loadingSettingsLock)
                {
                    if (_properties.TransferFile != value)
                    {
                        _properties.TransferFile = value;
                        PublishInput();
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal bool TransferFileIsGpoConfigured => GPOWrapper.GetConfiguredMwbFileTransferEnabledValue() == GpoRuleConfigured.Disabled;

        internal bool MatrixOneRow
        {
            get => Input.MatrixOneRow;

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.MatrixOneRow = value;
                    PublishInput();
                    if (!PauseInstantSaving)
                    {
                        SaveSettings();
                    }
                }
            }
        }

        internal bool MatrixCircle
        {
            get => Input.MatrixCircle;

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.WrapMouse = value;
                    PublishInput();
                    if (!PauseInstantSaving)
                    {
                        SaveSettings();
                    }
                }
            }
        }

        internal int EasyMouse
        {
            get => Input.EasyMouse;

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.EasyMouse.Value = value;
                    PublishInput();
                    if (!PauseInstantSaving)
                    {
                        // Easy Mouse can be enabled or disabled through a shortcut, so a save is required.
                        SaveSettings();
                    }
                }
            }
        }

        internal bool BlockMouseAtCorners
        {
            get => Input.BlockMouseAtCorners;

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties.BlockMouseAtScreenCorners != value)
                    {
                        _properties.BlockMouseAtScreenCorners = value;
                        PublishInput();
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal bool DisableEasyMouseWhenForegroundWindowIsFullscreen
        {
            get => Input.DisableEasyMouseWhenForegroundWindowIsFullscreen;

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.DisableEasyMouseWhenForegroundWindowIsFullscreen = value;
                    PublishInput();
                }
            }
        }

        internal HashSet<string> EasyMouseFullscreenSwitchBlockExcludedApps
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.EasyMouseFullscreenSwitchBlockExcludedApps.Value;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.EasyMouseFullscreenSwitchBlockExcludedApps.Value = value;
                    PublishInput();
                }
            }
        }

        internal string Enc(string st, bool dec, DataProtectionScope protectionScope)
        {
            if (st == null || st.Length < 1)
            {
                return string.Empty;
            }

            byte[] ep = Common.GetBytesU(st);
            byte[] rv, st2;

            if (dec)
            {
                st2 = Convert.FromBase64String(st);
                rv = ProtectedData.Unprotect(st2, ep, protectionScope);
                return Common.GetStringU(rv);
            }
            else
            {
                st2 = Common.GetBytesU(st);
                rv = ProtectedData.Protect(st2, ep, protectionScope);
                return Convert.ToBase64String(rv);
            }
        }

        internal string PairingKeyDisplayText
        {
            get
            {
                if (IsProtectedMode)
                {
                    return Encryption.MyKey ?? string.Empty;
                }

                lock (_loadingSettingsLock)
                {
                    if (_pairingKeyCodec.IsEncrypted(_properties.SecurityKey.Value))
                    {
                        return PairingKeyCodec.IsEncryptedValue(_properties.SecurityKey.Value)
                            ? MouseWithoutBordersIpc.PairingConfiguredIndicator
                            : string.Empty;
                    }

                    return _properties.SecurityKey.Value;
                }
            }
        }

        internal bool IsPairingKeyModeMismatch
        {
            get
            {
                lock (_pairingKeyLock)
                {
                    var storedKey = _properties.SecurityKey.Value;
                    return !string.IsNullOrEmpty(storedKey) &&
                        (_pairingKeyCodec is DpapiPairingKeyCodec) != PairingKeyCodec.IsEncryptedValue(storedKey);
                }
            }
        }

        internal string MyKey
        {
            get
            {
                lock (_pairingKeyLock)
                {
                    if (!IsProtectedMode && string.IsNullOrEmpty(_properties.SecurityKey.Value))
                    {
                        string randomKey = Encryption.CreateDefaultKey();
                        _properties.SecurityKey.Value = _pairingKeyCodec.Encrypt(randomKey);
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }

                    // Only the settings JSON carries the encoded value; callers always receive plaintext.
                    var key = _pairingKeyCodec.Decrypt(_properties.SecurityKey.Value);
                    if (PairingKeyCodec.IsEncryptedValue(key))
                    {
                        throw new CryptographicException("The saved pairing key cannot be used in the current mode.");
                    }

                    return key;
                }
            }

            set
            {
                lock (_pairingKeyLock)
                {
                    bool reuseStoredKey = false;
                    var storedKey = _properties.SecurityKey.Value;
                    if (!string.IsNullOrEmpty(storedKey))
                    {
                        try
                        {
                            reuseStoredKey = string.Equals(_pairingKeyCodec.Decrypt(storedKey), value, StringComparison.Ordinal);
                        }
                        catch (Exception ex) when (ex is CryptographicException or ArgumentException or FormatException)
                        {
                            EventLogger.LogEvent($"Failed to compare stored pairing key: {ex.GetType().Name}", System.Diagnostics.EventLogEntryType.Warning);
                        }
                    }

                    if (!reuseStoredKey)
                    {
                        storedKey = _pairingKeyCodec.Encrypt(value);

                        // Reload adoption can replace the properties during either codec call.
                        _properties.SecurityKey.Value = storedKey;

                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal bool UpdateRuntimeKey()
        {
            string key;
            bool keyCorrupted = false;
            try
            {
                key = MyKey;
            }
            catch (Exception ex) when (ex is CryptographicException or ArgumentException or FormatException)
            {
                key = string.Empty;
                keyCorrupted = !IsPairingKeyModeMismatch;
            }

            Encryption.KeyCorrupted = keyCorrupted;
            if (Encryption.MyKey == key)
            {
                return false;
            }

            Encryption.MyKey = key;
            Encryption.MagicNumber = string.IsNullOrEmpty(key) ? 0 : Encryption.Get24BitHash(key);
            if (!string.IsNullOrEmpty(key))
            {
                Encryption.GeneratedKey = true;
            }

            return true;
        }

        internal int MyKeyDaysToExpire
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return int.MaxValue; // TODO(@yuyoyuppe): do we still need expiration mechanics now?
                }
            }
        }

        // Note(@htcfreek): Settings UI CheckBox is disabled in frmMatrix.cs > FrmMatrix_Load()
        // Note(@htcfreek): If this settings gets implemented in the future we need a Group Policy for it!
        internal bool DisableCAD
        {
            get
            {
                return false;
            }
        }

        // Note(@htcfreek): Settings UI CheckBox is disabled in frmMatrix.cs > FrmMatrix_Load()
        // Note(@htcfreek): If this settings gets implemented in the future we need a Group Policy for it!
        internal bool HideLogonLogo
        {
            get
            {
                return false;
            }
        }

        internal bool HideMouse
        {
            get => Input.HideMouse;

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties.HideMouseAtScreenEdge != value)
                    {
                        _properties.HideMouseAtScreenEdge = value;
                        PublishInput();
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal bool BlockScreenSaver
        {
            get
            {
                if (GPOWrapper.GetConfiguredMwbDisallowBlockingScreensaverValue() == GpoRuleConfigured.Enabled)
                {
                    return false;
                }

                lock (_loadingSettingsLock)
                {
                    return _properties.BlockScreenSaverOnOtherMachines;
                }
            }

            set
            {
                if (BlockScreenSaverIsGpoConfigured)
                {
                    return;
                }

                lock (_loadingSettingsLock)
                {
                    if (_properties.BlockScreenSaverOnOtherMachines != value)
                    {
                        _properties.BlockScreenSaverOnOtherMachines = value;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal bool BlockScreenSaverIsGpoConfigured => GPOWrapper.GetConfiguredMwbDisallowBlockingScreensaverValue() == GpoRuleConfigured.Enabled;

        internal bool MoveMouseRelatively
        {
            get => Input.MoveMouseRelatively;

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties.MoveMouseRelatively != value)
                    {
                        _properties.MoveMouseRelatively = value;
                        PublishInput();
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal string LastPersonalizeLogonScr
        {
            get
            {
                return string.Empty;
            }
        }

        internal uint DesMachineID
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return (uint)_properties.MachineID.Value;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.MachineID.Value = (int)value;
                }
            }
        }

        internal int LastX
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.LastX.Value;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    Common.LastX = value;
                    _properties.LastX.Value = value;
                }
            }
        }

        internal int LastY
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.LastY.Value;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    Common.LastY = value;
                    _properties.LastY.Value = value;
                }
            }
        }

        internal int PackageID
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.PackageID.Value;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.PackageID.Value = value;
                }
            }
        }

        internal bool FirstRun
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.FirstRun;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.FirstRun = value;
                    if (!PauseInstantSaving)
                    {
                        SaveSettings();
                    }
                }
            }
        }

        internal int HotKeySwitchMachine
        {
            get => Input.HotKeySwitchMachine;

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties.HotKeySwitchMachine.Value != value)
                    {
                        _properties.HotKeySwitchMachine.Value = value;
                        PublishInput();
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal HotkeySettings HotKeySwitch2AllPC
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.Switch2AllPCShortcut;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.Switch2AllPCShortcut = value;
                    PublishInput();
                }
            }
        }

        internal HotkeySettings HotKeyToggleEasyMouse
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.ToggleEasyMouseShortcut;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.ToggleEasyMouseShortcut = value;
                    PublishInput();
                }
            }
        }

        internal HotkeySettings HotKeyLockMachine
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.LockMachineShortcut;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.LockMachineShortcut = value;
                    PublishInput();
                }
            }
        }

        internal HotkeySettings HotKeyReconnect
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.ReconnectShortcut;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.ReconnectShortcut = value;
                    PublishInput();
                }
            }
        }

        internal int HotKeyExitMM
        {
            get
            {
                return 0;
            }
        }

        private int switchCount;

        internal int SwitchCount
        {
            get
            {
                return switchCount;
            }

            set
            {
                switchCount = value;
                if (!PauseInstantSaving)
                {
                    SaveSettings();
                }
            }
        }

        internal int DumpObjectsLevel => 6;

        internal int TcpPort => _properties.TCPPort.Value;

        internal bool DrawMouse
        {
            get => Input.DrawMouse;

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties.DrawMouseCursor != value)
                    {
                        _properties.DrawMouseCursor = value;
                        PublishInput();
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        [CmdConfigureIgnore]
        internal bool DrawMouseEx
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.DrawMouseEx;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.DrawMouseEx = value;
                }
            }
        }

        internal bool ReverseLookup
        {
            get
            {
                if (GPOWrapper.GetConfiguredMwbValidateRemoteIpValue() == GpoRuleConfigured.Enabled)
                {
                    return true;
                }
                else if (GPOWrapper.GetConfiguredMwbValidateRemoteIpValue() == GpoRuleConfigured.Disabled)
                {
                    return false;
                }

                lock (_loadingSettingsLock)
                {
                    return _properties.ValidateRemoteMachineIP;
                }
            }

            set
            {
                if (ReverseLookupIsGpoConfigured)
                {
                    return;
                }

                lock (_loadingSettingsLock)
                {
                    if (_properties.ValidateRemoteMachineIP != value)
                    {
                        _properties.ValidateRemoteMachineIP = value;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal bool ReverseLookupIsGpoConfigured => GPOWrapper.GetConfiguredMwbValidateRemoteIpValue() == GpoRuleConfigured.Enabled || GPOWrapper.GetConfiguredMwbValidateRemoteIpValue() == GpoRuleConfigured.Disabled;

        internal bool SameSubNetOnly
        {
            get
            {
                if (GPOWrapper.GetConfiguredMwbSameSubnetOnlyValue() == GpoRuleConfigured.Enabled)
                {
                    return true;
                }
                else if (GPOWrapper.GetConfiguredMwbSameSubnetOnlyValue() == GpoRuleConfigured.Disabled)
                {
                    return false;
                }

                lock (_loadingSettingsLock)
                {
                    return _properties.SameSubnetOnly;
                }
            }

            set
            {
                if (SameSubNetOnlyIsGpoConfigured)
                {
                    return;
                }

                lock (_loadingSettingsLock)
                {
                    if (_properties.SameSubnetOnly != value)
                    {
                        _properties.SameSubnetOnly = value;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal bool SameSubNetOnlyIsGpoConfigured => GPOWrapper.GetConfiguredMwbSameSubnetOnlyValue() == GpoRuleConfigured.Enabled || GPOWrapper.GetConfiguredMwbSameSubnetOnlyValue() == GpoRuleConfigured.Disabled;

        internal string Name2IP
        {
            get
            {
                if (GPOWrapper.GetConfiguredMwbDisableUserDefinedIpMappingRulesValue() == GpoRuleConfigured.Enabled)
                {
                    return string.Empty;
                }

                lock (_loadingSettingsLock)
                {
                    return _properties.Name2IP.Value;
                }
            }

            set
            {
                if (Name2IpIsGpoConfigured)
                {
                    return;
                }

                lock (_loadingSettingsLock)
                {
                    string normalized = value ?? string.Empty;
                    if (!string.Equals(_properties.Name2IP.Value, normalized, StringComparison.Ordinal))
                    {
                        _properties.Name2IP.Value = normalized;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal bool Name2IpIsGpoConfigured => GPOWrapper.GetConfiguredMwbDisableUserDefinedIpMappingRulesValue() == GpoRuleConfigured.Enabled;

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal string Name2IpPolicyList => GPOWrapper.GetConfiguredMwbPolicyDefinedIpMappingRules();

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal bool Name2IpPolicyListIsGpoConfigured => !string.IsNullOrWhiteSpace(Name2IpPolicyList);

        internal bool FirstCtrlShiftS
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.FirstCtrlShiftS;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.FirstCtrlShiftS = value;
                }
            }
        }

        // Was a value read from registry on original Mouse Without Border, but default should be true. We wrongly released it as false, so we're forcing true here.
        // This value wasn't changeable from UI, anyway.
        internal bool StealFocusWhenSwitchingMachine => true;

        private string deviceId;

        internal string DeviceId
        {
            get
            {
                string newGuid = Guid.NewGuid().ToString();

                if (deviceId == null || deviceId.Length != newGuid.Length)
                {
                    string defaultId = newGuid;
                    lock (_loadingSettingsLock)
                    {
                        _properties.DeviceID = defaultId;
                        deviceId = _properties.DeviceID.Value;

                        if (deviceId.Equals(defaultId, StringComparison.OrdinalIgnoreCase))
                        {
                            return _properties.DeviceID.Value;
                        }
                    }
                }

                return deviceId;
            }
        }

        // DesMachineID also uses the persisted field when changing desktops.
        // Once chosen, keep the runtime identity stable until explicit reassignment.
        private int machineId;

        internal int MachineId
        {
            get
            {
                int current = Volatile.Read(ref machineId);
                if (current != 0)
                {
                    return current;
                }

                lock (_loadingSettingsLock)
                {
                    if (machineId == 0)
                    {
                        current = _properties.MachineID.Value;
                        if (current == 0)
                        {
                            MachineId = Encryption.Ran.Next(1, int.MaxValue);
                        }
                        else
                        {
                            Volatile.Write(ref machineId, current);
                        }
                    }

                    return machineId;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    _properties.MachineID.Value = value;
                    Volatile.Write(ref machineId, value);
                    if (!PauseInstantSaving)
                    {
                        SaveSettings();
                    }
                }
            }
        }

        internal bool OneWayControlMode => false;

        internal bool OneWayClipboardMode => false;

        internal bool ShowClipNetStatus
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.ShowClipboardAndNetworkStatusMessages;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties.ShowClipboardAndNetworkStatusMessages != value)
                    {
                        _properties.ShowClipboardAndNetworkStatusMessages = value;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal bool ShowOriginalUI
        {
            get
            {
                if (GPOWrapper.GetConfiguredMwbUseOriginalUserInterfaceValue() == GpoRuleConfigured.Disabled)
                {
                    return false;
                }

                lock (_loadingSettingsLock)
                {
                    return _properties.ShowOriginalUI;
                }
            }

            set
            {
                if (GPOWrapper.GetConfiguredMwbUseOriginalUserInterfaceValue() == GpoRuleConfigured.Disabled)
                {
                    return;
                }

                lock (_loadingSettingsLock)
                {
                    _properties.ShowOriginalUI = value;
                }
            }
        }

        internal bool AllowNonConsoleSessions
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.AllowNonConsoleSessions.Value;
                }
            }
        }

        // If starting the service fails, work in not service mode.
        internal void PrepareExitServiceMode()
        {
            lock (_pairingKeyLock)
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties != null)
                    {
                        if (IsProtectedMode && PairingKeyCodec.IsEncryptedValue(_properties.SecurityKey?.Value))
                        {
                            try
                            {
                                _properties.SecurityKey.Value = _pairingKeyCodec.Decrypt(_properties.SecurityKey.Value);
                            }
                            catch (Exception ex) when (ex is CryptographicException or ArgumentException or FormatException)
                            {
                                Logger.Log($"Failed to decrypt pairing key while exiting service mode: {ex.Message}");
                            }
                        }

                        _properties.UseService = false;
                    }
                }
            }

            SaveSettings(synchronous: true);
        }

        internal bool UseService
        {
            get
            {
                if (GPOWrapper.GetConfiguredMwbAllowServiceModeValue() == GpoRuleConfigured.Disabled)
                {
                    return false;
                }

                lock (_loadingSettingsLock)
                {
                    return _properties.UseService;
                }
            }

            set
            {
                if (AllowServiceModeIsGpoConfigured)
                {
                    return;
                }

                lock (_loadingSettingsLock)
                {
                    _properties.UseService = value;
                    if (!PauseInstantSaving)
                    {
                        SaveSettings();
                    }
                }
            }
        }

        internal bool RunAsAdministrator
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.RunAsAdministrator;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties.RunAsAdministrator != value)
                    {
                        _properties.RunAsAdministrator = value;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal bool LaunchAtStartup
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.LaunchAtStartup;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    if (_properties.LaunchAtStartup != value)
                    {
                        _properties.LaunchAtStartup = value;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal bool DebugMode
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties.DebugMode;
                }
            }

            set
            {
                bool changed = false;
                lock (_loadingSettingsLock)
                {
                    if (_properties.DebugMode != value)
                    {
                        _properties.DebugMode = value;
                        changed = true;
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }

                if (changed)
                {
                    PerformanceDiagnostics.SetEnabled(value);
                }
            }
        }

        internal int DebugOverlayOpacity
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return Math.Clamp(_properties?.DebugOverlayOpacity?.Value ?? 94, 25, 100);
                }
            }

            set
            {
                int clamped = Math.Clamp(value, 25, 100);
                lock (_loadingSettingsLock)
                {
                    int current = Math.Clamp(_properties?.DebugOverlayOpacity?.Value ?? 94, 25, 100);
                    if (current != clamped)
                    {
                        _properties.DebugOverlayOpacity = new IntProperty(clamped);
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        internal bool DebugOverlayTopMost
        {
            get
            {
                lock (_loadingSettingsLock)
                {
                    return _properties?.DebugOverlayTopMost?.Value ?? true;
                }
            }

            set
            {
                lock (_loadingSettingsLock)
                {
                    bool current = _properties?.DebugOverlayTopMost?.Value ?? true;
                    if (current != value)
                    {
                        _properties.DebugOverlayTopMost = new BoolProperty(value);
                        if (!PauseInstantSaving)
                        {
                            SaveSettings();
                        }
                    }
                }
            }
        }

        [CmdConfigureIgnore]
        [JsonIgnore]
        internal bool AllowServiceModeIsGpoConfigured => GPOWrapper.GetConfiguredMwbAllowServiceModeValue() == GpoRuleConfigured.Disabled;

        // Note(@htcfreek): Settings UI CheckBox is disabled in frmMatrix.cs > FrmMatrix_Load()
        internal bool SendErrorLogV2
        {
            get
            {
                return false;
            }
        }
    }

    public static class Setting
    {
        internal static Settings Values = new Settings(CreatePairingKeyCodec());

        private static IPairingKeyCodec CreatePairingKeyCodec()
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var ownerSid = Program.ResolveSettingsIpcUserSid(
                identity.User,
                System.Diagnostics.Process.GetCurrentProcess().SessionId,
                Program.GetInteractiveSessionUserSid);
            return DpapiPairingKeyCodec.CreateForCurrentIdentity(ownerSid);
        }
    }
}
