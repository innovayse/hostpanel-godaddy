namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Configuration;

/// <summary>The keys and fixed values of the queries the plugin sends.</summary>
internal static class GoDaddyQueryKeys
{
    /// <summary>The domain an availability check is about.</summary>
    public const string Domain = "domain";

    /// <summary>How thoroughly an availability check looks.</summary>
    public const string CheckType = "checkType";

    /// <summary>The check type that asks the registry, so the answer is definitive.</summary>
    public const string FullCheck = "FULL";

    /// <summary>Whether an availability check is for a transfer, or an agreement list is for one.</summary>
    public const string ForTransfer = "forTransfer";

    /// <summary>The top level domains an agreement list is about.</summary>
    public const string Tlds = "tlds";

    /// <summary>Whether an agreement list includes the WHOIS privacy agreement.</summary>
    public const string Privacy = "privacy";

    /// <summary>How many domains a list returns.</summary>
    public const string Limit = "limit";

    /// <summary>The number of domains asked for when the list only proves the key pair works.</summary>
    public const string LimitOne = "1";
}
