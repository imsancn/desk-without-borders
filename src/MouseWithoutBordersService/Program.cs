// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Threading.Tasks;

using ManagedCommon;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SettingsHelper = Microsoft.PowerToys.Settings.UI.Library.Utilities.Helper;

namespace MouseWithoutBordersService
{
    public delegate void StopService();

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1649 // File name should match first type name
    public static class CmdArgs
#pragma warning restore SA1649 // File name should match first type name
#pragma warning restore SA1402 // File may only contain a single type
    {
        public static string[] Value { get; set; }

        public static StopService StopServiceDelegate { get; set; }
    }

    internal sealed class Program
    {
        [STAThread]
        private static void Main()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]))
            {
                SettingsHelper.UserLocalAppDataPath = args[1].Trim().Trim('"');
            }

            ManagedCommon.Logger.InitializeLogger("\\DWB\\Logs");
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                {
                    ManagedCommon.Logger.LogError("[DWBService] Unhandled exception", ex);
                }
                else
                {
                    ManagedCommon.Logger.LogError($"[DWBService] Unhandled non-Exception object: {e.ExceptionObject}");
                }
            };
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                ManagedCommon.Logger.LogError("[DWBService] Unobserved task exception", e.Exception);
            };

            if (PowerToys.GPOWrapper.GPOWrapper.GetConfiguredMouseWithoutBordersEnabledValue() == PowerToys.GPOWrapper.GpoRuleConfigured.Disabled
                || PowerToys.GPOWrapper.GPOWrapper.GetConfiguredMwbAllowServiceModeValue() == PowerToys.GPOWrapper.GpoRuleConfigured.Disabled)
            {
                ManagedCommon.Logger.LogWarning("[DWBService] Blocked by GPO policy.");
                return;
            }

            CmdArgs.Value = args;
            ManagedCommon.Logger.LogInfo("[DWBService] Starting host.");
            try
            {
                var builder = Host.CreateDefaultBuilder(args);

                var host = builder
                .UseWindowsService(options =>
                {
                    options.ServiceName = "DWB.Service";
                })
                .ConfigureServices(services =>
                {
                    services.AddHostedService<Worker>();
                })
                .Build();

                CmdArgs.StopServiceDelegate = async () => { await host.StopAsync(); };
                host.Run();
                host.StopAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                ManagedCommon.Logger.LogError("[DWBService] Fatal error", ex);
                throw;
            }
        }
    }
}
