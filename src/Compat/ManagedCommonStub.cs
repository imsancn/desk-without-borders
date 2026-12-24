// Standalone replacement for ManagedCommon (Logger, EventLogger, ModuleType, RunnerHelper).
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;

namespace ManagedCommon
{
    public enum ModuleType
    {
        MouseWithoutBorders = 0,
    }

    public static class RunnerHelper
    {
        /// <summary>
        /// In upstream PowerToys this exits MWB when PowerToys.exe exits.
        /// In the standalone build this is intentionally a no-op.
        /// </summary>
        public static void WaitForPowerToysRunnerExitFallback(Action callback)
        {
            _ = callback;
        }
    }

    public static class Logger
    {
        private static readonly Lock WriteLock = new();
        private static string _logDirectory = string.Empty;
        private static bool _initialized;
        private const long MaxLogFileBytes = 5 * 1024 * 1024;
        private const int MaxLogFiles = 5;

        public static string LogDirectory
        {
            get
            {
                if (!_initialized)
                {
                    InitializeLogger("\\DWB\\Logs");
                }

                return _logDirectory;
            }
        }

        public static void InitializeLogger(string logSubPath, bool isNew = false)
        {
            _ = isNew;
            lock (WriteLock)
            {
                try
                {
                    var baseDir = Microsoft.PowerToys.Settings.UI.Library.Utilities.Helper.LocalApplicationDataFolder();
                    var relative = (logSubPath ?? "\\DWB\\Logs").TrimStart('\\', '/');
                    _logDirectory = Path.Combine(baseDir, relative);
                    Directory.CreateDirectory(_logDirectory);
                    _initialized = true;
                }
                catch
                {
                    _initialized = false;
                }
            }
        }

        public static void LogInfo(string message, [CallerMemberName] string memberName = "", [CallerFilePath] string sourceFilePath = "", [CallerLineNumber] int sourceLineNumber = 0)
            => Write("INFO", message, memberName, sourceFilePath, sourceLineNumber);

        public static void LogWarning(string message, [CallerMemberName] string memberName = "", [CallerFilePath] string sourceFilePath = "", [CallerLineNumber] int sourceLineNumber = 0)
            => Write("WARN", message, memberName, sourceFilePath, sourceLineNumber);

        public static void LogError(string message, [CallerMemberName] string memberName = "", [CallerFilePath] string sourceFilePath = "", [CallerLineNumber] int sourceLineNumber = 0)
            => Write("ERROR", message, memberName, sourceFilePath, sourceLineNumber);

        public static void LogError(string message, Exception ex, [CallerMemberName] string memberName = "", [CallerFilePath] string sourceFilePath = "", [CallerLineNumber] int sourceLineNumber = 0)
            => Write("ERROR", $"{message} | {ex}", memberName, sourceFilePath, sourceLineNumber);

        private static void Write(string level, string message, string memberName, string sourceFilePath, int sourceLineNumber)
        {
            if (!_initialized)
            {
                InitializeLogger("\\DWB\\Logs");
            }

            if (string.IsNullOrEmpty(_logDirectory))
            {
                return;
            }

            lock (WriteLock)
            {
                try
                {
                    Directory.CreateDirectory(_logDirectory);
                    var date = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    var path = Path.Combine(_logDirectory, $"Log_{date}.log");

                    if (File.Exists(path) && new FileInfo(path).Length > MaxLogFileBytes)
                    {
                        var archivePath = Path.Combine(_logDirectory, $"Log_{date}_{DateTime.Now:HHmmss}.log");
                        File.Move(path, archivePath, overwrite: true);
                        CleanupOldLogs();
                    }

                    var fileName = string.IsNullOrEmpty(sourceFilePath) ? string.Empty : Path.GetFileName(sourceFilePath);
                    var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] [{fileName}::{memberName}:{sourceLineNumber}] {message}{Environment.NewLine}";
                    File.AppendAllText(path, line, Encoding.UTF8);
                }
                catch
                {
                    // Avoid crashing the app due to logging errors.
                }
            }
        }

        private static void CleanupOldLogs()
        {
            try
            {
                var files = new DirectoryInfo(_logDirectory).GetFiles("Log_*.log");
                if (files.Length <= MaxLogFiles)
                {
                    return;
                }

                Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                for (int i = MaxLogFiles; i < files.Length; i++)
                {
                    files[i].Delete();
                }
            }
            catch
            {
            }
        }
    }

    public static class EventLogger
    {
        public static void LogEvent(string message, EventLogEntryType entryType = EventLogEntryType.Information)
        {
            switch (entryType)
            {
                case EventLogEntryType.Error:
                case EventLogEntryType.FailureAudit:
                    Logger.LogError($"[Event] {message}");
                    break;
                case EventLogEntryType.Warning:
                    Logger.LogWarning($"[Event] {message}");
                    break;
                default:
                    Logger.LogInfo($"[Event] {message}");
                    break;
            }
        }
    }
}
