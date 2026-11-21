using System.Globalization;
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

    /// <summary>Writes a registration, with the contact of every role.</summary>
    /// <param name="purchase">The registration.</param>
    /// <returns>The wire body.</returns>
    public static GoDaddyPurchaseWire Purchase(GoDaddyPurchase purchase)
    {
        return new GoDaddyPurchaseWire(
            Consent(purchase.Consent),
            GoDaddyContactMapper.ToWire(purchase.Contacts.Admin),
            GoDaddyContactMapper.ToWire(purchase.Contacts.Billing),
            GoDaddyContactMapper.ToWire(purchase.Contacts.Registrant),
            GoDaddyContactMapper.ToWire(purchase.Contacts.Technical),
            purchase.Domain.Name,
            purchase.Nameservers.Count == 0 ? null : purchase.Nameservers,
            purchase.Years,
            purchase.Privacy,
            purchase.AutoRenew);
    }

    /// <summary>Writes an incoming transfer, with the contact of every role.</summary>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The wire body.</returns>
    public static GoDaddyTransferWire Transfer(GoDaddyTransfer transfer)
    {
        return new GoDaddyTransferWire(
            transfer.AuthCode,
            Consent(transfer.Consent),
            GoDaddyContactMapper.ToWire(transfer.Contacts.Admin),
            GoDaddyContactMapper.ToWire(transfer.Contacts.Billing),
            GoDaddyContactMapper.ToWire(transfer.Contacts.Registrant),
            GoDaddyContactMapper.ToWire(transfer.Contacts.Technical),
            transfer.Years,
            transfer.Privacy,
            TransferRenewsAutomatically);
    }

    /// <summary>Writes a change of the contacts of a domain, with the contact of every role.</summary>
    /// <param name="contacts">The four contacts. Personal data.</param>
    /// <returns>The wire body.</returns>
    public static GoDaddyContactsWire Contacts(GoDaddyRoleContacts contacts)
    {
        return new GoDaddyContactsWire(
            GoDaddyContactMapper.ToWire(contacts.Admin),
            GoDaddyContactMapper.ToWire(contacts.Billing),
            GoDaddyContactMapper.ToWire(contacts.Registrant),
            GoDaddyContactMapper.ToWire(contacts.Technical));
    }

    /// <summary>Writes a change to the settings of a domain.</summary>
    /// <param name="change">The change.</param>
    /// <returns>The wire body; a member that is not changed is null and is not sent.</returns>
    public static GoDaddyDomainChangeWire DomainChange(GoDaddyDomainChange change)
    {
        return new GoDaddyDomainChangeWire(change.Locked, change.Nameservers, change.AutoRenew);
    }
}
