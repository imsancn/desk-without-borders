using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.PowerToys.Settings.UI.Library.Interfaces;
using Microsoft.PowerToys.Settings.UI.Library.Utilities;

namespace Microsoft.PowerToys.Settings.UI.Library
{
    public class SettingsUtils
    {
        private const string DefaultSettingsFileName = "settings.json";
        private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
        private readonly IIOProvider _ioProvider;

        private static readonly JsonSerializerOptions ReadOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            IncludeFields = true,
        };

        public static SettingsUtils Default { get; } = new SettingsUtils();

        public SettingsUtils()
            : this(new SystemIOProvider())
        {
        }

        public SettingsUtils(IIOProvider ioProvider)
        {
            _ioProvider = ioProvider ?? throw new ArgumentNullException(nameof(ioProvider));
        }

        public string GetSettingsFilePath(string powertoy = "", string fileName = DefaultSettingsFileName)
        {
            var baseDir = Helper.GetModuleFolderPath(powertoy);
            return Path.Combine(baseDir, string.IsNullOrWhiteSpace(fileName) ? DefaultSettingsFileName : fileName);
        }

        public bool SettingsExists(string powertoy = "", string fileName = DefaultSettingsFileName)
        {
            var path = GetSettingsFilePath(powertoy, fileName);
            return _ioProvider.FileExists(path);
        }

        public void SaveSettings(string jsonSettings, string powertoy = "", string fileName = DefaultSettingsFileName)
        {
            if (string.IsNullOrEmpty(jsonSettings))
            {
                return;
            }

            var path = GetSettingsFilePath(powertoy, fileName);
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !_ioProvider.DirectoryExists(dir))
            {
                _ioProvider.CreateDirectory(dir);
            }

            if (_ioProvider is SystemIOProvider)
            {
                var tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(tempPath, jsonSettings, Utf8NoBom);
                    Exception lastError = null;
                    for (int attempt = 0; attempt < 8; attempt++)
                    {
                        try
                        {
                            File.Move(tempPath, path, overwrite: true);
                            return;
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            lastError = ex;
                            if (attempt < 7)
                            {
                                Thread.Sleep(15 * (attempt + 1));
                            }
                        }
                    }

                    throw new IOException($"Failed to atomically replace settings file '{path}'.", lastError);
                }
                finally
                {
                    try
                    {
                        if (File.Exists(tempPath))
                        {
                            File.Delete(tempPath);
                        }
                    }
                    catch
                    {
                        // Best-effort cleanup of temp file.
                    }
                }
            }

            _ioProvider.WriteAllText(path, jsonSettings);
        }

        public string ReadSettingsJson(string powertoy = "", string fileName = DefaultSettingsFileName)
        {
            var path = GetSettingsFilePath(powertoy, fileName);
            if (!_ioProvider.FileExists(path))
            {
                return null;
            }

            Exception lastError = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    return _ioProvider.ReadAllText(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    lastError = ex;
                    if (attempt < 4)
                    {
                        Thread.Sleep(40);
                    }
                }
            }

            throw new IOException($"Failed to read settings file '{path}'.", lastError);
        }

        public T DeserializeSettings<T>(string json)
            where T : ISettingsConfig
        {
            return string.IsNullOrWhiteSpace(json)
                ? default
                : JsonSerializer.Deserialize<T>(json, ReadOptions);
        }

        public T GetSettingsOrDefault<T>(string powertoy = "", string fileName = DefaultSettingsFileName)
            where T : ISettingsConfig, new()
        {
            var path = GetSettingsFilePath(powertoy, fileName);
            if (!_ioProvider.FileExists(path))
            {
                var defaultSettings = new T();
                SaveSettings(defaultSettings.ToJsonString(), powertoy, fileName);
                return defaultSettings;
            }

            var json = ReadSettingsJson(powertoy, fileName);
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new IOException($"Settings file '{path}' is empty.");
            }

            try
            {
                var settings = DeserializeSettings<T>(json);
                if (settings == null)
                {
                    throw new IOException($"Settings file '{path}' deserialized to null.");
                }

                return settings;
            }
            catch (JsonException ex)
            {
                throw new IOException($"Failed to parse settings file '{path}': {ex.Message}", ex);
            }
        }
    }
}
