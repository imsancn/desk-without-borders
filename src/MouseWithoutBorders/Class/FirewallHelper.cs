// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders.Class;

internal enum FirewallApplyStatus
{
    Succeeded,
    Canceled,
    Failed,
}

internal readonly record struct FirewallOperationResult(FirewallApplyStatus Status, string ErrorMessage);

internal static class FirewallHelper
{
    internal const string CliEnableArg = "SetIcmpFirewall:1";
    internal const string CliDisableArg = "SetIcmpFirewall:0";
    internal const string CliEnableTcpArg = "SetTcpFirewall:1";
    internal const string CliDisableTcpArg = "SetTcpFirewall:0";
    internal const string FallbackRuleName = "Desk without Borders (ICMPv4-In)";
    internal const string FallbackRuleNameV6 = "Desk without Borders (ICMPv6-In)";
    internal const string TcpRuleName = "Desk without Borders (TCP-In)";

    private const int NetFwIpProtocolTcp = 6;
    private const int NetFwIpProtocolIcmpV4 = 1;
    private const int NetFwIpProtocolIcmpV6 = 58;
    private const int NetFwRuleDirIn = 1;
    private const int NetFwActionAllow = 1;
    private const int NetFwProfileAll = int.MaxValue;

    internal static bool TryParseCliCommand(string arg, out bool enable)
    {
        if (string.Equals(arg, CliEnableArg, StringComparison.OrdinalIgnoreCase))
        {
            enable = true;
            return true;
        }

        if (string.Equals(arg, CliDisableArg, StringComparison.OrdinalIgnoreCase))
        {
            enable = false;
            return true;
        }

        enable = false;
        return false;
    }

    internal static bool TryParseTcpCliCommand(string arg, out bool enable)
    {
        if (string.Equals(arg, CliEnableTcpArg, StringComparison.OrdinalIgnoreCase))
        {
            enable = true;
            return true;
        }

        if (string.Equals(arg, CliDisableTcpArg, StringComparison.OrdinalIgnoreCase))
        {
            enable = false;
            return true;
        }

        enable = false;
        return false;
    }

    internal static string BuildTcpPortsSpec(int basePort)
    {
        int p = (basePort <= 0 || basePort >= 65535) ? 15100 : basePort;
        return $"{p},{p + 1}";
    }

