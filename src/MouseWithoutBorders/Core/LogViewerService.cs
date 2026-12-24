// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Core;

internal enum LogEntryLevel
{
    Info,
    Warning,
    Error,
}

internal sealed class LogEntry
{
    internal string Timestamp { get; init; } = string.Empty;

    internal LogEntryLevel Level { get; init; }

    internal string Source { get; init; } = string.Empty;

    internal string Message { get; init; } = string.Empty;

    internal string RawText { get; init; } = string.Empty;
}

internal sealed class LogSourceItem
{
    internal string DisplayName { get; init; } = string.Empty;

    internal string FilePath { get; init; }

    internal bool IsMemory => string.IsNullOrEmpty(FilePath);

    public override string ToString() => IsMemory ? LogViewerService.MemorySourceDisplayName : DisplayName;
}

internal sealed class LogLoadResult
{
    internal string SourceLabel { get; init; } = string.Empty;

    internal IReadOnlyList<LogEntry> Entries { get; init; } = Array.Empty<LogEntry>();

    internal int TotalCount { get; init; }

    internal int ErrorCount { get; init; }

    internal int WarningCount { get; init; }

    internal bool TailTruncated { get; init; }
}

internal static partial class LogViewerService
{
    private const int MaxReadBytes = 512 * 1024;
    private static readonly LogSourceItem MemorySourceItem = new()
    {
        DisplayName = string.Empty,
        FilePath = null,
    };

    internal static string MemorySourceDisplayName => Loc.T("内存实时日志（当前会话）", "Live Memory Log (Current Session)");

    private static LogLoadResult _previewOverride;

    // Matches disk lines: [2026-12-24 14:54:26.098] [INFO] [SocketStuff.cs::AddSocket:1080] 12/24 14:54:26.098(47)New connection...
    [GeneratedRegex(@"^\[(?<ts>\d{4}-\d{2}-\d{2}\s+(?<time>\d{2}:\d{2}:\d{2}\.\d{3}))\]\s+\[(?<lvl>[A-Z]+)\]\s+\[(?<src>[^\]]*)\]\s*(?<msg>.*)$", RegexOptions.Compiled)]
    private static partial Regex DiskLineRegex();

    // Matches redundant inner timestamp prefix: 12/24 14:54:26.098(47)Message
    [GeneratedRegex(@"^\d{2}/\d{2}\s+(?<time>\d{2}:\d{2}:\d{2}\.\d{3})(?<tid>\(\d+\))(?<msg>.*)$", RegexOptions.Compiled)]
    private static partial Regex InnerPrefixRegex();

    internal static void InjectPreviewEntries(IReadOnlyList<LogEntry> entries, string sourceLabel = "Log_2026-12-24.log")
    {
        if (entries == null)
        {
            Volatile.Write(ref _previewOverride, null);
            return;
        }

        int err = 0;
        int warn = 0;
        foreach (LogEntry e in entries)
        {
            if (e.Level == LogEntryLevel.Error)
            {
                err++;
            }
            else if (e.Level == LogEntryLevel.Warning)
            {
                warn++;
            }
        }

        Volatile.Write(ref _previewOverride, new LogLoadResult
        {
            SourceLabel = sourceLabel,
            Entries = entries,
            TotalCount = entries.Count,
            ErrorCount = err,
            WarningCount = warn,
            TailTruncated = false,
        });
    }

    internal static string GetLogDirectory()
    {
        return ManagedCommon.Logger.LogDirectory;
    }

    internal static IReadOnlyList<LogSourceItem> ListSources()
    {
        var result = new List<LogSourceItem>();
        var fileItems = new List<LogSourceItem>();

        try
        {
            string dir = GetLogDirectory();
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                FileInfo[] files = new DirectoryInfo(dir).GetFiles("Log_*.log");
                Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                foreach (FileInfo fi in files)
                {
                    fileItems.Add(new LogSourceItem
                    {
                        DisplayName = $"{fi.Name} ({FormatSize(fi.Length)})",
                        FilePath = fi.FullName,
                    });
                }
            }
        }
        catch
        {
            // Ignore directory enumeration failure and fall back to memory log.
        }

        if (fileItems.Count > 0)
        {
            // Newest disk log first, then live memory log, then older disk logs.
            result.Add(fileItems[0]);
            result.Add(MemorySourceItem);
            for (int i = 1; i < fileItems.Count; i++)
            {
                result.Add(fileItems[i]);
            }
        }
        else
        {
            result.Add(MemorySourceItem);
        }

