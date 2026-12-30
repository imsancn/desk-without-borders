// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MouseWithoutBordersService
{
    internal sealed class Worker : IHostedService
    {
        private readonly ILogger<Worker> _logger;
        private readonly Action<ILogger, string, Exception> _infoLogger;
        private readonly string processName = "DWB";
        private readonly IHostApplicationLifetime _lifetime;

        private string[] _cmdArgs;
        private int appSessionId = -1;
        private string myBinary = Assembly.GetExecutingAssembly().Location;

        public Worker(ILogger<Worker> logger, IHostEnvironment environment, IHostApplicationLifetime lifeTime)
        {
            _cmdArgs = CmdArgs.Value;
            _lifetime = lifeTime;
            _logger = logger;
            _infoLogger = LoggerMessage.Define<string>(
                LogLevel.Information,
                new EventId(0, "Info"),
                "{Message}");
        }

        private void Log(string message)
        {
            _infoLogger(_logger, message, null);
            ManagedCommon.Logger.LogInfo($"[DWBService] {message}");
        }

        private void LogDebug(string message)
        {
#if DEBUG
            Log(message);
#endif
        }

        private string ResolveDwbExecutablePath()
        {
            string basePath = Path.Combine(AppContext.BaseDirectory, processName + ".exe");
            if (File.Exists(basePath))
            {
                return basePath;
            }

            string dir = Path.GetDirectoryName(myBinary) ?? string.Empty;
            return Path.Combine(dir, processName + ".exe");
        }

        private void TerminateExistingDwbInSession(int sessionId)
        {
            if (sessionId < 0)
            {
                return;
            }

            try
            {
                Process[] existing = Process.GetProcessesByName(processName);
                foreach (Process p in existing)
                {
                    try
                    {
                        if (p.SessionId == sessionId)
                        {
                            Log($"Terminating existing {processName} PID={p.Id} in session {sessionId}.");
                            p.Kill(entireProcessTree: false);
                            _ = p.WaitForExit(3000);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log($"Failed terminating existing {processName}: {ex.Message}");
                    }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"Error enumerating existing {processName}: {ex.Message}");
            }
        }

        private int RunMeUnderSystemAccount(int noOfTry, string activeDesktop, string userLocalAppDataPath)
        {
            int rv = 0;

            try
            {
                string dwbExe = ResolveDwbExecutablePath();
                string me = $"\"{dwbExe}\"";
                string appDataArg = string.IsNullOrWhiteSpace(userLocalAppDataPath) ? string.Empty : $" \"{userLocalAppDataPath}\"";
                int waitCount = 20;

                uint activeSession = NativeMethods.WTSGetActiveConsoleSessionId();
                while (activeSession == 0xFFFFFFFF && waitCount > 0)
                {
                    waitCount--;
                    LogDebug("The session is detached/attached.");
                    Thread.Sleep(500);
                    activeSession = NativeMethods.WTSGetActiveConsoleSessionId();
                }

                int targetSessionId = activeSession == 0xFFFFFFFF ? -1 : (int)activeSession;
                TerminateExistingDwbInSession(targetSessionId);

                LogDebug("====================");
                if (activeDesktop != null)
                {
                    LogDebug($"Executing {me} on [{activeDesktop}], {activeSession}");
                    rv += NativeMethods.CreateProcessAsSystemAccountOnSpecificDesktop($"{me} \"{activeDesktop}\"{appDataArg}", activeDesktop, noOfTry) ? 1 : 0;
                }
                else
                {
                    // Launch default desktop FIRST so it initializes settings and migrates plaintext SecurityKey -> DPAPI before winlogon reads it.
                    LogDebug($"Executing {me} default, {activeSession}");
                    rv += NativeMethods.CreateProcessAsSystemAccountOnSpecificDesktop($"{me} \"default\"{appDataArg}", "default", noOfTry) ? 1 : 0;

                    Thread.Sleep(600);

                    LogDebug($"Executing {me} winlogon, {activeSession}");
                    rv += NativeMethods.CreateProcessAsSystemAccountOnSpecificDesktop($"{me} \"winlogon\"{appDataArg}", "winlogon", noOfTry) ? 1 : 0;
                    LogDebug("====================");

                    if (appSessionId >= 0 && appSessionId != targetSessionId)
                    {
                        Thread.Sleep(600);
                        LogDebug($"Executing {me} default on session {appSessionId}");
                        rv += NativeMethods.CreateProcessAsSystemAccountOnSpecificDesktop($"{me} \"default\"{appDataArg}", "default", noOfTry, appSessionId) ? 1 : 0;

                        Thread.Sleep(600);
                        LogDebug($"Executing {me} winlogon on session {appSessionId}");
                        rv += NativeMethods.CreateProcessAsSystemAccountOnSpecificDesktop($"{me} \"winlogon\"{appDataArg}", "winlogon", noOfTry, appSessionId) ? 1 : 0;
                        LogDebug("====================");
                    }
                }

                LogDebug("====================");
            }
            catch (Exception e)
            {
                Log($"Exception: {e.Message}");
            }

            return rv;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            var args = _cmdArgs;
            string userLocalAppDataPath = null;
            if (args != null && args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]))
            {
                string candidate = args[1].Trim().Trim('"');
                if (Path.IsPathRooted(candidate))
                {
                    userLocalAppDataPath = candidate;
                }
            }

            if (string.IsNullOrWhiteSpace(userLocalAppDataPath) &&
                NativeMethods.TryGetActiveConsoleUserLocalAppData(out string resolvedAppData))
            {
                userLocalAppDataPath = resolvedAppData;
            }

            int noOfTry = 30;
            bool isLoggingOff = false;
            bool isByWindows = false;
            string activeDesktop = null;

            try
            {
                int successRunCount = RunMeUnderSystemAccount(noOfTry, activeDesktop, userLocalAppDataPath);

                Process[] p = Process.GetProcessesByName(processName);
                int processCount = p != null ? p.Length : 0;
                const int expectedRunCount = 2;
                Log($"Service launched {successRunCount} instance(s), running {processName} count = {processCount}.");

                if (isLoggingOff || isByWindows)
                {
                    int c = 0;
                    while ((successRunCount < expectedRunCount || processCount < expectedRunCount) && c++ < 30)
                    {
                        Thread.Sleep(5000);
                        successRunCount = RunMeUnderSystemAccount(noOfTry, activeDesktop, userLocalAppDataPath);
                        Thread.Sleep(5000);
                        p = Process.GetProcessesByName(processName);
                        processCount = p != null ? p.Length : 0;
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"Exception: {ex.Message}");
            }

            _ = Task.Run(async () =>
            {
                await Task.Delay(500);
                _lifetime.StopApplication();
            });
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
