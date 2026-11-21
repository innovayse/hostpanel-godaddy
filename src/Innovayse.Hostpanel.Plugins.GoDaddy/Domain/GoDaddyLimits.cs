namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>The limits the plugin applies itself, so a bad input is refused before anything is sent.</summary>
internal static class GoDaddyLimits
{
    /// <summary>The shortest name, label, credential, error code or field path the plugin accepts.</summary>
    public const int MinLength = 1;

    /// <summary>The fewest years a registration, a transfer or a renewal may cover.</summary>
    public const int MinYears = 1;

    /// <summary>The most years a registration, a transfer or a renewal may cover; GoDaddy takes ten at most.</summary>
    public const int MaxYears = 10;

    /// <summary>The domains one page of the list of the account holds; GoDaddy allows 1000 at most.</summary>
    public const int DomainPageSize = 100;

    /// <summary>The domains the connection test asks for, which is enough to prove the key pair works.</summary>
    public const int ConnectionProbeSize = 1;

    /// <summary>The most nameservers a domain may have.</summary>
    public const int MaxNameservers = 13;

    /// <summary>The longest domain name, in characters, without a trailing dot.</summary>
    public const int MaxNameLength = 253;

    /// <summary>The longest label of a domain name, in characters.</summary>
    public const int MaxLabelLength = 63;

    /// <summary>The longest key or secret the plugin sends in the authorization header, in characters.</summary>
    public const int MaxCredentialLength = 128;

    /// <summary>The most bytes of one answer the plugin reads; a longer answer is not GoDaddy's.</summary>
    public const int MaxResponseBytes = 4 * 1024 * 1024;

    /// <summary>The longest a whole call may take, from the request to the last byte of the answer.</summary>
    public static readonly TimeSpan ResponseDeadline = TimeSpan.FromSeconds(30);
}
