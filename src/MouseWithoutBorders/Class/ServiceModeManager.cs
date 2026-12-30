// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Windows.Forms;

using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using SettingsHelper = Microsoft.PowerToys.Settings.UI.Library.Utilities.Helper;

namespace MouseWithoutBorders.Class
{
    internal static class ServiceModeManager
    {
        internal const string ServiceName = "DWB.Service";
        internal const string ServiceDisplayName = "桌无界 (Desk without Borders) Service";
        internal const string ServiceExecutableName = "DWBService.exe";

        private static Guid _folderIdLocalAppData = new Guid("F1B32785-6FBA-4FCF-9D55-7B8E7F157091");

        internal static string GetServiceExecutablePath()
        {
            string dir = Path.GetDirectoryName(Application.ExecutablePath) ?? AppContext.BaseDirectory;
            return Path.Combine(dir, ServiceExecutableName);
        }

        internal static bool IsServiceExecutableAvailable()
        {
            return File.Exists(GetServiceExecutablePath());
        }

        internal static bool IsServiceInstalled()
        {
            try
            {
                return ServiceController.GetServices().Any(sc =>
                {
                    using (sc)
                    {
                        return string.Equals(sc.ServiceName, ServiceName, StringComparison.OrdinalIgnoreCase);
                    }
                });
            }
            catch (Exception ex)
            {
                Logger.Log($"IsServiceInstalled check failed: {ex.Message}");
                return false;
            }
        }

        internal static bool TryResolveInteractiveUserLocalAppData(out string path)
        {
            path = null;
            IntPtr hUserToken = IntPtr.Zero;
            IntPtr pPath = IntPtr.Zero;
            try
            {
                uint sessionId = (uint)Process.GetCurrentProcess().SessionId;
                if (NativeMethods.WTSQueryUserToken(sessionId, ref hUserToken) == 0 || hUserToken == IntPtr.Zero)
                {
                    return false;
                }

                int hr = NativeMethods.SHGetKnownFolderPath(ref _folderIdLocalAppData, 0, hUserToken, out pPath);
                if (hr == 0 && pPath != IntPtr.Zero)
                {
                    string resolved = Marshal.PtrToStringUni(pPath);
                    if (!string.IsNullOrWhiteSpace(resolved))
                    {
                        path = resolved;
                        return true;
                    }
                }

                return false;
            }
            catch (Exception ex)
            {
                Logger.Log($"TryResolveInteractiveUserLocalAppData failed: {ex.Message}");
                return false;
            }
            finally
            {
                if (pPath != IntPtr.Zero)
                {
                    NativeMethods.CoTaskMemFree(pPath);
                }

                if (hUserToken != IntPtr.Zero)
                {
                    _ = NativeMethods.CloseHandle(hUserToken);
                }
            }
        }

        internal static int RunScCommand(string arguments, out string output, int timeoutMs = 15000)
        {
            output = string.Empty;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "sc.exe"),
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                {
                    output = "Failed to start sc.exe.";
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

                    output = "sc.exe timed out.";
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

        private static string NormalizePathArg(string path)
        {
            return (path ?? string.Empty).Trim().Trim('"').TrimEnd('\\');
        }

        private static void StopServiceIfRunning(int timeoutMs = 5000)
        {
            try
            {
                using var sc = new ServiceController(ServiceName);
                sc.Refresh();
                if (sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending)
                {
                    try
                    {
                        sc.Stop();
                    }
                    catch (InvalidOperationException)
                    {
                        // Service may already be stopping.
                    }

                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromMilliseconds(timeoutMs));
                }
                else if (sc.Status == ServiceControllerStatus.StopPending)
                {
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromMilliseconds(timeoutMs));
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"StopServiceIfRunning warning: {ex.Message}");
            }
        }

