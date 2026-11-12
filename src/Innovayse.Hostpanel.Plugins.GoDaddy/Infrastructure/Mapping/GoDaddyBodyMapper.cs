using System.Globalization;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

/// <summary>The one mapping from what the plugin means to send to the body GoDaddy takes.</summary>
internal static class GoDaddyBodyMapper
{
    /// <summary>The format of the moment the agreements were accepted: ISO 8601 in UTC, to the second.</summary>
    private const string AgreedAtFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <summary>
    /// Whether GoDaddy renews a transferred domain by itself; the contract has no wish, so it does not.
    /// </summary>
    private const bool TransferRenewsAutomatically = false;

    /// <summary>Writes the consent.</summary>
    /// <param name="consent">The accepted agreements.</param>
    /// <returns>The wire consent.</returns>
    public static GoDaddyConsentWire Consent(GoDaddyConsent consent)
    {
        return new GoDaddyConsentWire(
            consent.AgreedAt.UtcDateTime.ToString(AgreedAtFormat, CultureInfo.InvariantCulture),
            consent.AgreedBy,
            consent.AgreementKeys);
    }

    /// <summary>Writes a registration. The host holds one contact, so every role gets it.</summary>
    /// <param name="purchase">The registration.</param>
    /// <returns>The wire body.</returns>
    public static GoDaddyPurchaseWire Purchase(GoDaddyPurchase purchase)
    {
        var contact = GoDaddyContactMapper.ToWire(purchase.Contact);
        return new GoDaddyPurchaseWire(
            Consent(purchase.Consent),
            contact,
            contact,
            contact,
            contact,
            purchase.Domain.Name,
            purchase.Nameservers.Count == 0 ? null : purchase.Nameservers,
            purchase.Years,
            purchase.Privacy,
            purchase.AutoRenew);
    }

    /// <summary>Writes an incoming transfer. The host holds one contact, so every role gets it.</summary>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The wire body.</returns>
    public static GoDaddyTransferWire Transfer(GoDaddyTransfer transfer)
    {
        var contact = GoDaddyContactMapper.ToWire(transfer.Contact);
        return new GoDaddyTransferWire(
            transfer.AuthCode,
            Consent(transfer.Consent),
            contact,
            contact,
            contact,
            contact,
            GoDaddyLimits.TransferYears,
            transfer.Privacy,
            TransferRenewsAutomatically);
    }

    /// <summary>Writes a change of the contacts of a domain, one contact in every role.</summary>
    /// <param name="contact">The contact. Personal data.</param>
    /// <returns>The wire body.</returns>
    public static GoDaddyContactsWire Contacts(RegistrarContact contact)
    {
        var wire = GoDaddyContactMapper.ToWire(contact);
        return new GoDaddyContactsWire(wire, wire, wire, wire);
    }

    /// <summary>Writes a change to the settings of a domain.</summary>
    /// <param name="change">The change.</param>
    /// <returns>The wire body; a member that is not changed is null and is not sent.</returns>
    public static GoDaddyDomainChangeWire DomainChange(GoDaddyDomainChange change)
    {
        return new GoDaddyDomainChangeWire(change.Locked, change.Nameservers, change.AutoRenew);
    }
}
