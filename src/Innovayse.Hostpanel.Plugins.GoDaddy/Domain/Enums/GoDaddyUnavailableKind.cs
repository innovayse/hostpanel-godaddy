namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

/// <summary>Why GoDaddy gave no answer the plugin can act on.</summary>
internal enum GoDaddyUnavailableKind
{
    /// <summary>GoDaddy limited the rate of the calls (429).</summary>
    RateLimited = 1,

    /// <summary>GoDaddy failed to serve the call (5xx).</summary>
    ServerError = 2,

    /// <summary>The answer did not finish before the deadline.</summary>
    Timeout = 3,

    /// <summary>The transport could not reach GoDaddy.</summary>
    Unreachable = 4,
}
