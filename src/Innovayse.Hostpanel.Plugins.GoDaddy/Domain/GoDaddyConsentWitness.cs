using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>Who accepted the agreements and when, before the keys of the agreements are known.</summary>
/// <param name="AgreedAt">When the agreements were accepted.</param>
/// <param name="AgreedBy">
/// The address recorded as the one that accepted them, in its canonical form. Personal data: printed masked.
/// </param>
internal sealed record GoDaddyConsentWitness(DateTimeOffset AgreedAt, string AgreedBy)
{
    /// <summary>Completes the consent with the agreements GoDaddy listed for the top level domain.</summary>
    /// <param name="agreementKeys">The keys of the agreements.</param>
    /// <returns>The consent GoDaddy asks for with a purchase.</returns>
    public GoDaddyConsent Keyed(IReadOnlyList<string> agreementKeys)
    {
        return new GoDaddyConsent(AgreedAt, AgreedBy, agreementKeys);
    }

    /// <summary>Prints the record without the address of the buyer, so ToString never reveals it.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("AgreedAt = ").Append(AgreedAt);
        builder.Append(", AgreedBy = ").Append(SecretMask.Text);
        return true;
    }
}
