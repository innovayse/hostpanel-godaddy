using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to GoDaddy, in the plugin's own terms. A refusal GoDaddy gives comes back as a failure in
/// the reply. A call whose result is not known (429, 5xx, a deadline, an answer that is not GoDaddy's) throws, so the
/// caller never mistakes it for a refusal.
/// </summary>
internal interface IGoDaddyApi
{
    /// <summary>Reads what the account holds for a domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The domain, or a failure: not found for a domain the account does not hold.
    /// </returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply<GoDaddyDomainInfo>> GetDomainAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        CancellationToken ct);

    /// <summary>Asks whether a domain can be registered now.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The availability, which is true only when GoDaddy says the answer is definitive.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply<RegistrarAvailability>> CheckAvailabilityAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        CancellationToken ct);

    /// <summary>Lists the keys of the agreements the buyer must accept for a top level domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="tld">The top level domain, such as <c>co.uk</c>.</param>
    /// <param name="privacy">Whether WHOIS privacy is part of the purchase.</param>
    /// <param name="forTransfer">Whether the purchase is a transfer in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The agreement keys.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply<IReadOnlyList<string>>> GetAgreementKeysAsync(
        GoDaddyConnection connection,
        string tld,
        bool privacy,
        bool forTransfer,
        CancellationToken ct);

    /// <summary>Registers a domain. The purchase counts only when GoDaddy confirms it with an order.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="purchase">The registration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal; a refusal means nothing was bought.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply> PurchaseAsync(GoDaddyConnection connection, GoDaddyPurchase purchase, CancellationToken ct);

    /// <summary>Renews a domain. The renewal counts only when GoDaddy confirms it with an order.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="years">The period in years.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal; a refusal means nothing was bought.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply> RenewAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        int years,
        CancellationToken ct);

    /// <summary>Starts an incoming transfer. The transfer counts only when GoDaddy confirms it with an order.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal; a refusal means nothing was bought.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply> TransferInAsync(GoDaddyConnection connection, GoDaddyTransfer transfer, CancellationToken ct);

    /// <summary>Changes the lock, the nameservers or the automatic renewal of a domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="change">The change.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply> ChangeDomainAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        GoDaddyDomainChange change,
        CancellationToken ct);

    /// <summary>Replaces the contacts of a domain, the contact of every role.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="contacts">The four contacts. Personal data: they go into the request body only.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply> ChangeContactsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        GoDaddyRoleContacts contacts,
        CancellationToken ct);

    /// <summary>Reads every record of the zone that the plugin can represent.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records; service records and other types the contract has no member for are left out.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply<IReadOnlyList<RegistrarDnsRecord>>> GetRecordsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        CancellationToken ct);

    /// <summary>Reads one set of the zone: every record of one type and name.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="like">A record that names the set by its type and name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records of the set that the plugin can represent, none for a set the zone lacks.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The type of <paramref name="like"/> cannot be written.</exception>
    Task<GoDaddyReply<IReadOnlyList<RegistrarDnsRecord>>> GetRecordSetAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        RegistrarDnsRecord like,
        CancellationToken ct);

    /// <summary>Adds records to the zone without touching the ones that are there.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="records">The records to add.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply> AddRecordsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        IReadOnlyList<RegistrarDnsRecord> records,
        CancellationToken ct);

    /// <summary>Replaces a whole set of the zone: every record of one type and name.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="like">A record that names the set by its type and name.</param>
    /// <param name="records">The complete new set, at least one record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The type of <paramref name="like"/> cannot be written.</exception>
    Task<GoDaddyReply> ReplaceRecordsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        RegistrarDnsRecord like,
        IReadOnlyList<RegistrarDnsRecord> records,
        CancellationToken ct);

    /// <summary>Removes a whole set of the zone: every record of one type and name.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="like">A record that names the set by its type and name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The type of <paramref name="like"/> cannot be written.</exception>
    Task<GoDaddyReply> DeleteRecordsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        RegistrarDnsRecord like,
        CancellationToken ct);

    /// <summary>Lists a page of the domains of the account.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="marker">The last domain of the page before, or null for the first page.</param>
    /// <param name="limit">The most domains the page may hold.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply<GoDaddyDomainPage>> ListDomainsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName? marker,
        int limit,
        CancellationToken ct);

    /// <summary>Asks for domain names that match a search term.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="query">The word or name the user searched for.</param>
    /// <param name="tlds">The top level domains to suggest, or an empty list for GoDaddy's own choice.</param>
    /// <param name="limit">The most names to ask for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The suggested names as GoDaddy wrote them, which are not checked yet, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached or missed the deadline, so the result is not known.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    Task<GoDaddyReply<IReadOnlyList<string>>> GetSuggestionsAsync(
        GoDaddyConnection connection,
        string query,
        IReadOnlyList<string> tlds,
        int limit,
        CancellationToken ct);
}
