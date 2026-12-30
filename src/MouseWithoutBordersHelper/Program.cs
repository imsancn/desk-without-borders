// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

using ManagedCommon;
using Microsoft.PowerToys.Telemetry;

namespace MouseWithoutBorders
{
    internal static class Program
    {
        internal static FormHelper FormHelper;

        private static FormDot dotForm;

        internal static FormDot DotForm
        {
            get
            {
                return dotForm != null && !dotForm.IsDisposed ? dotForm : (dotForm = new FormDot());
            }
        }

        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        private static void Main()
        {
            ManagedCommon.Logger.InitializeLogger("\\DWB\\Logs");
            Application.ThreadException += (_, e) =>
            {
                ManagedCommon.Logger.LogError("[DWBHelper] UI thread exception", e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                {
                    ManagedCommon.Logger.LogError("[DWBHelper] Unhandled exception", ex);
                }
                else
                {
                    ManagedCommon.Logger.LogError($"[DWBHelper] Unhandled non-Exception object: {e.ExceptionObject}");
                }
            };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                ManagedCommon.Logger.LogError("[DWBHelper] Unobserved task exception", e.Exception);
            };

            if (PowerToys.GPOWrapper.GPOWrapper.GetConfiguredMouseWithoutBordersEnabledValue() == PowerToys.GPOWrapper.GpoRuleConfigured.Disabled)
            {
                ManagedCommon.Logger.LogWarning("[DWBHelper] Blocked by GPO policy.");
                return;
            }

            ETWTrace etwTrace = new ETWTrace();

            RunnerHelper.WaitForPowerToysRunnerExitFallback(() =>
            {
                etwTrace?.Dispose();
                Application.Exit();
            });

            string[] args = Environment.GetCommandLineArgs();

            if (args.Length > 1 && !string.IsNullOrEmpty(args[1]))
            {
                string command = args[1];
                string arg = args.Length > 2 && !string.IsNullOrEmpty(args[2]) ? args[2] : string.Empty;

                if (command.Equals("SvcExec", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(Path.GetDirectoryName(Application.ExecutablePath) + "\\DWB.exe", "\"" + arg + "\"");
                }
                else if (command.Equals("install", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(Path.GetDirectoryName(Application.ExecutablePath) + "\\DWB.exe");
                }
                else if (command.Equals("help-ex", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(@"https://github.com/imsancn/desk-without-borders");
                }
                else if (command.Equals("InternalError", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(arg, Application.ProductName);
                }

                return;
            }

            using var me = Process.GetCurrentProcess();
            bool alreadyRunning = Process.GetProcessesByName("DWBHelper")
                .Any(p => p.Id != me.Id && p.SessionId == me.SessionId);
            if (alreadyRunning)
            {
                return;
            }

            Application.EnableVisualStyles();
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.SetCompatibleTextRenderingDefault(false);

            dotForm = new FormDot();
            try
            {
                Application.Run(FormHelper = new FormHelper());
            }
            catch (Exception ex)
            {
                ManagedCommon.Logger.LogError("[DWBHelper] Fatal error", ex);
                throw;
            }
            finally
            {
                etwTrace?.Dispose();
            }
        }
    }
}
