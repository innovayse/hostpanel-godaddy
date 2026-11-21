using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>The consent GoDaddy asks for with every purchase: who accepted which agreements, and when.</summary>
/// <param name="AgreedAt">When the agreements were accepted.</param>
/// <param name="AgreedBy">The address recorded as the one that accepted them. Personal data: printed masked.</param>
/// <param name="AgreementKeys">The keys of the agreements GoDaddy listed for the top level domain.</param>
internal sealed record GoDaddyConsent(DateTimeOffset AgreedAt, string AgreedBy, IReadOnlyList<string> AgreementKeys)
{
    /// <summary>Prints the record without the address of the buyer, so ToString never reveals it.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("AgreedAt = ").Append(AgreedAt);
        builder.Append(", AgreedBy = ").Append(SecretMask.Text);
        builder.Append(", AgreementKeys = ").Append(AgreementKeys.Count);
        return true;
    }
}
