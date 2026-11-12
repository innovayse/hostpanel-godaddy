using System.Text;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The body of an incoming transfer, in GoDaddy's JSON.</summary>
/// <param name="AuthCode">The authorization code. Secret: printed masked.</param>
/// <param name="Consent">The accepted agreements.</param>
/// <param name="ContactAdmin">The administrative contact.</param>
/// <param name="ContactBilling">The billing contact.</param>
/// <param name="ContactRegistrant">The registrant contact.</param>
/// <param name="ContactTech">The technical contact.</param>
/// <param name="Period">The period in years.</param>
/// <param name="Privacy">Whether WHOIS privacy is bought with the transfer.</param>
/// <param name="RenewAuto">Whether GoDaddy renews the domain by itself.</param>
internal sealed record GoDaddyTransferWire(
    string AuthCode,
    GoDaddyConsentWire Consent,
    GoDaddyContactWire ContactAdmin,
    GoDaddyContactWire ContactBilling,
    GoDaddyContactWire ContactRegistrant,
    GoDaddyContactWire ContactTech,
    int Period,
    bool Privacy,
    bool RenewAuto)
{
    /// <summary>Prints the record without its authorization code, so the generated ToString never reveals it.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Period = ").Append(Period).Append(", AuthCode = ").Append(GoDaddyMask.Text);
        return true;
    }
}
