using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

/// <summary>The one mapping between a contact of the host and a contact of GoDaddy, in both directions.</summary>
internal static class GoDaddyContactMapper
{
    /// <summary>
    /// Whether the contact shows in WHOIS. The v1 contact schema requires the flag; the host has no wish for it, so the
    /// contact stays hidden.
    /// </summary>
    private const bool ExposeInWhois = false;

    /// <summary>Writes a contact the way GoDaddy takes it.</summary>
    /// <param name="contact">The contact. Personal data.</param>
    /// <returns>The wire contact.</returns>
    public static GoDaddyContactWire ToWire(RegistrarContact contact)
    {
        var address = new GoDaddyAddressWire(
            contact.Address1,
            contact.Address2,
            contact.City,
            contact.Country,
            contact.PostalCode,
            contact.State);
        return new GoDaddyContactWire(
            address,
            contact.Email,
            contact.FirstName,
            contact.LastName,
            contact.Organization,
            contact.Phone,
            ExposeInWhois,
            ExposeInWhois);
    }

    /// <summary>Reads a contact GoDaddy holds. A field GoDaddy leaves out becomes an empty text.</summary>
    /// <param name="wire">The wire contact. Personal data.</param>
    /// <returns>The contact.</returns>
    public static RegistrarContact FromWire(GoDaddyContactWire wire)
    {
        var address = wire.AddressMailing;
        return new RegistrarContact(
            wire.NameFirst ?? string.Empty,
            wire.NameLast ?? string.Empty,
            wire.Organization,
            wire.Email ?? string.Empty,
            wire.Phone ?? string.Empty,
            address?.Address1 ?? string.Empty,
            address?.Address2,
            address?.City ?? string.Empty,
            address?.State ?? string.Empty,
            address?.PostalCode ?? string.Empty,
            address?.Country ?? string.Empty);
    }
}
