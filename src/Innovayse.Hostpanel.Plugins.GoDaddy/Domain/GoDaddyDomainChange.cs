namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>A change to the settings of a domain; the members that are null are left as they are.</summary>
/// <param name="Locked">The registrar lock, or null to leave it.</param>
/// <param name="Nameservers">The complete list of nameservers, or null to leave them.</param>
/// <param name="AutoRenew">The automatic renewal, or null to leave it.</param>
internal sealed record GoDaddyDomainChange(bool? Locked, IReadOnlyList<string>? Nameservers, bool? AutoRenew)
{
    /// <summary>Builds the change of the registrar lock.</summary>
    /// <param name="locked">The wanted state.</param>
    /// <returns>The change.</returns>
    public static GoDaddyDomainChange Lock(bool locked)
    {
        return new GoDaddyDomainChange(locked, null, null);
    }

    /// <summary>Builds the change of the nameservers.</summary>
    /// <param name="nameservers">The complete list of checked nameservers.</param>
    /// <returns>The change.</returns>
    public static GoDaddyDomainChange Servers(IReadOnlyList<string> nameservers)
    {
        return new GoDaddyDomainChange(null, nameservers, null);
    }

    /// <summary>Builds the change of the automatic renewal.</summary>
    /// <param name="autoRenew">The wanted state.</param>
    /// <returns>The change.</returns>
    public static GoDaddyDomainChange Renewal(bool autoRenew)
    {
        return new GoDaddyDomainChange(null, null, autoRenew);
    }
}