        internal static bool EnsureServiceInstalledAndConfigured(string serviceExePath, string userLocalAppDataPath, out string error)
        {
            error = string.Empty;
            string normalizedExe = NormalizePathArg(serviceExePath);
            string normalizedAppData = NormalizePathArg(userLocalAppDataPath);

            if (!File.Exists(normalizedExe))
            {
                error = Loc.F("未找到服务程序：{0}", "Service executable not found: {0}", normalizedExe);
                return false;
            }

            string binPathValue = string.IsNullOrWhiteSpace(normalizedAppData)
                ? $"\"\\\"{normalizedExe}\\\"\""
                : $"\"\\\"{normalizedExe}\\\" \\\"{normalizedAppData}\\\"\"";
            string startMode = Setting.Values.LaunchAtStartup ? "auto" : "demand";

            bool installed = IsServiceInstalled();
            if (installed)
            {
                StopServiceIfRunning(5000);
                string configArgs = $"config {ServiceName} binPath= {binPathValue} DisplayName= \"{ServiceDisplayName}\" start= {startMode}";
                int exitCode = RunScCommand(configArgs, out string output);
                if (exitCode != 0)
                {
                    error = $"sc config failed ({exitCode}): {output}";
                    Logger.Log(error);
                    return false;
                }

                Logger.Log($"Updated service {ServiceName} configuration (start={startMode}).");
                return true;
            }
            else
            {
                string createArgs = $"create {ServiceName} binPath= {binPathValue} DisplayName= \"{ServiceDisplayName}\" start= {startMode}";
                int exitCode = RunScCommand(createArgs, out string output);
                if (exitCode != 0)
                {
                    error = $"sc create failed ({exitCode}): {output}";
                    Logger.Log(error);
                    return false;
                }

                Logger.Log($"Created service {ServiceName} (start={startMode}).");
                return true;
            }
        }

