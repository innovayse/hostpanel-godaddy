using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>What GoDaddy holds for one domain of the account.</summary>
/// <param name="Name">The domain.</param>
/// <param name="Status">What the status word means for an order that is waiting.</param>
/// <param name="ExpiresAt">When the registration ends, or null when GoDaddy did not say.</param>
/// <param name="AutoRenew">Whether GoDaddy renews the domain by itself.</param>
/// <param name="Privacy">Whether WHOIS privacy is on.</param>
/// <param name="Locked">Whether the registrar lock is on.</param>
/// <param name="Nameservers">The nameservers in lower case, in the order GoDaddy lists them.</param>
/// <param name="AuthCode">The authorization code, or null when GoDaddy shows none. Secret: printed masked.</param>
/// <param name="Registrant">
/// The registrant contact, or null when GoDaddy shows none. Personal data: printed masked.
/// </param>
/// <param name="Admin">The administrative contact, or null when none is shown. Personal data: printed masked.</param>
/// <param name="Technical">The technical contact, or null when none is shown. Personal data: printed masked.</param>
/// <param name="Billing">The billing contact, or null when none is shown. Personal data: printed masked.</param>
internal sealed record GoDaddyDomainInfo(
    GoDaddyDomainName Name,
    GoDaddyDomainStatus Status,
    DateTimeOffset? ExpiresAt,
    bool AutoRenew,
    bool Privacy,
    bool Locked,
    IReadOnlyList<string> Nameservers,
    string? AuthCode,
    RegistrarContact? Registrant,
    RegistrarContact? Admin,
    RegistrarContact? Technical,
    RegistrarContact? Billing)
{
    /// <summary>Prints the record without its authorization code, so the generated ToString never reveals it.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Name = ").Append(Name);
        builder.Append(", Status = ").Append(Status);
        builder.Append(", ExpiresAt = ").Append(ExpiresAt);
        builder.Append(", AutoRenew = ").Append(AutoRenew);
        builder.Append(", Privacy = ").Append(Privacy);
        builder.Append(", Locked = ").Append(Locked);
        builder.Append(", Nameservers = ").Append(Nameservers.Count);
        builder.Append(", AuthCode = ").Append(AuthCode is null ? "null" : SecretMask.Text);
        builder.Append(", Registrant = ").Append(Registrant);
        builder.Append(", Admin = ").Append(Admin);
        builder.Append(", Technical = ").Append(Technical);
        builder.Append(", Billing = ").Append(Billing);
        return true;
    }
}
