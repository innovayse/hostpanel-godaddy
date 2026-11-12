using System.Globalization;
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
        var contact = wire.ContactRegistrant is { } registrant ? GoDaddyContactMapper.FromWire(registrant) : null;
        return new GoDaddyDomainInfo(
            name,
            GoDaddyStatusWords.Parse(wire.Status),
            ParseExpiry(wire.Expires),
            wire.RenewAuto ?? false,
            wire.Privacy ?? false,
            wire.Locked ?? false,
            servers,
            string.IsNullOrWhiteSpace(wire.AuthCode) ? null : wire.AuthCode.Trim(),
            contact);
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
