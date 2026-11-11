namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

/// <summary>What a domain's status word means for an order that is waiting to finish.</summary>
public enum GoDaddyDomainStatus
{
    /// <summary>The domain is registered and active.</summary>
    Active = 1,

    /// <summary>GoDaddy is still working on the domain, or says something this plugin does not know.</summary>
    Pending = 2,

    /// <summary>The order failed or the domain was cancelled, so waiting longer will not help.</summary>
    Failed = 3,
}