        internal static bool StartInstalledService(out string error)
        {
            error = string.Empty;
            try
            {
                using var sc = new ServiceController(ServiceName);
                sc.Refresh();
                if (sc.Status == ServiceControllerStatus.StopPending)
                {
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(5));
                }

                if (sc.Status == ServiceControllerStatus.Stopped)
                {
                    sc.Start();
                }

                int myPid = Environment.ProcessId;
                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 6000)
                {
                    Process[] procs = Process.GetProcessesByName(Common.BinaryName ?? "DWB");
                    bool foundOther = false;
                    foreach (Process p in procs)
                    {
                        try
                        {
                            if (p.Id != myPid)
                            {
                                foundOther = true;
                            }
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }

                    if (foundOther)
                    {
                        return true;
                    }

                    System.Threading.Thread.Sleep(250);
                }

                // Service was triggered; even if startup took longer than 6s, treat start command as succeeded unless SCM threw.
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Logger.Log($"StartInstalledService failed: {ex}");
                return false;
            }
        }

        internal static bool UninstallService(out string error)
        {
            error = string.Empty;
            if (!IsServiceInstalled())
            {
                return true;
            }

            StopServiceIfRunning(5000);
            int exitCode = RunScCommand($"delete {ServiceName}", out string output);
            if (exitCode != 0)
            {
                error = $"sc delete failed ({exitCode}): {output}";
                Logger.Log(error);
                return false;
            }

            Logger.Log($"Uninstalled service {ServiceName}.");
            return true;
        }

        internal static bool SwitchToServiceMode(bool saveSetting = true, bool exitCurrentOnSuccess = true, bool promptOnError = true)
        {
            if (!IsServiceExecutableAvailable())
            {
                string msg = Loc.F(
                    "未在程序目录找到 {0}，无法启用服务模式。",
                    "{0} was not found in the application directory. Service mode cannot be enabled.",
                    ServiceExecutableName);
                Logger.Log(msg);
                if (promptOnError)
                {
                    _ = MessageBox.Show(msg, Loc.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }

                return false;
            }

            string userLocalAppData = NormalizePathArg(SettingsHelper.LocalApplicationDataFolder());
            bool prevUseService = Setting.Values.UseService;

            if (saveSetting)
            {
                Setting.Values.UseService = true;
                Setting.Values.SaveSettings(synchronous: true);
            }

            if (Setting.Values.LaunchAtStartup && !Program.IsRunningAsSystem())
            {
                StartupManager.RemoveRegistryRunEntry();
            }

            string arguments = exitCurrentOnSuccess
                ? $"ServiceStart \"{userLocalAppData}\" WaitPid:{Environment.ProcessId}"
                : $"ServiceStart \"{userLocalAppData}\"";

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    Arguments = arguments,
                };

                if (Program.IsRunningAsAdministrator())
                {
                    psi.UseShellExecute = false;
                }
                else
                {
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                }

                _ = Process.Start(psi);
                Logger.Log("Launched elevated ServiceStart helper.");

                if (exitCurrentOnSuccess)
                {
                    if (Common.MainForm != null)
                    {
                        Common.MainForm.Quit(true, false);
                    }
                    else
                    {
                        Environment.Exit(0);
                    }
                }

                return true;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                Logger.Log("User canceled UAC prompt for service mode.");
                if (saveSetting)
                {
                    Setting.Values.UseService = prevUseService;
                    Setting.Values.SaveSettings(synchronous: true);
                }

                return false;
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
                if (saveSetting)
                {
                    Setting.Values.UseService = prevUseService;
                    Setting.Values.SaveSettings(synchronous: true);
                }

                if (promptOnError)
                {
                    _ = MessageBox.Show(
                        Loc.F("无法切换到服务模式：{0}", "Unable to switch to service mode: {0}", ex.Message),
                        Loc.AppName,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }

                return false;
            }
        }

        internal static void ExecuteElevatedServiceStart(string userLocalAppDataPath, int waitPid)
        {
            if (waitPid > 0 && waitPid != Environment.ProcessId)
            {
                try
                {
                    using var prev = Process.GetProcessById(waitPid);
                    if (!prev.WaitForExit(6000))
                    {
                        Logger.Log($"Previous instance PID={waitPid} did not exit within 6s; terminating.");
                        prev.Kill(entireProcessTree: false);
                        _ = prev.WaitForExit(2000);
                    }
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
                {
                    // Process already exited.
                }
            }

            string appData = NormalizePathArg(userLocalAppDataPath);
            if (string.IsNullOrWhiteSpace(appData))
            {
                appData = NormalizePathArg(SettingsHelper.LocalApplicationDataFolder());
            }

            string serviceExe = GetServiceExecutablePath();
            bool ok = EnsureServiceInstalledAndConfigured(serviceExe, appData, out string error)
                && StartInstalledService(out error);

            if (ok && Setting.Values.LaunchAtStartup && StartupManager.IsScheduledTaskInstalled())
            {
                _ = StartupManager.TryDeleteScheduledTask(out _);
            }

            if (!ok)
            {
                Logger.Log($"ExecuteElevatedServiceStart failed: {error}");
                try
                {
                    Setting.Values.UseService = false;
                    Setting.Values.SaveSettings(synchronous: true);
                }
                catch (Exception ex)
                {
                    Logger.Log($"Failed to revert UseService setting: {ex.Message}");
                }

                _ = MessageBox.Show(
                    Loc.F(
                        "无法安装或启动系统服务 ({0})：\r\n{1}\r\n\r\n已自动回退为普通模式。",
                        "Unable to install or start system service ({0}):\r\n{1}\r\n\r\nFalling back to standard mode.",
                        ServiceName,
                        error),
                    Loc.AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);

                try
                {
                    _ = Process.Start(new ProcessStartInfo
                    {
                        FileName = Application.ExecutablePath,
                        Arguments = "NoService",
                        UseShellExecute = false,
                    });
                }
                catch (Exception ex)
                {
                    Logger.Log($"Failed to start fallback DWB instance: {ex.Message}");
                }
            }
        }

        internal static void SwitchToUserMode(bool uninstallService = true)
        {
            Setting.Values.PrepareExitServiceMode();

            if (uninstallService)
            {
                _ = UninstallService(out _);
            }

            string relaunchArgs = Setting.Values.LaunchAtStartup
                ? $"WaitPid:{Environment.ProcessId} {StartupManager.SyncStartupArg}"
                : $"WaitPid:{Environment.ProcessId}";
            int pid = Launch.CreateProcessInInputDesktopSession(
                $"\"{Application.ExecutablePath}\"",
                relaunchArgs,
                "default",
                1);

            Logger.Log($"Relaunched interactive user instance PID={pid} while exiting service mode.");

            if (Common.MainForm != null)
            {
                Common.MainForm.Quit(true, false);
            }
            else
            {
                Environment.Exit(0);
            }
        }
    }
}
