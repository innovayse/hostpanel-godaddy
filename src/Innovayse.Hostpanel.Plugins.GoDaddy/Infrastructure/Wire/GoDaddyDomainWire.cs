using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>A domain of the account, in GoDaddy's JSON. Only the members the plugin reads are listed.</summary>
/// <param name="Status">The status word.</param>
/// <param name="Expires">When the registration ends, as ISO 8601 text.</param>
/// <param name="RenewAuto">Whether GoDaddy renews the domain by itself.</param>
/// <param name="Privacy">Whether WHOIS privacy is on.</param>
/// <param name="Locked">Whether the registrar lock is on.</param>
/// <param name="NameServers">The nameservers.</param>
/// <param name="AuthCode">The authorization code. Secret.</param>
/// <param name="ContactRegistrant">The registrant contact. Personal data.</param>
/// <param name="ContactAdmin">The administrative contact. Personal data.</param>
/// <param name="ContactBilling">The billing contact. Personal data.</param>
/// <param name="ContactTech">The technical contact. Personal data.</param>
internal sealed record GoDaddyDomainWire(
    string? Status,
    string? Expires,
    bool? RenewAuto,
    bool? Privacy,
    bool? Locked,
    IReadOnlyList<string>? NameServers,
    string? AuthCode,
    GoDaddyContactWire? ContactRegistrant,
    GoDaddyContactWire? ContactAdmin,
    GoDaddyContactWire? ContactBilling,
    GoDaddyContactWire? ContactTech)
{
    /// <summary>Prints the record without its secret and personal members.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Status = ").Append(Status);
        return true;
    }
}
