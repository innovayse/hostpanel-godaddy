namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

/// <summary>What a domain's status word means for an order that is waiting to finish.</summary>
internal enum GoDaddyDomainStatus
{
    /// <summary>The domain is registered and active.</summary>
    Active = 1,

    /// <summary>
    /// GoDaddy is still working on the domain, the domain waits for someone, or the word is not one this plugin knows.
    /// </summary>
    Pending = 2,

    /// <summary>
    /// The order failed, or the domain was cancelled, reverted, confiscated or moved out of the account, so waiting
    /// longer will not help.
    /// </summary>
    Failed = 3,
}
