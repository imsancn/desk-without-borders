// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.IO;
using System.Linq;

using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders.Core;

internal static class FileTransferPathHelper
{
    internal const string ClipboardCacheSubfolderName = "ClipboardCache";

    private static readonly char[] InvalidCustomPathChars = Path.GetInvalidPathChars()
        .Concat(new[] { '*', '?' })
        .Distinct()
        .ToArray();

    internal static bool TryValidateCustomPath(string rawPath, out string normalizedPath, out string errorMessage)
    {
        normalizedPath = string.Empty;
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return true;
        }

        string trimmed = rawPath.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            trimmed = trimmed[1..^1].Trim();
        }

        if (trimmed.Length == 0)
        {
            return true;
        }

        if (trimmed.Any(static ch => char.IsControl(ch)) || trimmed.IndexOfAny(InvalidCustomPathChars) >= 0)
        {
            errorMessage = Loc.T(
                "路径包含无效字符，请重新选择本地目录。",
                "Path contains invalid characters. Please choose a valid local folder.");
            return false;
        }

        if (trimmed.StartsWith(@"\\", StringComparison.Ordinal) || trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            errorMessage = Loc.T(
                "不支持网络路径 (UNC) 或设备路径，请选择本机磁盘目录。",
                "Network (UNC) and device paths are not supported. Please choose a local disk folder.");
            return false;
        }

        if (!Path.IsPathFullyQualified(trimmed))
        {
            errorMessage = Loc.T(
                "请输入完整的绝对路径（例如 D:\\DWB\\Transfers）。",
                "Please enter a full absolute path (for example D:\\DWB\\Transfers).");
            return false;
        }

        try
        {
            string fullPath = Path.GetFullPath(trimmed);
            string root = Path.GetPathRoot(fullPath);
            if (!string.IsNullOrEmpty(root) && string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase))
            {
                normalizedPath = EnsureTrailingSeparator(fullPath);
            }
            else
            {
                normalizedPath = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }

            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            errorMessage = Loc.T(
                "路径格式无效，请重新选择本地目录。",
                "Invalid path format. Please choose a valid local folder.");
            return false;
        }
    }

    internal static string NormalizeConfiguredPath(string rawPath)
    {
        return TryValidateCustomPath(rawPath, out string normalized, out _)
            ? normalized
            : string.Empty;
    }

    internal static string EnsureTrailingSeparator(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        return path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
            ? path
            : path + Path.DirectorySeparatorChar;
    }

    internal static string GetDefaultDragDropDirectory(Func<string> getDesktopPath = null)
    {
        string desktop = (getDesktopPath ?? (() => Environment.GetFolderPath(Environment.SpecialFolder.Desktop)))();
        return EnsureTrailingSeparator(Path.Combine(desktop, "DWB"));
    }

    internal static string ResolveDragDropDirectory(string configuredPath, Func<string> getDesktopPath = null)
    {
        string normalized = NormalizeConfiguredPath(configuredPath);
        return normalized.Length > 0
            ? EnsureTrailingSeparator(normalized)
            : GetDefaultDragDropDirectory(getDesktopPath);
    }

    internal static string ResolveClipboardCacheDirectory(
        string configuredPath,
        bool isSystemDesktop,
        string binaryName,
        Func<string> getProgramFilesPath = null,
        Func<string> getDesktopPath = null)
    {
        string safeBinaryName = string.IsNullOrWhiteSpace(binaryName) ? "DWB" : binaryName;

        if (isSystemDesktop)
        {
            string programFiles = (getProgramFilesPath ?? (() => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)))();
            return EnsureTrailingSeparator(Path.Combine(programFiles, safeBinaryName, "ScreenCaptures"));
        }

        string normalized = NormalizeConfiguredPath(configuredPath);
        if (normalized.Length > 0)
        {
            return EnsureTrailingSeparator(Path.Combine(normalized, ClipboardCacheSubfolderName));
        }

        string desktop = (getDesktopPath ?? (() => Environment.GetFolderPath(Environment.SpecialFolder.Desktop)))();
        return EnsureTrailingSeparator(Path.Combine(desktop, safeBinaryName, "ScreenCaptures"));
    }
}
