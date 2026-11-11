namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The body of a change of the contacts of a domain, in GoDaddy's JSON.</summary>
/// <param name="ContactAdmin">The administrative contact.</param>
/// <param name="ContactBilling">The billing contact.</param>
/// <param name="ContactRegistrant">The registrant contact.</param>
/// <param name="ContactTech">The technical contact.</param>
internal sealed record GoDaddyContactsWire(
    GoDaddyContactWire ContactAdmin,
    GoDaddyContactWire ContactBilling,
    GoDaddyContactWire ContactRegistrant,
    GoDaddyContactWire ContactTech);
