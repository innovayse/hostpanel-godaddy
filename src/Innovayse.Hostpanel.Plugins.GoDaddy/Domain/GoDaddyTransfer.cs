using System.Text;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>An incoming transfer, ready to be sent.</summary>
/// <param name="Domain">The domain to transfer in.</param>
/// <param name="AuthCode">The authorization code from the losing registrar. Secret: printed masked.</param>
/// <param name="Privacy">Whether WHOIS privacy is bought with the transfer.</param>
/// <param name="Contact">The contact used for every role. Personal data: it goes into the request body only.</param>
/// <param name="Consent">The accepted agreements.</param>
internal sealed record GoDaddyTransfer(
    GoDaddyDomainName Domain,
    string AuthCode,
    bool Privacy,
    RegistrarContact Contact,
    GoDaddyConsent Consent)
{
    /// <summary>The mask printed instead of a secret.</summary>
    private const string Mask = "***";

    /// <summary>Prints the record without its authorization code, so the generated ToString never reveals it.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Domain = ").Append(Domain);
        builder.Append(", AuthCode = ").Append(Mask);
        builder.Append(", Privacy = ").Append(Privacy);
        builder.Append(", Contact = ").Append(Contact);
        builder.Append(", Consent = ").Append(Consent);
        return true;
    }
}
