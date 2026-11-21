using System.Globalization;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

/// <summary>The one mapping from the domain GoDaddy describes to what the plugin works with.</summary>
internal static class GoDaddyDomainReader
{
    /// <summary>Reads a domain of the account.</summary>
    /// <param name="name">The domain that was asked for.</param>
    /// <param name="wire">The domain as GoDaddy describes it.</param>
    /// <returns>
    /// The domain. A flag GoDaddy leaves out is off, a status word the table does not know is pending, and an expiry
    /// that is missing or not a date is unknown.
    /// </returns>
    public static GoDaddyDomainInfo Read(GoDaddyDomainName name, GoDaddyDomainWire wire)
    {
        var servers = (wire.NameServers ?? [])
            .Select(GoDaddyHostName.Normalize)
            .OfType<string>()
            .ToList();
        return new GoDaddyDomainInfo(
            name,
            GoDaddyStatusWords.Parse(wire.Status),
            ParseExpiry(wire.Expires),
            wire.RenewAuto ?? false,
            wire.Privacy ?? false,
            wire.Locked ?? false,
            servers,
            string.IsNullOrWhiteSpace(wire.AuthCode) ? null : wire.AuthCode.Trim(),
            ContactOf(wire.ContactRegistrant),
            ContactOf(wire.ContactAdmin),
            ContactOf(wire.ContactTech),
            ContactOf(wire.ContactBilling));
    }

    /// <summary>Reads one row of the list of the domains of the account.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="wire">The row as GoDaddy describes it.</param>
    /// <returns>
    /// The row. An internationalized name is read in its punycode form, whether GoDaddy writes it that way or in
    /// Unicode. A status word the table does not know is pending, and an unknown expiry is null.
    /// </returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The row holds no name that is a domain name, which is the only fault of a row that makes the page unreadable:
    /// leaving such a row out would break the rule that a listing holds every domain exactly once.
    /// </exception>
    public static GoDaddyDomainSummary ReadSummary(string operation, GoDaddyDomainSummaryWire wire)
    {
        var name = GoDaddyDomainName.TryParse(wire.Domain)
            ?? GoDaddyDomainName.TryParse(ToPunycode(wire.Domain))
            ?? throw new GoDaddyUnexpectedReplyException(operation, "a listed domain has no usable name");
        return new GoDaddyDomainSummary(name, GoDaddyStatusWords.Parse(wire.Status), ParseExpiry(wire.Expires));
    }

    /// <summary>Reads a contact of a domain.</summary>
    /// <param name="wire">The contact as GoDaddy describes it, or null when it shows none. Personal data.</param>
    /// <returns>The contact, or null when GoDaddy shows none.</returns>
    private static RegistrarContact? ContactOf(GoDaddyContactWire? wire)
    {
        return wire is null ? null : GoDaddyContactMapper.FromWire(wire);
    }

    /// <summary>Writes an internationalized domain name in its ASCII (punycode) form.</summary>
    /// <param name="text">The name as GoDaddy wrote it, or null.</param>
    /// <returns>The ASCII form, or null when there is no text or it cannot be a domain name.</returns>
    private static string? ToPunycode(string? text)
    {
        try
        {
            return text is null ? null : new IdnMapping().GetAscii(text.Trim());
        }
        catch (ArgumentException)
        {
            // IdnMapping reports a text that cannot be a domain name by throwing; the caller treats it as no name.
            return null;
        }
    }

    /// <summary>Reads the expiry date.</summary>
    /// <param name="text">The ISO 8601 text, or null.</param>
    /// <returns>The moment in UTC, or null when there is no text or it is not a date.</returns>
    private static DateTimeOffset? ParseExpiry(string? text)
    {
        var styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, styles, out var moment) ? moment : null;
    }
}
