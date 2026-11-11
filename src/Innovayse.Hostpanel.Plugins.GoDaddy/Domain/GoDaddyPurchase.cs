using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>A registration, ready to be sent.</summary>
/// <param name="Domain">The domain to register.</param>
/// <param name="Years">The period in years, 1 to 10.</param>
/// <param name="Privacy">Whether WHOIS privacy is bought with the domain.</param>
/// <param name="AutoRenew">Whether GoDaddy renews the domain by itself.</param>
/// <param name="Nameservers">The nameservers, or an empty list to keep GoDaddy's own.</param>
/// <param name="Contact">The contact used for every role. Personal data: it goes into the request body only.</param>
/// <param name="Consent">The accepted agreements.</param>
internal sealed record GoDaddyPurchase(
    GoDaddyDomainName Domain,
    int Years,
    bool Privacy,
    bool AutoRenew,
    IReadOnlyList<string> Nameservers,
    RegistrarContact Contact,
    GoDaddyConsent Consent);
