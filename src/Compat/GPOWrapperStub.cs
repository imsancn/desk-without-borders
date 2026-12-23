// Standalone stub replacing the C++/WinRT PowerToys.GPOWrapper component.
namespace PowerToys.GPOWrapper
{
    public enum GpoRuleConfigured
    {
        WrongValue = -3,
        Unavailable = -2,
        NotConfigured = -1,
        Disabled = 0,
        Enabled = 1,
    }

    public static class GPOWrapper
    {
        public static GpoRuleConfigured GetConfiguredMouseWithoutBordersEnabledValue() => GpoRuleConfigured.NotConfigured;

        public static GpoRuleConfigured GetConfiguredMwbAllowServiceModeValue() => GpoRuleConfigured.NotConfigured;

        public static GpoRuleConfigured GetConfiguredMwbClipboardSharingEnabledValue() => GpoRuleConfigured.NotConfigured;

        public static GpoRuleConfigured GetConfiguredMwbFileTransferEnabledValue() => GpoRuleConfigured.NotConfigured;

        public static GpoRuleConfigured GetConfiguredMwbDisallowBlockingScreensaverValue() => GpoRuleConfigured.NotConfigured;

        public static GpoRuleConfigured GetConfiguredMwbValidateRemoteIpValue() => GpoRuleConfigured.NotConfigured;

        public static GpoRuleConfigured GetConfiguredMwbSameSubnetOnlyValue() => GpoRuleConfigured.NotConfigured;

        public static GpoRuleConfigured GetConfiguredMwbDisableUserDefinedIpMappingRulesValue() => GpoRuleConfigured.NotConfigured;

        public static GpoRuleConfigured GetConfiguredMwbUseOriginalUserInterfaceValue() => GpoRuleConfigured.NotConfigured;

        public static string GetConfiguredMwbPolicyDefinedIpMappingRules() => string.Empty;
    }
}
