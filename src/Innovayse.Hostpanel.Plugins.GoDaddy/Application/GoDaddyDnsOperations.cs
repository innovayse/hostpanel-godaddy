using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The DNS operations of a domain whose zone GoDaddy hosts. GoDaddy edits a zone one set at a time, a set being every
/// record of one type and name, and gives no id to a single record. Each change therefore reads the zone first, finds
/// the record by type, name and value, and writes the set that results, so a repeat finds the work done.
/// </summary>
internal sealed class GoDaddyDnsOperations
{
    /// <summary>The calls to GoDaddy.</summary>
    private readonly IGoDaddyApi _api;

    /// <summary>Reads what the account holds before an operation changes it.</summary>
    private readonly GoDaddyDomainLoader _loader;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyDnsOperations"/> class.</summary>
    /// <param name="api">The calls to GoDaddy.</param>
    /// <param name="loader">Reads what the account holds before an operation changes it.</param>
    public GoDaddyDnsOperations(IGoDaddyApi api, GoDaddyDomainLoader loader)
    {
        _api = api;
        _loader = loader;
    }

    /// <summary>Reads the records of the zone that the plugin can represent.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, <c>NotFound</c> or a refusal.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        return zone.Failure is { } failure
            ? GoDaddyOutcomes.ValueFailure<IReadOnlyList<RegistrarDnsRecord>>(failure, RegistrarRefusalReason.Other)
            : ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Done(zone.Value);
    }

    /// <summary>Adds a record, unless the zone already holds it.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c> or a refusal.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        if (!GoDaddyDnsRecords.IsAcceptable(context.Record))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.DnsRecordInvalid);
        }

        if (zone.Value.Any(held => GoDaddyDnsRecords.Same(held, context.Record)))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = await _api.AddRecordsAsync(zone.Connection, zone.Name, [context.Record], ct);
        return Answer(reply);
    }

    /// <summary>Changes a record, unless the zone already shows the change.</summary>
    /// <param name="context">The account, the domain, the record as it is now and the content it should have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c> or a refusal.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        if (!GoDaddyDnsRecords.IsAcceptable(context.Current) || !GoDaddyDnsRecords.IsAcceptable(context.Updated))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.DnsRecordInvalid);
        }

        var held = zone.Value.FirstOrDefault(record => GoDaddyDnsRecords.Same(record, context.Current));
        if (held is null)
        {
            // The record is gone. When it already has the updated content an earlier attempt did the work.
            return zone.Value.Any(record => GoDaddyDnsRecords.Satisfies(record, context.Updated))
                ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                : OperationResult<RegistrarRefusalReason>.NotFound();
        }

        if (GoDaddyDnsRecords.Satisfies(held, context.Updated))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        if (GoDaddyDnsRecords.InSameSet(context.Current, context.Updated))
        {
            var set = GoDaddyDnsRecords.SetOf(zone.Value, context.Current);
            var rebuilt = GoDaddyDnsRecords.Replace(set, context.Current, context.Updated);
            return Answer(await _api.ReplaceRecordsAsync(zone.Connection, zone.Name, context.Updated, rebuilt, ct));
        }

        // A record that changes its type or name moves between sets: the new one is added first, so a failure between
        // the two calls never loses the record, and a repeat finds the new one and only removes the old one.
        if (!zone.Value.Any(record => GoDaddyDnsRecords.Satisfies(record, context.Updated)))
        {
            var added = await _api.AddRecordsAsync(zone.Connection, zone.Name, [context.Updated], ct);
            if (added.Failure is not null)
            {
                return Answer(added);
            }
        }

        return Answer(await RemoveAsync(zone, context.Current, ct));
    }

    /// <summary>Removes a record, unless it is already gone.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> for a record that is gone, <c>NotFound</c> or a refusal.
    /// </returns>
    public async Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        if (!GoDaddyDnsRecords.IsSupported(context.Record.Type) || !GoDaddyHostName.IsRecordName(context.Record.Host))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.DnsRecordInvalid);
        }

        if (!zone.Value.Any(held => GoDaddyDnsRecords.Same(held, context.Record)))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return Answer(await RemoveAsync(zone, context.Record, ct));
    }

    /// <summary>
    /// Removes one record from its set: the whole set when it is the only one, otherwise the set without it.
    /// </summary>
    /// <param name="zone">The zone as it was read.</param>
    /// <param name="record">The record to remove, which the zone holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    private async Task<GoDaddyReply> RemoveAsync(
        GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>> zone,
        RegistrarDnsRecord record,
        CancellationToken ct)
    {
        var remaining = GoDaddyDnsRecords.Without(GoDaddyDnsRecords.SetOf(zone.Value, record), record);
        return remaining.Count == 0
            ? await _api.DeleteRecordsAsync(zone.Connection, zone.Name, record, ct)
            : await _api.ReplaceRecordsAsync(zone.Connection, zone.Name, record, remaining, ct);
    }

    /// <summary>Answers a change from the reply of GoDaddy.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns><c>Succeeded</c> or the refusal.</returns>
    private static OperationResult<RegistrarRefusalReason> Answer(GoDaddyReply reply)
    {
        return reply.Failure is { } failure
            ? GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.DnsRecordInvalid)
            : OperationResult<RegistrarRefusalReason>.Done();
    }
}
