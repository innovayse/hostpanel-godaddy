namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The body of a registration, in GoDaddy's JSON.</summary>
/// <param name="Consent">The accepted agreements.</param>
/// <param name="ContactAdmin">The administrative contact.</param>
/// <param name="ContactBilling">The billing contact.</param>
/// <param name="ContactRegistrant">The registrant contact.</param>
/// <param name="ContactTech">The technical contact.</param>
/// <param name="Domain">The domain to register.</param>
/// <param name="NameServers">The nameservers, or null to keep GoDaddy's own.</param>
/// <param name="Period">The period in years.</param>
/// <param name="Privacy">Whether WHOIS privacy is bought with the domain.</param>
/// <param name="RenewAuto">Whether GoDaddy renews the domain by itself.</param>
internal sealed record GoDaddyPurchaseWire(
    GoDaddyConsentWire Consent,
    GoDaddyContactWire ContactAdmin,
    GoDaddyContactWire ContactBilling,
    GoDaddyContactWire ContactRegistrant,
    GoDaddyContactWire ContactTech,
    string Domain,
    IReadOnlyList<string>? NameServers,
    int Period,
    bool Privacy,
    bool RenewAuto);
