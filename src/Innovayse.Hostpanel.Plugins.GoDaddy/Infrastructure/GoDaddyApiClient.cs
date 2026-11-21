using System.Globalization;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;

/// <summary>
/// GoDaddy's Domains API over the host's transport. It builds each call from the plugin's own types, sends it through
/// <see cref="GoDaddyHttp"/> and turns the answer into a reply: a refusal GoDaddy gives is a failure in the reply, and
/// an answer the plugin cannot trust throws.
/// </summary>
/// <remarks>
/// A purchase, a renewal and a transfer count only when GoDaddy answers with an order. Logs carry
/// the operation name, the HTTP status and the error code only: the request address, the message of the error and the
/// body can echo a domain or a contact.
/// </remarks>
internal sealed class GoDaddyApiClient : IGoDaddyApi
{
    /// <summary>Sends the calls.</summary>
    private readonly GoDaddyHttp _http;

    /// <summary>Where a refusal is recorded.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyApiClient"/> class.</summary>
    /// <param name="http">Sends the calls.</param>
    /// <param name="logger">Where a refusal is recorded.</param>
    public GoDaddyApiClient(GoDaddyHttp http, ILogger logger)
    {
        _http = http;
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply<GoDaddyDomainInfo>> GetDomainAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        CancellationToken ct)
    {
        var call = new GoDaddyCall(
            GoDaddyOperations.GetDomain,
            HttpMethod.Get,
            GoDaddyPaths.Domain(domain.Name),
            NotFoundIsAbsence: true);
        return QueryAsync(
            connection,
            call,
            body => GoDaddyDomainReader.Read(domain, GoDaddyJson.Read<GoDaddyDomainWire>(call.Operation, body)),
            ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply<RegistrarAvailability>> CheckAvailabilityAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        CancellationToken ct)
    {
        var path = GoDaddyPaths.WithQuery(
            GoDaddyPaths.Available,
            (GoDaddyQueryKeys.Domain, domain.Name),
            (GoDaddyQueryKeys.CheckType, GoDaddyQueryKeys.FullCheck));
        var call = new GoDaddyCall(GoDaddyOperations.CheckAvailability, HttpMethod.Get, path);
        return QueryAsync(connection, call, body => ReadAvailability(call.Operation, body), ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply<IReadOnlyList<string>>> GetAgreementKeysAsync(
        GoDaddyConnection connection,
        string tld,
        bool privacy,
        bool forTransfer,
        CancellationToken ct)
    {
        var path = GoDaddyPaths.WithQuery(
            GoDaddyPaths.Agreements,
            (GoDaddyQueryKeys.Tlds, tld),
            (GoDaddyQueryKeys.Privacy, GoDaddyPaths.Flag(privacy)),
            (GoDaddyQueryKeys.ForTransfer, GoDaddyPaths.Flag(forTransfer)));
        var call = new GoDaddyCall(GoDaddyOperations.GetAgreements, HttpMethod.Get, path);
        return QueryAsync(connection, call, body => ReadAgreementKeys(call.Operation, body), ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply> PurchaseAsync(
        GoDaddyConnection connection,
        GoDaddyPurchase purchase,
        CancellationToken ct)
    {
        var call = new GoDaddyCall(
            GoDaddyOperations.Purchase,
            HttpMethod.Post,
            GoDaddyPaths.Purchase,
            GoDaddyJson.Write(GoDaddyBodyMapper.Purchase(purchase)));
        return OrderAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply> RenewAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        int years,
        CancellationToken ct)
    {
        var call = new GoDaddyCall(
            GoDaddyOperations.Renew,
            HttpMethod.Post,
            GoDaddyPaths.Renew(domain.Name),
            GoDaddyJson.Write(new GoDaddyRenewWire(years)));
        return OrderAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply> TransferInAsync(
        GoDaddyConnection connection,
        GoDaddyTransfer transfer,
        CancellationToken ct)
    {
        var call = new GoDaddyCall(
            GoDaddyOperations.TransferIn,
            HttpMethod.Post,
            GoDaddyPaths.Transfer(transfer.Domain.Name),
            GoDaddyJson.Write(GoDaddyBodyMapper.Transfer(transfer)));
        return OrderAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply> ChangeDomainAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        GoDaddyDomainChange change,
        CancellationToken ct)
    {
        var call = new GoDaddyCall(
            GoDaddyOperations.ChangeDomain,
            HttpMethod.Patch,
            GoDaddyPaths.Domain(domain.Name),
            GoDaddyJson.Write(GoDaddyBodyMapper.DomainChange(change)));
        return ChangeAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply> ChangeContactsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        GoDaddyRoleContacts contacts,
        CancellationToken ct)
    {
        var call = new GoDaddyCall(
            GoDaddyOperations.ChangeContacts,
            HttpMethod.Patch,
            GoDaddyPaths.Contacts(domain.Name),
            GoDaddyJson.Write(GoDaddyBodyMapper.Contacts(contacts)));
        return ChangeAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply<IReadOnlyList<RegistrarDnsRecord>>> GetRecordsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        CancellationToken ct)
    {
        var call = new GoDaddyCall(
            GoDaddyOperations.GetRecords,
            HttpMethod.Get,
            GoDaddyPaths.Records(domain.Name),
            NotFoundIsAbsence: true);
        return QueryAsync(connection, call, body => ReadRecords(call.Operation, body), ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply<IReadOnlyList<RegistrarDnsRecord>>> GetRecordSetAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        RegistrarDnsRecord like,
        CancellationToken ct)
    {
        var path = GoDaddyPaths.RecordSet(domain.Name, GoDaddyRecordMapper.WordOf(like.Type), like.Host);
        var call = new GoDaddyCall(GoDaddyOperations.GetRecordSet, HttpMethod.Get, path, NotFoundIsAbsence: true);
        return QueryAsync(connection, call, body => ReadRecords(call.Operation, body), ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply> AddRecordsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        IReadOnlyList<RegistrarDnsRecord> records,
        CancellationToken ct)
    {
        var call = new GoDaddyCall(
            GoDaddyOperations.AddRecords,
            HttpMethod.Patch,
            GoDaddyPaths.Records(domain.Name),
            GoDaddyJson.Write(records.Select(GoDaddyRecordMapper.ToWire).ToList()));
        return ChangeAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply> ReplaceRecordsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        RegistrarDnsRecord like,
        IReadOnlyList<RegistrarDnsRecord> records,
        CancellationToken ct)
    {
        var path = GoDaddyPaths.RecordSet(domain.Name, GoDaddyRecordMapper.WordOf(like.Type), like.Host);
        var call = new GoDaddyCall(
            GoDaddyOperations.ReplaceRecords,
            HttpMethod.Put,
            path,
            GoDaddyJson.Write(records.Select(GoDaddyRecordMapper.ToItem).ToList()));
        return ChangeAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply> DeleteRecordsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        RegistrarDnsRecord like,
        CancellationToken ct)
    {
        var path = GoDaddyPaths.RecordSet(domain.Name, GoDaddyRecordMapper.WordOf(like.Type), like.Host);
        var call = new GoDaddyCall(GoDaddyOperations.DeleteRecords, HttpMethod.Delete, path);
        return ChangeAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply<GoDaddyDomainPage>> ListDomainsAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName? marker,
        int limit,
        CancellationToken ct)
    {
        var query = new List<(string Key, string Value)>
        {
            (GoDaddyQueryKeys.Limit, limit.ToString(CultureInfo.InvariantCulture)),
        };
        if (marker is not null)
        {
            query.Add((GoDaddyQueryKeys.Marker, marker.Name));
        }

        var path = GoDaddyPaths.WithQuery(GoDaddyPaths.Domains, [.. query]);
        var call = new GoDaddyCall(GoDaddyOperations.ListDomains, HttpMethod.Get, path);
        return QueryAsync(connection, call, body => ReadDomainPage(call.Operation, body), ct);
    }

    /// <inheritdoc/>
    public Task<GoDaddyReply<IReadOnlyList<string>>> GetSuggestionsAsync(
        GoDaddyConnection connection,
        string query,
        IReadOnlyList<string> tlds,
        int limit,
        CancellationToken ct)
    {
        var pairs = new List<(string Key, string Value)> { (GoDaddyQueryKeys.Query, query) };
        if (tlds.Count > 0)
        {
            pairs.Add((GoDaddyQueryKeys.Tlds, string.Join(',', tlds)));
        }

        pairs.Add((GoDaddyQueryKeys.Limit, limit.ToString(CultureInfo.InvariantCulture)));
        var path = GoDaddyPaths.WithQuery(GoDaddyPaths.Suggest, [.. pairs]);
        var call = new GoDaddyCall(GoDaddyOperations.GetSuggestions, HttpMethod.Get, path);
        return QueryAsync(connection, call, body => ReadSuggestions(call.Operation, body), ct);
    }

    /// <summary>Reads the answer to an availability check.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>Available only when GoDaddy says the name is available and that the answer is definitive.</returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">The body is not JSON of the documented shape.</exception>
    private static RegistrarAvailability ReadAvailability(string operation, string body)
    {
        var wire = GoDaddyJson.Read<GoDaddyAvailabilityWire>(operation, body);
        return new RegistrarAvailability(wire.Available == true && wire.Definitive == true);
    }

    /// <summary>Reads the keys of an agreement list.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The keys that are present.</returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The body is not a JSON list of agreements, or one of its elements is the JSON null.
    /// </exception>
    private static IReadOnlyList<string> ReadAgreementKeys(string operation, string body)
    {
        return GoDaddyJson.ReadList<GoDaddyAgreementWire>(operation, body)
            .Select(agreement => agreement.AgreementKey)
            .OfType<string>()
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .ToList();
    }

    /// <summary>Reads a page of the list of the domains of the account.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The rows of the page.</returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The body is not a JSON list of domains, one of its elements is the JSON null, or a row has no usable name.
    /// </exception>
    private static GoDaddyDomainPage ReadDomainPage(string operation, string body)
    {
        return new GoDaddyDomainPage(
            GoDaddyJson.ReadList<GoDaddyDomainSummaryWire>(operation, body)
                .Select(row => GoDaddyDomainReader.ReadSummary(operation, row))
                .ToList());
    }

    /// <summary>Reads the names of a suggestion list.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The names that are present; they are not checked here.</returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The body is not a JSON list of suggestions, or one of its elements is the JSON null.
    /// </exception>
    private static IReadOnlyList<string> ReadSuggestions(string operation, string body)
    {
        return GoDaddyJson.ReadList<GoDaddySuggestionWire>(operation, body)
            .Select(suggestion => suggestion.Domain)
            .OfType<string>()
            .ToList();
    }

    /// <summary>Reads the records of a zone.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The records of a type the plugin can represent.</returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The body is not a JSON list of records, or one of its elements is the JSON null.
    /// </exception>
    private static IReadOnlyList<RegistrarDnsRecord> ReadRecords(string operation, string body)
    {
        return GoDaddyJson.ReadList<GoDaddyRecordWire>(operation, body)
            .Select(GoDaddyRecordMapper.FromWire)
            .OfType<RegistrarDnsRecord>()
            .ToList();
    }

    /// <summary>Runs a call that reads something.</summary>
    /// <typeparam name="T">What the call reads.</typeparam>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <param name="read">Reads the value out of the body of a successful answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The value, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">GoDaddy did not give a usable answer.</exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    private async Task<GoDaddyReply<T>> QueryAsync<T>(
        GoDaddyConnection connection,
        GoDaddyCall call,
        Func<string, T> read,
        CancellationToken ct)
        where T : class
    {
        var reply = await _http.SendAsync(connection, call, ct);
        return reply.IsSuccess
            ? GoDaddyReply<T>.Answered(read(reply.Body))
            : GoDaddyReply<T>.Refused(FailureOf(call, reply));
    }

    /// <summary>Runs a call that changes something and answers nothing else.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="GoDaddyUnavailableException">GoDaddy did not give a usable answer.</exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is not what the API documents, or the refusal is not one the plugin can act on.
    /// </exception>
    private async Task<GoDaddyReply> ChangeAsync(GoDaddyConnection connection, GoDaddyCall call, CancellationToken ct)
    {
        var reply = await _http.SendAsync(connection, call, ct);
        return reply.IsSuccess ? GoDaddyReply.Accepted : GoDaddyReply.Refused(FailureOf(call, reply));
    }

    /// <summary>
    /// Runs a call that buys something; the purchase counts only when GoDaddy confirms it with an order.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal. A refusal means nothing was bought.</returns>
    /// <exception cref="GoDaddyUnavailableException">GoDaddy did not give a usable answer.</exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is a success without an order, or the refusal is not one the plugin can act on: whether money was
    /// spent is not known.
    /// </exception>
    private async Task<GoDaddyReply> OrderAsync(GoDaddyConnection connection, GoDaddyCall call, CancellationToken ct)
    {
        var reply = await _http.SendAsync(connection, call, ct);
        if (!reply.IsSuccess)
        {
            return GoDaddyReply.Refused(FailureOf(call, reply));
        }

        var order = GoDaddyJson.Read<GoDaddyOrderWire>(call.Operation, reply.Body);
        return order.OrderId is null
            ? throw new GoDaddyUnexpectedReplyException(call.Operation, "the answer holds no order")
            : GoDaddyReply.Accepted;
    }

    /// <summary>Decides why GoDaddy refused a call, and records the refusal.</summary>
    /// <param name="call">The call.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>The failure.</returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">The refusal is not one the plugin can act on.</exception>
    private GoDaddyFailure FailureOf(GoDaddyCall call, GoDaddyHttpReply reply)
    {
        var error = GoDaddyErrorReader.Read(reply.Status, reply.Body);
        var failure = GoDaddyFailures.Classify(error, call.NotFoundIsAbsence);
        if (failure != GoDaddyFailure.NotFound)
        {
            _logger.LogWarning(
                "GoDaddy refused {Operation} with HTTP {Status} and code {Code}.",
                call.Operation,
                (int)reply.Status,
                error.Code ?? "none");
        }

        return failure
            ?? throw new GoDaddyUnexpectedReplyException(call.Operation, "the refusal is not one the API documents");
    }
}
