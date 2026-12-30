// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

using Microsoft.Win32;
using MouseWithoutBorders.Core;

namespace MouseWithoutBorders.Class;

internal enum StartupMode
{
    None,
    RegistryRun,
    ScheduledTask,
    WindowsService,
}

internal enum StartupApplyStatus
{
    Succeeded,
    Canceled,
    Failed,
}

internal readonly record struct StartupOperationResult(StartupApplyStatus Status, StartupMode ActiveMode, string ErrorMessage);

internal static class StartupManager
{
    internal const string RegistryRunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string StartupApprovedRunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    internal const string RegistryValueName = "Desk without Borders";
    internal const string LegacyRegistryValueName = "DWB";
    internal const string ScheduledTaskName = @"DeskWithoutBorders\AutoStart";
    internal const string LegacyScheduledTaskName = @"DWB\AutoStart";

    internal const string CliTaskArg = "SetStartup:Task";
    internal const string CliServiceArg = "SetStartup:Service";
    internal const string CliDisableArg = "SetStartup:Disable";
    internal const string SyncStartupArg = "SyncStartup";

    internal static StartupMode ResolveDesiredMode(bool enabled, bool useService, bool runAsAdmin)
    {
        if (!enabled)
        {
            return StartupMode.None;
        }

        if (useService)
        {
            return StartupMode.WindowsService;
        }

        return runAsAdmin ? StartupMode.ScheduledTask : StartupMode.RegistryRun;
    }

    internal static string BuildRegistryCommand(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return string.Empty;
        }

