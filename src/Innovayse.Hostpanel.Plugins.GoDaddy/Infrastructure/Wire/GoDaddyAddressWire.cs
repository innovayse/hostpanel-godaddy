using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The postal address of a contact, in GoDaddy's JSON.</summary>
/// <param name="Address1">The first street line. Personal data.</param>
/// <param name="Address2">The second street line, or null. Personal data.</param>
/// <param name="City">The city. Personal data.</param>
/// <param name="Country">The ISO 3166 alpha-2 country code.</param>
/// <param name="PostalCode">The postal code. Personal data.</param>
/// <param name="State">The state or province. Personal data.</param>
internal sealed record GoDaddyAddressWire(
    string? Address1,
    string? Address2,
    string? City,
    string? Country,
    string? PostalCode,
    string? State)
{
    /// <summary>Prints the record without its members, so the generated ToString never reveals personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("the members are not printed");
        return true;
    }
}
