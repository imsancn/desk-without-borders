using System;
using System.IO;
using System.IO.Abstractions;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace Microsoft.PowerToys.Settings.UI.Library.Utilities
{
    public static class Helper
    {
        public static readonly IFileSystem FileSystem = new FileSystem();

        public static string UserLocalAppDataPath { get; set; } = string.Empty;

        public static string LocalApplicationDataFolder()
        {
            using var currentUser = WindowsIdentity.GetCurrent();
            var currentUserSid = currentUser.User;
            var localSystemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            if (currentUserSid != null && currentUserSid.Equals(localSystemSid) && !string.IsNullOrWhiteSpace(UserLocalAppDataPath))
            {
                return UserLocalAppDataPath;
            }

            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        public static string GetModuleFolderPath(string moduleName)
        {
            var folderName = string.IsNullOrWhiteSpace(moduleName) ? "MouseWithoutBorders" : moduleName;
            return Path.Combine(LocalApplicationDataFolder(), folderName);
        }

        public static IFileSystemWatcher GetFileWatcher(string path, Action onChangedCallback, IFileSystem fileSystem = null)
        {
            fileSystem ??= FileSystem;
            var dirPath = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dirPath) || !fileSystem.Directory.Exists(dirPath))
            {
                return null;
            }

            return CreateDebouncedWatcher(dirPath, Path.GetFileName(path), onChangedCallback, fileSystem);
        }

        public static IFileSystemWatcher GetFileWatcher(string moduleName, string fileName, Action onChangedCallback, IFileSystem fileSystem = null)
        {
            fileSystem ??= FileSystem;
            var path = GetModuleFolderPath(moduleName);
            if (!fileSystem.Directory.Exists(path))
            {
                fileSystem.Directory.CreateDirectory(path);
            }

            return CreateDebouncedWatcher(path, fileName, onChangedCallback, fileSystem);
        }

        private static IFileSystemWatcher CreateDebouncedWatcher(string dirPath, string targetFileName, Action onChangedCallback, IFileSystem fileSystem)
        {
            const int debounceMs = 150;
            var timerLock = new object();
            bool disposed = false;
            System.Threading.Timer debounceTimer = null;

            void ScheduleCallback()
            {
                lock (timerLock)
                {
                    if (disposed)
                    {
                        return;
                    }

                    debounceTimer ??= new System.Threading.Timer(
                        _ =>
                        {
                            try
                            {
                                onChangedCallback();
                            }
                            catch
                            {
                                // Callback handles its own logging.
                            }
                        },
                        null,
                        System.Threading.Timeout.Infinite,
                        System.Threading.Timeout.Infinite);

                    debounceTimer.Change(debounceMs, System.Threading.Timeout.Infinite);
                }
            }

            var watcher = fileSystem.FileSystemWatcher.New();
            watcher.Path = dirPath;
            watcher.Filter = targetFileName;
            watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime;
            watcher.Changed += (o, e) => ScheduleCallback();
            watcher.Created += (o, e) => ScheduleCallback();
            watcher.Renamed += (o, e) =>
            {
                if (string.Equals(e.Name, targetFileName, StringComparison.OrdinalIgnoreCase))
                {
                    ScheduleCallback();
                }
            };
            if (watcher is System.ComponentModel.IComponent component)
            {
                component.Disposed += (o, e) =>
                {
                    lock (timerLock)
                    {
                        disposed = true;
                        debounceTimer?.Dispose();
                        debounceTimer = null;
                    }
                };
            }
            watcher.EnableRaisingEvents = true;
            return watcher;
        }

        public static string GetKeyName(uint key)
        {
            if (key == 0)
            {
                return string.Empty;
            }

            var k = (Keys)key;
            if (key is >= 0x41 and <= 0x5A)
            {
                return ((char)key).ToString();
            }

            if (key is >= 0x30 and <= 0x39)
            {
                return ((char)key).ToString();
            }

            return k.ToString();
        }

        public static uint GetKeyValue(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return 0;
            }

            var trimmed = key.Trim();
            if (trimmed.Length == 1)
            {
                char ch = char.ToUpperInvariant(trimmed[0]);
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))
                {
                    return ch;
                }
            }

            return Enum.TryParse<Keys>(trimmed, ignoreCase: true, out var parsed) ? (uint)parsed : 0;
        }
    }
}