        string trimmed = executablePath.Trim().Trim('"');
        return string.IsNullOrWhiteSpace(trimmed) ? string.Empty : $"\"{trimmed}\"";
    }

    internal static string ExtractExecutablePathFromCommand(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return string.Empty;
        }

        string trimmed = commandLine.Trim();
        if (trimmed[0] == '"')
        {
            int closing = trimmed.IndexOf('"', 1);
            return closing > 1 ? trimmed[1..closing] : trimmed.Trim('"');
        }

        int space = trimmed.IndexOfAny([' ', '\t']);
        return space > 0 ? trimmed[..space] : trimmed;
    }

    internal static bool IsStartupApprovedByteEnabled(byte[] raw)
    {
        // Windows Explorer StartupApproved uses even first bytes (e.g. 0x02/0x06) for enabled, odd (0x03/0x07) for disabled.
        return raw == null || raw.Length == 0 || (raw[0] & 0x01) == 0;
    }

    internal static string BuildScheduledTaskXml(string executablePath, string userSid)
    {
        string exe = (executablePath ?? string.Empty).Trim().Trim('"');
        string workDir = Path.GetDirectoryName(exe) ?? string.Empty;
        string escapedExe = SecurityElement.Escape(exe) ?? string.Empty;
        string escapedWorkDir = SecurityElement.Escape(workDir) ?? string.Empty;
        string escapedSid = SecurityElement.Escape(userSid?.Trim() ?? string.Empty);

        string triggerUserId = string.IsNullOrWhiteSpace(escapedSid)
            ? string.Empty
            : $"\r\n      <UserId>{escapedSid}</UserId>";
        string principalUserId = string.IsNullOrWhiteSpace(escapedSid)
            ? string.Empty
            : $"\r\n      <UserId>{escapedSid}</UserId>";

        return
            $"<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
            $"<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
            $"  <RegistrationInfo>\r\n" +
            $"    <Description>Desk without Borders (DWB) elevated startup task</Description>\r\n" +
            $"  </RegistrationInfo>\r\n" +
            $"  <Triggers>\r\n" +
            $"    <LogonTrigger>\r\n" +
            $"      <Enabled>true</Enabled>{triggerUserId}\r\n" +
            $"      <Delay>PT2S</Delay>\r\n" +
            $"    </LogonTrigger>\r\n" +
            $"  </Triggers>\r\n" +
            $"  <Principals>\r\n" +
            $"    <Principal id=\"Author\">{principalUserId}\r\n" +
            $"      <LogonType>InteractiveToken</LogonType>\r\n" +
            $"      <RunLevel>HighestAvailable</RunLevel>\r\n" +
            $"    </Principal>\r\n" +
            $"  </Principals>\r\n" +
            $"  <Settings>\r\n" +
            $"    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
            $"    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
            $"    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
            $"    <AllowHardTerminate>false</AllowHardTerminate>\r\n" +
            $"    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
            $"    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
            $"    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
            $"    <Enabled>true</Enabled>\r\n" +
            $"    <Hidden>false</Hidden>\r\n" +
            $"    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
            $"    <Priority>7</Priority>\r\n" +
            $"  </Settings>\r\n" +
            $"  <Actions Context=\"Author\">\r\n" +
            $"    <Exec>\r\n" +
            $"      <Command>{escapedExe}</Command>\r\n" +
            $"      <WorkingDirectory>{escapedWorkDir}</WorkingDirectory>\r\n" +
            $"    </Exec>\r\n" +
            $"  </Actions>\r\n" +
            $"</Task>\r\n";
    }

    internal static bool TryParseCliCommand(string[] args, out StartupMode mode, out string exePath, out string userSid)
    {
        mode = StartupMode.None;
        exePath = string.Empty;
        userSid = string.Empty;

        if (args == null || args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
        {
            return false;
        }

        string cmd = args[1].Trim();
        if (string.Equals(cmd, CliTaskArg, StringComparison.OrdinalIgnoreCase))
        {
            mode = StartupMode.ScheduledTask;
            exePath = args.Length > 2 ? (args[2] ?? string.Empty).Trim().Trim('"') : string.Empty;
            userSid = args.Length > 3 ? (args[3] ?? string.Empty).Trim().Trim('"') : string.Empty;
            return true;
        }

        if (string.Equals(cmd, CliServiceArg, StringComparison.OrdinalIgnoreCase))
        {
            mode = StartupMode.WindowsService;
            return true;
        }

        if (string.Equals(cmd, CliDisableArg, StringComparison.OrdinalIgnoreCase))
        {
            mode = StartupMode.None;
            return true;
        }

        return false;
    }

    internal static bool IsRegistryRunEnabled(out string registeredExePath)
    {
        registeredExePath = string.Empty;
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            using RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RegistryRunSubKey, writable: false);
            string matchedName = RegistryValueName;
            string rawCmd = runKey?.GetValue(RegistryValueName) as string;
            if (string.IsNullOrWhiteSpace(rawCmd))
            {
                matchedName = LegacyRegistryValueName;
                rawCmd = runKey?.GetValue(LegacyRegistryValueName) as string;
            }

            if (string.IsNullOrWhiteSpace(rawCmd))
            {
                return false;
            }

            registeredExePath = ExtractExecutablePathFromCommand(rawCmd);

            using RegistryKey approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunSubKey, writable: false);
            byte[] approved = approvedKey?.GetValue(matchedName) as byte[];
            return IsStartupApprovedByteEnabled(approved);
        }
        catch (Exception ex)
        {
            Logger.Log($"IsRegistryRunEnabled failed: {ex.Message}");
            return false;
        }
    }

    internal static bool IsScheduledTaskInstalled()
    {
        return IsNamedScheduledTaskInstalled(ScheduledTaskName) ||
               IsNamedScheduledTaskInstalled(LegacyScheduledTaskName);
    }

    private static bool IsNamedScheduledTaskInstalled(string taskName)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(taskName))
        {
            return false;
        }

        int exit = RunProcess(
            Path.Combine(Environment.SystemDirectory, "schtasks.exe"),
            $"/Query /TN \"{taskName}\"",
            out _,
            timeoutMs: 10000);
        return exit == 0;
    }

    internal static bool IsServiceAutoStart()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        int exit = RunProcess(
            Path.Combine(Environment.SystemDirectory, "sc.exe"),
            $"qc {ServiceModeManager.ServiceName}",
            out string output,
            timeoutMs: 10000);
        return exit == 0 && output.Contains("AUTO_START", StringComparison.OrdinalIgnoreCase);
    }

    internal static StartupMode DetectCurrentStartupMode(bool runningAsSystem)
    {
        if (IsServiceAutoStart())
        {
            return StartupMode.WindowsService;
        }

        if (IsScheduledTaskInstalled())
        {
            return StartupMode.ScheduledTask;
        }

        if (!runningAsSystem && IsRegistryRunEnabled(out _))
        {
            return StartupMode.RegistryRun;
        }

        return StartupMode.None;
    }

    internal static bool SetRegistryRunEntry(string executablePath, out string error)
    {
        error = string.Empty;
        string cmd = BuildRegistryCommand(executablePath);
        if (string.IsNullOrEmpty(cmd))
        {
            error = "Executable path is empty.";
            return false;
        }

        try
        {
            using RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RegistryRunSubKey, writable: true);
            runKey?.SetValue(RegistryValueName, cmd, RegistryValueKind.String);
            runKey?.DeleteValue(LegacyRegistryValueName, throwOnMissingValue: false);

            // Clear any Task Manager disabled override so the entry actually runs at logon.
            using RegistryKey approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunSubKey, writable: true);
            approvedKey?.DeleteValue(RegistryValueName, throwOnMissingValue: false);
            approvedKey?.DeleteValue(LegacyRegistryValueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Logger.Log($"SetRegistryRunEntry failed: {ex.Message}");
            return false;
        }
    }

    internal static void RemoveRegistryRunEntry()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            using RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RegistryRunSubKey, writable: true);
            runKey?.DeleteValue(RegistryValueName, throwOnMissingValue: false);
            runKey?.DeleteValue(LegacyRegistryValueName, throwOnMissingValue: false);
        }
        catch (Exception ex)
        {
            Logger.Log($"RemoveRegistryRunEntry failed: {ex.Message}");
        }
    }

    internal static bool TryDeleteScheduledTask(out string error)
    {
        error = string.Empty;
        bool ok = true;
        foreach (string taskName in new[] { ScheduledTaskName, LegacyScheduledTaskName })
        {
            if (!IsNamedScheduledTaskInstalled(taskName))
            {
                continue;
            }

            int exit = RunProcess(
                Path.Combine(Environment.SystemDirectory, "schtasks.exe"),
                $"/Delete /TN \"{taskName}\" /F",
                out string output);
            if (exit != 0)
            {
                string err = $"schtasks delete {taskName} failed ({exit}): {output}";
                error = string.IsNullOrEmpty(error) ? err : $"{error}; {err}";
                Logger.Log(err);
                ok = false;
            }
        }

        return ok;
    }

    internal static bool ApplyElevatedStartupInProcess(StartupMode mode, string executablePath, string userSid, out string error)
    {
        error = string.Empty;
        string schtasksExe = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
        string scExe = Path.Combine(Environment.SystemDirectory, "sc.exe");

        switch (mode)
        {
            case StartupMode.ScheduledTask:
            {
                string exe = string.IsNullOrWhiteSpace(executablePath) ? Application.ExecutablePath : executablePath;
                if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
                {
                    error = $"Executable not found: {exe}";
                    return false;
                }

                string xml = BuildScheduledTaskXml(exe, userSid);
                string tempXml = Path.Combine(Path.GetTempPath(), $"DWB_AutoStart_{Guid.NewGuid():N}.xml");
                try
                {
                    File.WriteAllText(tempXml, xml, Encoding.Unicode);
                    int exit = RunProcess(schtasksExe, $"/Create /TN \"{ScheduledTaskName}\" /XML \"{tempXml}\" /F", out string output);
                    if (exit != 0)
                    {
                        error = $"schtasks create failed ({exit}): {output}";
                        Logger.Log(error);
                        return false;
                    }
                }
                finally
                {
                    try
                    {
                        if (File.Exists(tempXml))
                        {
                            File.Delete(tempXml);
                        }
                    }
                    catch
                    {
                        // Best-effort temp cleanup.
                    }
                }

                // Best-effort: remove legacy task name so we never keep duplicate logon tasks.
                if (IsNamedScheduledTaskInstalled(LegacyScheduledTaskName))
                {
                    _ = RunProcess(schtasksExe, $"/Delete /TN \"{LegacyScheduledTaskName}\" /F", out _);
                }

                // Best-effort: switch service back to demand so we don't launch twice.
                if (ServiceModeManager.IsServiceInstalled())
                {
                    _ = RunProcess(scExe, $"config {ServiceModeManager.ServiceName} start= demand", out _);
                }

                return true;
            }

            case StartupMode.WindowsService:
            {
                if (!ServiceModeManager.IsServiceInstalled())
                {
                    error = $"Service {ServiceModeManager.ServiceName} is not installed.";
                    return false;
                }

                int exit = RunProcess(scExe, $"config {ServiceModeManager.ServiceName} start= auto", out string output);
                if (exit != 0)
                {
                    error = $"sc config auto failed ({exit}): {output}";
                    Logger.Log(error);
                    return false;
                }

                // Best-effort: remove scheduled task so only the service starts at boot.
                _ = TryDeleteScheduledTask(out _);
                return true;
            }

            case StartupMode.None:
            {
                bool ok = true;
                if (IsScheduledTaskInstalled() && !TryDeleteScheduledTask(out string taskErr))
                {
                    error = taskErr;
                    ok = false;
                }

                if (IsServiceAutoStart())
                {
                    int exit = RunProcess(scExe, $"config {ServiceModeManager.ServiceName} start= demand", out string output);
                    if (exit != 0)
                    {
                        string scErr = $"sc config demand failed ({exit}): {output}";
                        error = string.IsNullOrEmpty(error) ? scErr : $"{error}; {scErr}";
                        Logger.Log(scErr);
                        ok = false;
                    }
                }

                return ok;
            }

            default:
                return true;
        }
    }

    internal static StartupOperationResult ApplyStartup(bool enabled, bool useService, bool runAsAdmin, string executablePath = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, "Startup registration is only supported on Windows.");
        }

        StartupMode target = ResolveDesiredMode(enabled, useService, runAsAdmin);
        string exe = string.IsNullOrWhiteSpace(executablePath) ? Application.ExecutablePath : executablePath;
        bool isAdminOrSystem = Program.IsRunningAsAdministrator() || Program.IsRunningAsSystem();
        bool isSystem = Program.IsRunningAsSystem();

        switch (target)
        {
            case StartupMode.RegistryRun:
            {
                if (IsScheduledTaskInstalled() || IsServiceAutoStart())
                {
                    StartupOperationResult clearRes = isAdminOrSystem
                        ? (ApplyElevatedStartupInProcess(StartupMode.None, exe, string.Empty, out string clearErr)
                            ? new StartupOperationResult(StartupApplyStatus.Succeeded, StartupMode.None, null)
                            : new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, clearErr))
                        : RunElevatedCliHelper(CliDisableArg, StartupMode.None);

                    if (clearRes.Status != StartupApplyStatus.Succeeded)
                    {
                        return clearRes;
                    }
                }

                if (!SetRegistryRunEntry(exe, out string regErr))
                {
                    return new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, regErr);
                }

                return new StartupOperationResult(StartupApplyStatus.Succeeded, StartupMode.RegistryRun, null);
            }

            case StartupMode.ScheduledTask:
            {
                string sid = string.Empty;
                try
                {
                    sid = WindowsIdentity.GetCurrent().User?.Value ?? string.Empty;
                }
                catch
                {
                    // Optional SID; task falls back to current token if empty.
                }

                StartupOperationResult taskRes;
                if (isAdminOrSystem)
                {
                    taskRes = ApplyElevatedStartupInProcess(StartupMode.ScheduledTask, exe, sid, out string taskErr)
                        ? new StartupOperationResult(StartupApplyStatus.Succeeded, StartupMode.ScheduledTask, null)
                        : new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, taskErr);
                }
                else
                {
                    string args = $"{CliTaskArg} \"{exe}\" \"{sid}\"";
                    taskRes = RunElevatedCliHelper(args, StartupMode.ScheduledTask);
                }

                if (taskRes.Status == StartupApplyStatus.Succeeded && !isSystem)
                {
                    RemoveRegistryRunEntry();
                }

                return taskRes;
            }

            case StartupMode.WindowsService:
            {
                StartupOperationResult svcRes = isAdminOrSystem
                    ? (ApplyElevatedStartupInProcess(StartupMode.WindowsService, exe, string.Empty, out string svcErr)
                        ? new StartupOperationResult(StartupApplyStatus.Succeeded, StartupMode.WindowsService, null)
                        : new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, svcErr))
                    : RunElevatedCliHelper(CliServiceArg, StartupMode.WindowsService);

                if (svcRes.Status == StartupApplyStatus.Succeeded && !isSystem)
                {
                    RemoveRegistryRunEntry();
                }

                return svcRes;
            }

            case StartupMode.None:
            default:
            {
                if (!isSystem)
                {
                    RemoveRegistryRunEntry();
                }

                if (IsScheduledTaskInstalled() || IsServiceAutoStart())
                {
                    return isAdminOrSystem
                        ? (ApplyElevatedStartupInProcess(StartupMode.None, exe, string.Empty, out string clearErr)
                            ? new StartupOperationResult(StartupApplyStatus.Succeeded, StartupMode.None, null)
                            : new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, clearErr))
                        : RunElevatedCliHelper(CliDisableArg, StartupMode.None);
                }

                return new StartupOperationResult(StartupApplyStatus.Succeeded, StartupMode.None, null);
            }
        }
    }

    internal static void RefreshPortableStartupPathIfNeeded()
    {
        if (!OperatingSystem.IsWindows() ||
            Common.RunOnLogonDesktop ||
            Common.RunOnScrSaverDesktop ||
            Program.IsRunningAsSystem() ||
            !Setting.Values.LaunchAtStartup ||
            Setting.Values.UseService)
        {
            return;
        }

        string currentExe = Application.ExecutablePath;
        if (string.IsNullOrWhiteSpace(currentExe))
        {
            return;
        }

        try
        {
            if (!Setting.Values.RunAsAdministrator)
            {
                if (IsRegistryRunEnabled(out string regPath))
                {
                    bool hasLegacy = false;
                    using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RegistryRunSubKey, writable: false))
                    {
                        hasLegacy = !string.IsNullOrWhiteSpace(runKey?.GetValue(LegacyRegistryValueName) as string);
                    }

                    if (hasLegacy || !string.Equals(regPath, currentExe, StringComparison.OrdinalIgnoreCase))
                    {
                        _ = SetRegistryRunEntry(currentExe, out _);
                    }
                }
            }
            else if (Program.IsRunningAsAdministrator() && IsScheduledTaskInstalled())
            {
                bool hasNewTask = IsNamedScheduledTaskInstalled(ScheduledTaskName);
                bool hasLegacyTask = IsNamedScheduledTaskInstalled(LegacyScheduledTaskName);
                bool needsRefresh = !hasNewTask || hasLegacyTask;
                if (!needsRefresh)
                {
                    int exit = RunProcess(
                        Path.Combine(Environment.SystemDirectory, "schtasks.exe"),
                        $"/Query /TN \"{ScheduledTaskName}\" /XML",
                        out string xml,
                        timeoutMs: 10000);
                    string escapedExe = SecurityElement.Escape(currentExe) ?? currentExe;
                    needsRefresh = exit == 0 && !xml.Contains(escapedExe, StringComparison.OrdinalIgnoreCase) && !xml.Contains(currentExe, StringComparison.OrdinalIgnoreCase);
                }

                if (needsRefresh)
                {
                    string sid = WindowsIdentity.GetCurrent().User?.Value ?? string.Empty;
                    _ = ApplyElevatedStartupInProcess(StartupMode.ScheduledTask, currentExe, sid, out _);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"RefreshPortableStartupPathIfNeeded warning: {ex.Message}");
        }
    }

    private static StartupOperationResult RunElevatedCliHelper(string arguments, StartupMode targetMode)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = Application.ExecutablePath,
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas",
            };

            using Process proc = Process.Start(psi);
            if (proc == null)
            {
                return new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, "Failed to launch elevated helper.");
            }

            if (!proc.WaitForExit(20000))
            {
                return new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, "Elevated startup helper timed out.");
            }

            return proc.ExitCode == 0
                ? new StartupOperationResult(StartupApplyStatus.Succeeded, targetMode, null)
                : new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, $"Helper exited with code {proc.ExitCode}.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Logger.Log("User canceled UAC prompt for startup configuration.");
            return new StartupOperationResult(StartupApplyStatus.Canceled, StartupMode.None, null);
        }
        catch (Exception ex)
        {
            Logger.Log($"RunElevatedCliHelper failed: {ex.Message}");
            return new StartupOperationResult(StartupApplyStatus.Failed, StartupMode.None, ex.Message);
        }
    }

    private static int RunProcess(string fileName, string arguments, out string output, int timeoutMs = 15000)
    {
        output = string.Empty;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using var proc = Process.Start(psi);
            if (proc == null)
            {
                output = $"Failed to start {Path.GetFileName(fileName)}.";
                return -1;
            }

            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            if (!proc.WaitForExit(timeoutMs))
            {
                try
                {
                    proc.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Best-effort cleanup.
                }

                output = $"{Path.GetFileName(fileName)} timed out.";
                return -1;
            }

            output = string.IsNullOrWhiteSpace(stderr) ? stdout.Trim() : $"{stdout.Trim()}\r\n{stderr.Trim()}".Trim();
            return proc.ExitCode;
        }
        catch (Exception ex)
        {
            output = ex.Message;
            return -1;
        }
    }
}
