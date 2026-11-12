using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The DNS operations of a domain whose zone GoDaddy hosts. GoDaddy edits a zone one set at a time, a set being every
/// record of one type and name, and gives no id to a single record. Each change therefore reads the set it touches
/// first (the documented read of one type and name), finds the record by type, name and value, and writes the set that
/// results, so a repeat finds the work done. Only listing the records reads the whole zone.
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

    /// <summary>Adds a record, unless its set already holds it.</summary>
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

        var set = await _loader.LoadRecordSetAsync(context.Connection, context.Domain, context.Record, ct);
        if (set.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.DnsRecordInvalid);
        }

        if (set.Value.Any(held => GoDaddyDnsRecords.Same(held, context.Record)))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = await _api.AddRecordsAsync(set.Connection, set.Name, [context.Record], ct);
        return Answer(reply);
    }

    /// <summary>Changes a record, unless its set already shows the change.</summary>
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

        var current = await _loader.LoadRecordSetAsync(context.Connection, context.Domain, context.Current, ct);
        if (current.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.DnsRecordInvalid);
        }

        var sameSet = GoDaddyDnsRecords.InSameSet(context.Current, context.Updated);
        var target = sameSet
            ? current
            : await _loader.LoadRecordSetAsync(context.Connection, context.Domain, context.Updated, ct);
        if (target.Failure is { } targetFailure)
        {
            return GoDaddyOutcomes.ActionFailure(targetFailure, RegistrarRefusalReason.DnsRecordInvalid);
        }

        var held = current.Value.FirstOrDefault(record => GoDaddyDnsRecords.Same(record, context.Current));
        if (held is null)
        {
            // The record is gone. When it already has the updated content an earlier attempt did the work.
            return target.Value.Any(record => GoDaddyDnsRecords.Satisfies(record, context.Updated))
                ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                : OperationResult<RegistrarRefusalReason>.NotFound();
        }

        if (GoDaddyDnsRecords.Satisfies(held, context.Updated))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        if (sameSet)
        {
            var rebuilt = GoDaddyDnsRecords.Replace(current.Value, context.Current, context.Updated);
            return Answer(
                await _api.ReplaceRecordsAsync(current.Connection, current.Name, context.Updated, rebuilt, ct));
        }

        // A record that changes its type or name moves between sets: the new one is added first, so a failure between
        // the two calls never loses the record, and a repeat finds the new one and only removes the old one.
        if (!target.Value.Any(record => GoDaddyDnsRecords.Satisfies(record, context.Updated)))
        {
            var added = await _api.AddRecordsAsync(target.Connection, target.Name, [context.Updated], ct);
            if (added.Failure is not null)
            {
                return Answer(added);
            }
        }

        return Answer(await RemoveAsync(current, context.Current, ct));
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

        var set = await _loader.LoadRecordSetAsync(context.Connection, context.Domain, context.Record, ct);
        if (set.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.DnsRecordInvalid);
        }

        if (!set.Value.Any(held => GoDaddyDnsRecords.Same(held, context.Record)))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return Answer(await RemoveAsync(set, context.Record, ct));
    }

    /// <summary>
    /// Removes one record from its set: the whole set when it is the only one, otherwise the set without it.
    /// </summary>
    /// <param name="set">The set as it was read.</param>
    /// <param name="record">The record to remove, which the set holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    private async Task<GoDaddyReply> RemoveAsync(
        GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>> set,
        RegistrarDnsRecord record,
        CancellationToken ct)
    {
        var remaining = GoDaddyDnsRecords.Without(set.Value, record);
        return remaining.Count == 0
            ? await _api.DeleteRecordsAsync(set.Connection, set.Name, record, ct)
            : await _api.ReplaceRecordsAsync(set.Connection, set.Name, record, remaining, ct);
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
