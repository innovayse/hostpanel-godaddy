namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

/// <summary>
/// The GoDaddy environment a connection talks to. The two never mix: a key pair of one environment is refused by the
/// other, and a request meant for one must never reach the other.
/// </summary>
internal enum GoDaddyEnvironment
{
    /// <summary>The live API, where a registration spends real money.</summary>
    Production = 1,

    /// <summary>The OTE test API, where nothing is registered for real.</summary>
    Ote = 2,
}