        return result;
    }

    internal static string GetSourceSignature(LogSourceItem source)
    {
        if (Volatile.Read(ref _previewOverride) != null)
        {
            return "preview";
        }

        if (source == null || source.IsMemory)
        {
            return $"mem:{Logger.MemoryLogSequence}";
        }

        try
        {
            var fi = new FileInfo(source.FilePath);
            if (!fi.Exists)
            {
                return "missing";
            }

            return $"file:{source.FilePath}:{fi.Length}:{fi.LastWriteTimeUtc.Ticks}";
        }
        catch
        {
            return "missing";
        }
    }

    internal static LogLoadResult LoadEntries(LogSourceItem source, int maxEntries = 2000)
    {
        LogLoadResult preview = Volatile.Read(ref _previewOverride);
        if (preview != null)
        {
            return preview;
        }

        bool tailTruncated = false;
        IReadOnlyList<string> lines;
        string sourceLabel;

        if (source == null || source.IsMemory)
        {
            sourceLabel = MemorySourceDisplayName;
            lines = Logger.GetRecentMemoryLogs(maxEntries);
        }
        else
        {
            sourceLabel = Path.GetFileName(source.FilePath);
            lines = ReadTailLines(source.FilePath, MaxReadBytes, out tailTruncated);
        }

        List<LogEntry> parsed = ParseLines(lines, isMemory: source == null || source.IsMemory);
        if (parsed.Count > maxEntries)
        {
            parsed.RemoveRange(0, parsed.Count - maxEntries);
            tailTruncated = true;
        }

        int errors = 0;
        int warnings = 0;
        foreach (LogEntry entry in parsed)
        {
            if (entry.Level == LogEntryLevel.Error)
            {
                errors++;
            }
            else if (entry.Level == LogEntryLevel.Warning)
            {
                warnings++;
            }
        }

        return new LogLoadResult
        {
            SourceLabel = sourceLabel,
            Entries = parsed,
            TotalCount = parsed.Count,
            ErrorCount = errors,
            WarningCount = warnings,
            TailTruncated = tailTruncated,
        };
    }

    internal static IReadOnlyList<LogEntry> FilterEntries(IReadOnlyList<LogEntry> entries, int levelFilterIndex, string keyword)
    {
        if (entries == null || entries.Count == 0)
        {
            return Array.Empty<LogEntry>();
        }

        string trimmed = keyword?.Trim();
        bool hasKeyword = !string.IsNullOrEmpty(trimmed);
        bool hasLevel = levelFilterIndex is >= 1 and <= 3;

        if (!hasKeyword && !hasLevel)
        {
            return entries;
        }

        var filtered = new List<LogEntry>(entries.Count);
        foreach (LogEntry entry in entries)
        {
            if (hasLevel)
            {
                bool levelMatch = levelFilterIndex switch
                {
                    1 => entry.Level == LogEntryLevel.Error,
                    2 => entry.Level == LogEntryLevel.Warning,
                    3 => entry.Level == LogEntryLevel.Info,
                    _ => true,
                };
                if (!levelMatch)
                {
                    continue;
                }
            }

            if (hasKeyword)
            {
                bool textMatch =
                    entry.Message.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                    entry.Source.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                    entry.Timestamp.Contains(trimmed, StringComparison.OrdinalIgnoreCase);
                if (!textMatch)
                {
                    continue;
                }
            }

            filtered.Add(entry);
        }

        return filtered;
    }

    internal static string BuildRtfDocument(IReadOnlyList<LogEntry> entries, ThemePalette palette, float fontSizePt = 8.5f, int maxDisplayEntries = 500)
    {
        ThemePalette p = palette ?? ThemeManager.Current;
        int fsHalfPt = Math.Max(12, (int)Math.Round(fontSizePt * 2f));

        var sb = new StringBuilder(Math.Max(1024, (entries?.Count ?? 1) * 160));
        sb.Append(@"{\rtf1\ansi\ansicpg936\deff0\uc1");
        sb.Append(@"{\fonttbl{\f0\fmodern Consolas;}{\f1\fnil Microsoft YaHei UI;}}");
        sb.Append(@"{\colortbl;");
        AppendRtfColor(sb, p.Text);      // \cf1
        AppendRtfColor(sb, p.MutedText); // \cf2
        AppendRtfColor(sb, p.Accent);    // \cf3
        AppendRtfColor(sb, p.Warn);      // \cf4
        AppendRtfColor(sb, p.Error);     // \cf5
        sb.Append('}');
        sb.Append(CultureInfo.InvariantCulture, $@"\viewkind4\f0\fs{fsHalfPt} ");

        if (entries == null || entries.Count == 0)
        {
            sb.Append(@"\cf2 ");
            AppendRtfEscaped(sb, Loc.T("暂无符合条件的日志记录。", "No matching log entries."));
            sb.Append('}');
            return sb.ToString();
        }

        int start = Math.Max(0, entries.Count - maxDisplayEntries);
        for (int i = start; i < entries.Count; i++)
        {
            LogEntry entry = entries[i];
            if (i > start)
            {
                sb.Append(@"\par ");
            }

            if (!string.IsNullOrEmpty(entry.Timestamp))
            {
                sb.Append(@"\cf2 ");
                AppendRtfEscaped(sb, entry.Timestamp);
                sb.Append(' ');
            }

            (string tag, int cfIndex) = entry.Level switch
            {
                LogEntryLevel.Error => ("[ERR]", 5),
                LogEntryLevel.Warning => ("[WRN]", 4),
                _ => ("[INF]", 3),
            };
            sb.Append(CultureInfo.InvariantCulture, $@"\b\cf{cfIndex} {tag}\b0  ");

            if (!string.IsNullOrEmpty(entry.Source))
            {
                sb.Append(@"\cf2 [");
                AppendRtfEscaped(sb, entry.Source);
                sb.Append(@"] ");
            }

            string msg = entry.Message ?? string.Empty;
            int nl = msg.IndexOf('\n');
            int msgCf = entry.Level == LogEntryLevel.Error ? 5 : 1;
            if (nl < 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $@"\cf{msgCf} ");
                AppendRtfEscaped(sb, msg.TrimEnd('\r'));
            }
            else
            {
                sb.Append(CultureInfo.InvariantCulture, $@"\cf{msgCf} ");
                AppendRtfEscaped(sb, msg[..nl].TrimEnd('\r'));

                string rest = msg[(nl + 1)..];
                string[] contLines = rest.Split('\n');
                foreach (string rawCont in contLines)
                {
                    string cont = rawCont.TrimEnd('\r');
                    if (cont.Length == 0)
                    {
                        continue;
                    }

                    sb.Append(@"\line\cf2     ");
                    AppendRtfEscaped(sb, cont);
                }
            }
        }

        sb.Append('}');
        return sb.ToString();
    }

    internal static string FormatPlainText(IReadOnlyList<LogEntry> entries)
    {
        if (entries == null || entries.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, entries.Select(e => e.RawText));
    }

    private static List<LogEntry> ParseLines(IReadOnlyList<string> lines, bool isMemory)
    {
        var entries = new List<LogEntry>(Math.Min(lines.Count, 2048));
        string secretKey = Encryption.MyKey;
        bool hasKey = !string.IsNullOrEmpty(secretKey);

        string curTs = null;
        LogEntryLevel curLevel = LogEntryLevel.Info;
        string curSrc = null;
        StringBuilder curMsg = null;
        StringBuilder curRaw = null;

        void FlushCurrent()
        {
            if (curMsg == null)
            {
                return;
            }

            string messageText = curMsg.ToString();
            LogEntryLevel finalLevel = ClassifyLevel(curLevel, messageText);
            entries.Add(new LogEntry
            {
                Timestamp = curTs ?? string.Empty,
                Level = finalLevel,
                Source = curSrc ?? string.Empty,
                Message = messageText,
                RawText = curRaw?.ToString() ?? messageText,
            });
            curMsg = null;
            curRaw = null;
        }

        foreach (string rawLine in lines)
        {
            string line = hasKey && rawLine.Contains(secretKey, StringComparison.Ordinal)
                ? rawLine.Replace(secretKey, "<private_data>", StringComparison.Ordinal)
                : rawLine;

            if (line.Length == 0)
            {
                continue;
            }

            if (!isMemory)
            {
                Match dm = DiskLineRegex().Match(line);
                if (dm.Success)
                {
                    FlushCurrent();
                    curTs = dm.Groups["time"].Value;
                    curLevel = ParseLevelTag(dm.Groups["lvl"].Value);
                    curSrc = ShortenSource(dm.Groups["src"].Value);

                    string body = dm.Groups["msg"].Value;
                    Match im = InnerPrefixRegex().Match(body);
                    if (im.Success)
                    {
                        body = $"{im.Groups["tid"].Value} {im.Groups["msg"].Value}";
                    }

                    curMsg = new StringBuilder(body);
                    curRaw = new StringBuilder(line);
                    continue;
                }

                // Continuation line (e.g., exception stack trace).
                if (curMsg != null)
                {
                    curMsg.Append('\n').Append(line);
                    curRaw.Append('\n').Append(line);
                    continue;
                }

                // Orphan line before first valid header (e.g., after tail seek).
                curTs = string.Empty;
                curLevel = LogEntryLevel.Info;
                curSrc = string.Empty;
                curMsg = new StringBuilder(line);
                curRaw = new StringBuilder(line);
            }
            else
            {
                Match im = InnerPrefixRegex().Match(line);
                if (im.Success)
                {
                    FlushCurrent();
                    curTs = im.Groups["time"].Value;
                    curLevel = LogEntryLevel.Info;
                    curSrc = string.Empty;
                    curMsg = new StringBuilder($"{im.Groups["tid"].Value} {im.Groups["msg"].Value}");
                    curRaw = new StringBuilder(line);
                }
                else if (curMsg != null)
                {
                    curMsg.Append('\n').Append(line);
                    curRaw.Append('\n').Append(line);
                }
                else
                {
                    curTs = string.Empty;
                    curLevel = LogEntryLevel.Info;
                    curSrc = string.Empty;
                    curMsg = new StringBuilder(line);
                    curRaw = new StringBuilder(line);
                }
            }
        }

        FlushCurrent();
        return entries;
    }

    private static LogEntryLevel ParseLevelTag(string tag)
    {
        return tag switch
        {
            "ERROR" or "ERR" or "FATAL" or "CRITICAL" => LogEntryLevel.Error,
            "WARN" or "WARNING" => LogEntryLevel.Warning,
            _ => LogEntryLevel.Info,
        };
    }

    private static LogEntryLevel ClassifyLevel(LogEntryLevel tagLevel, string message)
    {
        if (tagLevel == LogEntryLevel.Error)
        {
            return LogEntryLevel.Error;
        }

        if (message.Contains("!Exception!:", StringComparison.Ordinal) ||
            message.Contains("Exception:", StringComparison.Ordinal))
        {
            return LogEntryLevel.Error;
        }

        if (tagLevel == LogEntryLevel.Warning ||
            message.Contains("Warning", StringComparison.OrdinalIgnoreCase))
        {
            return LogEntryLevel.Warning;
        }

        return LogEntryLevel.Info;
    }

    private static string ShortenSource(string rawSource)
    {
        if (string.IsNullOrWhiteSpace(rawSource))
        {
            return string.Empty;
        }

        // Turn "SocketStuff.cs::AddSocket:1080" -> "SocketStuff.cs:1080" for compact display.
        int sep = rawSource.IndexOf("::", StringComparison.Ordinal);
        if (sep > 0)
        {
            int colon = rawSource.LastIndexOf(':');
            if (colon > sep + 1)
            {
                return rawSource[..sep] + rawSource[colon..];
            }

            return rawSource[..sep];
        }

        return rawSource;
    }

    private static List<string> ReadTailLines(string path, int maxBytes, out bool truncated)
    {
        truncated = false;
        var lines = new List<string>();
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            long startPos = 0;
            if (fs.Length > maxBytes)
            {
                startPos = fs.Length - maxBytes;
                truncated = true;
                fs.Seek(startPos, SeekOrigin.Begin);
            }

            using var sr = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            if (truncated)
            {
                // Discard likely partial first line after seeking into the middle of UTF-8 stream.
                _ = sr.ReadLine();
            }

            string line;
            while ((line = sr.ReadLine()) != null)
            {
                lines.Add(line);
            }
        }
        catch
        {
            // Return empty list if file disappeared or became unreadable.
        }

        return lines;
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        if (bytes < 1024 * 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:F0} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024.0):F1} MB");
    }

    private static void AppendRtfColor(StringBuilder sb, Color c)
    {
        sb.Append(CultureInfo.InvariantCulture, $@"\red{c.R}\green{c.G}\blue{c.B};");
    }

    private static void AppendRtfEscaped(StringBuilder sb, string text)
    {
        foreach (char ch in text)
        {
            switch (ch)
            {
                case '\\':
                    sb.Append(@"\\");
                    break;
                case '{':
                    sb.Append(@"\{");
                    break;
                case '}':
                    sb.Append(@"\}");
                    break;
                default:
                    if (ch < 0x20)
                    {
                        sb.Append(' ');
                    }
                    else if (ch <= 0x7F)
                    {
                        sb.Append(ch);
                    }
                    else
                    {
                        sb.Append(CultureInfo.InvariantCulture, $@"\u{(short)ch}?");
                    }

                    break;
            }
        }
    }
}
