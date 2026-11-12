using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>A contact, in GoDaddy's JSON.</summary>
/// <param name="AddressMailing">The postal address.</param>
/// <param name="Email">The e-mail address. Personal data.</param>
/// <param name="NameFirst">The first name. Personal data.</param>
/// <param name="NameLast">The last name. Personal data.</param>
/// <param name="Organization">The organization, or null. Personal data.</param>
/// <param name="Phone">The phone number. Personal data.</param>
internal sealed record GoDaddyContactWire(
    GoDaddyAddressWire? AddressMailing,
    string? Email,
    string? NameFirst,
    string? NameLast,
    string? Organization,
    string? Phone)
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