    internal static bool PortSpecCoversPort(string localPorts, int port)
    {
        if (string.IsNullOrWhiteSpace(localPorts) || port <= 0 || port > 65535)
        {
            return false;
        }

        string trimmed = localPorts.Trim();
        if (string.Equals(trimmed, "*", StringComparison.Ordinal))
        {
            return true;
        }

        string[] parts = trimmed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string part in parts)
        {
            int dash = part.IndexOf('-');
            if (dash > 0)
            {
                if (int.TryParse(part.AsSpan(0, dash).Trim(), out int start) &&
                    int.TryParse(part.AsSpan(dash + 1).Trim(), out int end) &&
                    port >= start && port <= end)
                {
                    return true;
                }
            }
            else if (int.TryParse(part, out int single) && single == port)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsTargetDwbTcpInRule(
        string name,
        string applicationName,
        int protocol,
        int direction,
        int action,
        string localPorts,
        int basePort)
    {
        if (protocol != NetFwIpProtocolTcp ||
            direction != NetFwRuleDirIn ||
            action != NetFwActionAllow)
        {
            return false;
        }

        int p1 = (basePort <= 0 || basePort >= 65535) ? 15100 : basePort;
        int p2 = p1 + 1;

        if (string.Equals(name, TcpRuleName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        bool coversBoth = PortSpecCoversPort(localPorts, p1) && PortSpecCoversPort(localPorts, p2);
        if (!coversBoth)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(applicationName) &&
            applicationName.EndsWith("DWB.exe", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(name) &&
               (name.Contains("Desk without Borders", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("DWB", StringComparison.OrdinalIgnoreCase));
    }

    internal static bool IsTargetIcmpEchoInRule(
        string name,
        string grouping,
        int protocol,
        int direction,
        int action,
        string icmpTypesAndCodes)
    {
        if (protocol != NetFwIpProtocolIcmpV4 ||
            direction != NetFwRuleDirIn ||
            action != NetFwActionAllow)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(icmpTypesAndCodes))
        {
            return false;
        }

        string trimmedIcmp = icmpTypesAndCodes.Trim();
        if (!string.Equals(trimmedIcmp, "8", StringComparison.Ordinal) &&
            !trimmedIcmp.StartsWith("8:", StringComparison.Ordinal))
        {
            return false;
        }

        if (string.Equals(name, FallbackRuleName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "文件和打印机共享(回显请求 - ICMPv4-In)", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "File and Printer Sharing (Echo Request - ICMPv4-In)", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(name) &&
               name.Contains("ICMPv4-In", StringComparison.OrdinalIgnoreCase) &&
               !string.IsNullOrWhiteSpace(grouping) &&
               (grouping.Contains("-28502", StringComparison.OrdinalIgnoreCase) ||
                grouping.Contains("文件和打印机共享", StringComparison.OrdinalIgnoreCase) ||
                grouping.Contains("File and Printer Sharing", StringComparison.OrdinalIgnoreCase) ||
                grouping.Contains("檔案及印表機共用", StringComparison.OrdinalIgnoreCase));
    }

    internal static bool IsTargetIcmpV6EchoInRule(
        string name,
        string grouping,
        int protocol,
        int direction,
        int action,
        string icmpTypesAndCodes)
    {
        if (protocol != NetFwIpProtocolIcmpV6 ||
            direction != NetFwRuleDirIn ||
            action != NetFwActionAllow)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(icmpTypesAndCodes))
        {
            return false;
        }

        string trimmedIcmp = icmpTypesAndCodes.Trim();
        if (!string.Equals(trimmedIcmp, "128", StringComparison.Ordinal) &&
            !trimmedIcmp.StartsWith("128:", StringComparison.Ordinal))
        {
            return false;
        }

        if (string.Equals(name, FallbackRuleNameV6, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "文件和打印机共享(回显请求 - ICMPv6-In)", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "File and Printer Sharing (Echo Request - ICMPv6-In)", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(name) &&
               name.Contains("ICMPv6-In", StringComparison.OrdinalIgnoreCase) &&
               !string.IsNullOrWhiteSpace(grouping) &&
               (grouping.Contains("-28502", StringComparison.OrdinalIgnoreCase) ||
                grouping.Contains("文件和打印机共享", StringComparison.OrdinalIgnoreCase) ||
                grouping.Contains("File and Printer Sharing", StringComparison.OrdinalIgnoreCase) ||
                grouping.Contains("檔案及印表機共用", StringComparison.OrdinalIgnoreCase));
    }

    internal static bool IsAnyTargetIcmpEchoInRule(
        string name,
        string grouping,
        int protocol,
        int direction,
        int action,
        string icmpTypesAndCodes)
    {
        return IsTargetIcmpEchoInRule(name, grouping, protocol, direction, action, icmpTypesAndCodes) ||
               IsTargetIcmpV6EchoInRule(name, grouping, protocol, direction, action, icmpTypesAndCodes);
    }

    internal static bool IsRuleActiveForProfiles(bool enabled, int ruleProfiles, int activeProfiles)
    {
        return enabled && (activeProfiles == 0 || ruleProfiles == NetFwProfileAll || (ruleProfiles & activeProfiles) != 0);
    }

    internal static bool TryGetIcmpEchoInboundEnabled(out bool enabled, out string error)
    {
        enabled = false;
        error = null;

        if (!OperatingSystem.IsWindows())
        {
            error = "Windows Firewall is only available on Windows.";
            return false;
        }

        object policyObj = null;
        object rulesObj = null;
        try
        {
            Type policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType == null)
            {
                error = "HNetCfg.FwPolicy2 COM class not available.";
                return false;
            }

            policyObj = Activator.CreateInstance(policyType);
            dynamic policy = policyObj;
            int activeProfiles = (int)policy.CurrentProfileTypes;
            rulesObj = policy.Rules;
            dynamic rules = rulesObj;

            bool v4Active = false;
            bool v6Found = false;
            bool v6Active = false;

            foreach (dynamic rule in rules)
            {
                try
                {
                    string name = (string)rule.Name;
                    string grouping = (string)rule.Grouping;
                    int protocol = (int)rule.Protocol;
                    int direction = (int)rule.Direction;
                    int action = (int)rule.Action;
                    string icmp = (string)rule.IcmpTypesAndCodes;

                    if (IsTargetIcmpEchoInRule(name, grouping, protocol, direction, action, icmp))
                    {
                        if (IsRuleActiveForProfiles((bool)rule.Enabled, (int)rule.Profiles, activeProfiles))
                        {
                            v4Active = true;
                        }
                    }
                    else if (IsTargetIcmpV6EchoInRule(name, grouping, protocol, direction, action, icmp))
                    {
                        v6Found = true;
                        if (IsRuleActiveForProfiles((bool)rule.Enabled, (int)rule.Profiles, activeProfiles))
                        {
                            v6Active = true;
                        }
                    }
                }
                finally
                {
                    ReleaseComObject(rule);
                }
            }

            enabled = v4Active && (!v6Found || v6Active);
            return true;
        }
        catch (Exception ex)
        {
            Logger.LogDebug($"TryGetIcmpEchoInboundEnabled failed: {ex.Message}");
            enabled = false;
            error = ex.Message;
            return false;
        }
        finally
        {
            ReleaseComObject(rulesObj);
            ReleaseComObject(policyObj);
        }
    }

    internal static bool SetIcmpEchoInboundEnabledInProcess(bool enable, out string error)
    {
        error = null;

        if (!OperatingSystem.IsWindows())
        {
            error = "Windows Firewall is only available on Windows.";
            return false;
        }

        object policyObj = null;
        object rulesObj = null;
        object newRuleObj = null;
        object newRuleV6Obj = null;
        try
        {
            Type policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType == null)
            {
                error = "HNetCfg.FwPolicy2 COM class not available.";
                return false;
            }

            policyObj = Activator.CreateInstance(policyType);
            dynamic policy = policyObj;
            rulesObj = policy.Rules;
            dynamic rules = rulesObj;

            int matchedV4 = 0;
            int matchedV6 = 0;
            foreach (dynamic rule in rules)
            {
                try
                {
                    string name = (string)rule.Name;
                    string grouping = (string)rule.Grouping;
                    int protocol = (int)rule.Protocol;
                    int direction = (int)rule.Direction;
                    int action = (int)rule.Action;
                    string icmp = (string)rule.IcmpTypesAndCodes;

                    if (IsTargetIcmpEchoInRule(name, grouping, protocol, direction, action, icmp))
                    {
                        rule.Enabled = enable;
                        matchedV4++;
                    }
                    else if (IsTargetIcmpV6EchoInRule(name, grouping, protocol, direction, action, icmp))
                    {
                        rule.Enabled = enable;
                        matchedV6++;
                    }
                }
                finally
                {
                    ReleaseComObject(rule);
                }
            }

            if (enable && (matchedV4 == 0 || matchedV6 == 0))
            {
                Type ruleType = Type.GetTypeFromProgID("HNetCfg.FWRule");
                if (ruleType == null)
                {
                    error = "HNetCfg.FWRule COM class not available.";
                    return false;
                }

                if (matchedV4 == 0)
                {
                    newRuleObj = Activator.CreateInstance(ruleType);
                    dynamic newRule = newRuleObj;
                    newRule.Name = FallbackRuleName;
                    newRule.Description = "Allow inbound ICMPv4 ping for Desk without Borders latency monitoring.";
                    newRule.Protocol = NetFwIpProtocolIcmpV4;
                    newRule.IcmpTypesAndCodes = "8:*";
                    newRule.Direction = NetFwRuleDirIn;
                    newRule.Action = NetFwActionAllow;
                    newRule.Profiles = NetFwProfileAll;
                    newRule.Enabled = true;
                    rules.Add(newRule);
                    matchedV4 = 1;
                }

                if (matchedV6 == 0)
                {
                    newRuleV6Obj = Activator.CreateInstance(ruleType);
                    dynamic newRuleV6 = newRuleV6Obj;
                    newRuleV6.Name = FallbackRuleNameV6;
                    newRuleV6.Description = "Allow inbound ICMPv6 ping for Desk without Borders latency monitoring.";
                    newRuleV6.Protocol = NetFwIpProtocolIcmpV6;
                    newRuleV6.IcmpTypesAndCodes = "128:*";
                    newRuleV6.Direction = NetFwRuleDirIn;
                    newRuleV6.Action = NetFwActionAllow;
                    newRuleV6.Profiles = NetFwProfileAll;
                    newRuleV6.Enabled = true;
                    rules.Add(newRuleV6);
                    matchedV6 = 1;
                }
            }

            Logger.Log($"SetIcmpEchoInboundEnabledInProcess({enable}) updated {matchedV4} ICMPv4 and {matchedV6} ICMPv6 rule(s).");
            return true;
        }
        catch (Exception ex)
        {
            Logger.Log($"SetIcmpEchoInboundEnabledInProcess({enable}) failed: {ex.Message}");
            error = ex.Message;
            return false;
        }
        finally
        {
            ReleaseComObject(newRuleV6Obj);
            ReleaseComObject(newRuleObj);
            ReleaseComObject(rulesObj);
            ReleaseComObject(policyObj);
        }
    }

    internal static bool TryGetDwbTcpInboundEnabled(int basePort, out bool enabled, out string error)
    {
        enabled = false;
        error = null;

        if (!OperatingSystem.IsWindows())
        {
            error = "Windows Firewall is only available on Windows.";
            return false;
        }

        object policyObj = null;
        object rulesObj = null;
        try
        {
            Type policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType == null)
            {
                error = "HNetCfg.FwPolicy2 COM class not available.";
                return false;
            }

            policyObj = Activator.CreateInstance(policyType);
            dynamic policy = policyObj;
            int activeProfiles = (int)policy.CurrentProfileTypes;
            rulesObj = policy.Rules;
            dynamic rules = rulesObj;

            foreach (dynamic rule in rules)
            {
                try
                {
                    string name = (string)rule.Name;
                    string appName = (string)rule.ApplicationName;
                    int protocol = (int)rule.Protocol;
                    int direction = (int)rule.Direction;
                    int action = (int)rule.Action;
                    string localPorts = (string)rule.LocalPorts;

                    if (IsTargetDwbTcpInRule(name, appName, protocol, direction, action, localPorts, basePort) &&
                        IsRuleActiveForProfiles((bool)rule.Enabled, (int)rule.Profiles, activeProfiles))
                    {
                        enabled = true;
                        return true;
                    }
                }
                finally
                {
                    ReleaseComObject(rule);
                }
            }

            enabled = false;
            return true;
        }
        catch (Exception ex)
        {
            Logger.LogDebug($"TryGetDwbTcpInboundEnabled failed: {ex.Message}");
            enabled = false;
            error = ex.Message;
            return false;
        }
        finally
        {
            ReleaseComObject(rulesObj);
            ReleaseComObject(policyObj);
        }
    }

    internal static bool SetDwbTcpInboundEnabledInProcess(bool enable, int basePort, out string error)
    {
        error = null;

        if (!OperatingSystem.IsWindows())
        {
            error = "Windows Firewall is only available on Windows.";
            return false;
        }

        object policyObj = null;
        object rulesObj = null;
        object newRuleObj = null;
        try
        {
            Type policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType == null)
            {
                error = "HNetCfg.FwPolicy2 COM class not available.";
                return false;
            }

            policyObj = Activator.CreateInstance(policyType);
            dynamic policy = policyObj;
            rulesObj = policy.Rules;
            dynamic rules = rulesObj;

            int matched = 0;
            foreach (dynamic rule in rules)
            {
                try
                {
                    string name = (string)rule.Name;
                    string appName = (string)rule.ApplicationName;
                    int protocol = (int)rule.Protocol;
                    int direction = (int)rule.Direction;
                    int action = (int)rule.Action;
                    string localPorts = (string)rule.LocalPorts;

                    if (IsTargetDwbTcpInRule(name, appName, protocol, direction, action, localPorts, basePort))
                    {
                        rule.Enabled = enable;
                        matched++;
                    }
                }
                finally
                {
                    ReleaseComObject(rule);
                }
            }

            if (enable && matched == 0)
            {
                Type ruleType = Type.GetTypeFromProgID("HNetCfg.FWRule");
                if (ruleType == null)
                {
                    error = "HNetCfg.FWRule COM class not available.";
                    return false;
                }

                newRuleObj = Activator.CreateInstance(ruleType);
                dynamic newRule = newRuleObj;
                newRule.Name = TcpRuleName;
                newRule.Description = "Allow inbound TCP ports for Desk without Borders communication.";
                newRule.Protocol = NetFwIpProtocolTcp;
                newRule.LocalPorts = BuildTcpPortsSpec(basePort);
                newRule.Direction = NetFwRuleDirIn;
                newRule.Action = NetFwActionAllow;
                newRule.Profiles = NetFwProfileAll;
                newRule.Enabled = true;
                rules.Add(newRule);
                matched = 1;
            }

            Logger.Log($"SetDwbTcpInboundEnabledInProcess({enable}, {basePort}) updated {matched} TCP rule(s).");
            return true;
        }
        catch (Exception ex)
        {
            Logger.Log($"SetDwbTcpInboundEnabledInProcess({enable}, {basePort}) failed: {ex.Message}");
            error = ex.Message;
            return false;
        }
        finally
        {
            ReleaseComObject(newRuleObj);
            ReleaseComObject(rulesObj);
            ReleaseComObject(policyObj);
        }
    }

    internal static FirewallOperationResult SetDwbTcpInboundEnabled(bool enable, int basePort)
    {
        if (Program.HasElevatedInputPrivilege())
        {
            return SetDwbTcpInboundEnabledInProcess(enable, basePort, out string err)
                ? new FirewallOperationResult(FirewallApplyStatus.Succeeded, null)
                : new FirewallOperationResult(FirewallApplyStatus.Failed, err);
        }

        return RunElevatedFirewallCli(
            enable ? CliEnableTcpArg : CliDisableTcpArg,
            "TCP firewall rule");
    }

    internal static FirewallOperationResult SetIcmpEchoInboundEnabled(bool enable)
    {
        if (Program.HasElevatedInputPrivilege())
        {
            return SetIcmpEchoInboundEnabledInProcess(enable, out string err)
                ? new FirewallOperationResult(FirewallApplyStatus.Succeeded, null)
                : new FirewallOperationResult(FirewallApplyStatus.Failed, err);
        }

        return RunElevatedFirewallCli(
            enable ? CliEnableArg : CliDisableArg,
            "ICMPv4 firewall rule");
    }

    private static FirewallOperationResult RunElevatedFirewallCli(string arguments, string description)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = Application.ExecutablePath,
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };

            using Process proc = Process.Start(psi);
            if (proc == null)
            {
                return new FirewallOperationResult(
                    FirewallApplyStatus.Failed,
                    Loc.T("无法启动提权进程。", "Unable to start elevated helper process."));
            }

            if (!proc.WaitForExit(30000))
            {
                return new FirewallOperationResult(
                    FirewallApplyStatus.Failed,
                    Loc.T("等待防火墙规则更新超时。", "Timed out waiting for firewall rule update."));
            }

            return proc.ExitCode == 0
                ? new FirewallOperationResult(FirewallApplyStatus.Succeeded, null)
                : new FirewallOperationResult(
                    FirewallApplyStatus.Failed,
                    Loc.F("防火墙规则更新失败（退出代码 {0}）。", "Failed to update firewall rule (exit code {0}).", proc.ExitCode));
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Logger.Log($"User canceled UAC prompt for {description}.");
            return new FirewallOperationResult(FirewallApplyStatus.Canceled, null);
        }
        catch (Exception ex)
        {
            Logger.Log($"RunElevatedFirewallCli({arguments}) failed: {ex.Message}");
            return new FirewallOperationResult(FirewallApplyStatus.Failed, ex.Message);
        }
    }

    private static void ReleaseComObject(object obj)
    {
        if (obj != null && Marshal.IsComObject(obj))
        {
            try
            {
                _ = Marshal.FinalReleaseComObject(obj);
            }
            catch
            {
                // Ignored during COM cleanup.
            }
        }
    }
}
