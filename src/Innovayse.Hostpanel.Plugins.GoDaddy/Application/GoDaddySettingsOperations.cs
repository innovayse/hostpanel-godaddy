using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The operations that change or read the settings of a domain the account holds: nameservers, the switches, the
/// authorization code and the contact. Each one reads the domain first, so a state that is already as wanted is
/// answered as already applied and nothing is sent.
/// </summary>
internal sealed class GoDaddySettingsOperations
{
    /// <summary>The calls to GoDaddy.</summary>
    private readonly IGoDaddyApi _api;

    /// <summary>Reads what the account holds before an operation changes it.</summary>
    private readonly GoDaddyDomainLoader _loader;

    /// <summary>The clock that stamps the consent of a privacy purchase.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="GoDaddySettingsOperations"/> class.</summary>
    /// <param name="api">The calls to GoDaddy.</param>
    /// <param name="loader">Reads what the account holds before an operation changes it.</param>
    /// <param name="time">The clock that stamps the consent of a privacy purchase.</param>
    public GoDaddySettingsOperations(IGoDaddyApi api, GoDaddyDomainLoader loader, TimeProvider time)
    {
        _api = api;
        _loader = loader;
        _time = time;
    }

    /// <summary>Unlocks a domain so that it can leave; its authorization code is then read separately.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> for a domain that is not locked, <c>NotFound</c> or a refusal.
    /// </returns>
    public async Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } loadFailure)
        {
            return GoDaddyOutcomes.ActionFailure(loadFailure, RegistrarRefusalReason.Other);
        }

        if (!loaded.Value.Locked)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return await ChangeAsync(loaded, GoDaddyDomainChange.Lock(false), RegistrarRefusalReason.Other, ct);
    }

    /// <summary>Reads the authorization code of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The code, <c>NotFound</c>, or a refusal when GoDaddy shows no code for the domain.</returns>
    public async Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } failure)
        {
            return GoDaddyOutcomes.ValueFailure<RegistrarEppCode>(failure, RegistrarRefusalReason.Other);
        }

        return loaded.Value.AuthCode is { } code
            ? ValueResult<RegistrarEppCode, RegistrarRefusalReason>.Done(new RegistrarEppCode(code))
            : ValueResult<RegistrarEppCode, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.TransferNotAllowed);
    }

    /// <summary>Replaces the nameservers of a domain.</summary>
    /// <param name="context">The account, the domain and the complete list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c> for the same servers, <c>NotFound</c> or a refusal.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        if (GoDaddyHostName.NormalizeServers(context.Nameservers) is not { Count: > 0 } wanted)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.NameserverInvalid);
        }

        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.NameserverInvalid);
        }

        if (GoDaddyHostName.SameServers(loaded.Value.Nameservers, wanted))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return await ChangeAsync(
            loaded,
            GoDaddyDomainChange.Servers(wanted),
            RegistrarRefusalReason.NameserverInvalid,
            ct);
    }

    /// <summary>Switches the automatic renewal of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> for a domain already in the state, <c>NotFound</c> or a refusal.
    /// </returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.Other);
        }

        if (loaded.Value.AutoRenew == context.Enabled)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return await ChangeAsync(
            loaded,
            GoDaddyDomainChange.Renewal(context.Enabled),
            RegistrarRefusalReason.Other,
            ct);
    }

    /// <summary>Switches the registrar lock of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> for a domain already in the state, <c>NotFound</c> or a refusal.
    /// </returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.Other);
        }

        if (loaded.Value.Locked == context.Enabled)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return await ChangeAsync(loaded, GoDaddyDomainChange.Lock(context.Enabled), RegistrarRefusalReason.Other, ct);
    }

    /// <summary>Switches WHOIS privacy of a domain. Switching it on buys it, with the agreements accepted.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> for a domain already in the state, <c>NotFound</c> or a refusal.
    /// </returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.Other);
        }

        if (loaded.Value.Privacy == context.Enabled)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = context.Enabled
            ? await PurchasePrivacyAsync(loaded, ct)
            : await _api.CancelPrivacyAsync(loaded.Connection, loaded.Name, ct);
        return Answer(reply, RegistrarRefusalReason.Other);
    }

    /// <summary>Reads the registrant contact of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The contact, <c>NotFound</c> when there is no domain or no contact, or a refusal.</returns>
    public async Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } failure)
        {
            return GoDaddyOutcomes.ValueFailure<RegistrarContact>(failure, RegistrarRefusalReason.Other);
        }

        return loaded.Value.Registrant is { } contact
            ? ValueResult<RegistrarContact, RegistrarRefusalReason>.Done(contact)
            : ValueResult<RegistrarContact, RegistrarRefusalReason>.NotFound();
    }

    /// <summary>Replaces the contacts of a domain with one contact in every role, as at registration.</summary>
    /// <param name="context">The account, the domain and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> when the registrant already is this contact, <c>NotFound</c> or a
    /// refusal of GoDaddy.
    /// </returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        if (!GoDaddyContacts.IsComplete(context.Contact))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } failure)
        {
            return GoDaddyOutcomes.ActionFailure(failure, RegistrarRefusalReason.ContactInvalid);
        }

        var wanted = GoDaddyContacts.Normalize(context.Contact);
        if (loaded.Value.Registrant is { } held && GoDaddyContacts.Normalize(held) == wanted)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = await _api.ChangeContactsAsync(loaded.Connection, loaded.Name, wanted, ct);
        return Answer(reply, RegistrarRefusalReason.ContactInvalid);
    }

    /// <summary>Sends a change of the domain's settings and answers it.</summary>
    /// <param name="loaded">The domain as it was read.</param>
    /// <param name="change">The change.</param>
    /// <param name="whenInvalid">What a rejected request body means for the operation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c> or the refusal.</returns>
    private async Task<OperationResult<RegistrarRefusalReason>> ChangeAsync(
        GoDaddyLoaded<GoDaddyDomainInfo> loaded,
        GoDaddyDomainChange change,
        RegistrarRefusalReason whenInvalid,
        CancellationToken ct)
    {
        var reply = await _api.ChangeDomainAsync(loaded.Connection, loaded.Name, change, ct);
        return Answer(reply, whenInvalid);
    }

    /// <summary>Buys WHOIS privacy for a domain, with the agreements GoDaddy lists for it accepted.</summary>
    /// <param name="loaded">The domain as it was read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal; without a consent address it is refused and sends nothing.</returns>
    private async Task<GoDaddyReply> PurchasePrivacyAsync(GoDaddyLoaded<GoDaddyDomainInfo> loaded, CancellationToken ct)
    {
        if (loaded.Connection.ConsentAddress is not { } agreedBy)
        {
            return GoDaddyReply.Refused(GoDaddyFailure.ConsentAddressMissing);
        }

        var agreements = await _api.GetAgreementKeysAsync(loaded.Connection, loaded.Name.Tld, true, false, ct);
        if (agreements.Failure is { } failure)
        {
            return GoDaddyReply.Refused(failure);
        }

        var consent = new GoDaddyConsent(_time.GetUtcNow(), agreedBy, agreements.Value);
        return await _api.PurchasePrivacyAsync(loaded.Connection, loaded.Name, consent, ct);
    }

    /// <summary>Answers a change from the reply of GoDaddy.</summary>
    /// <param name="reply">The reply.</param>
    /// <param name="whenInvalid">What a rejected request body means for the operation.</param>
    /// <returns><c>Succeeded</c> or the refusal.</returns>
    private static OperationResult<RegistrarRefusalReason> Answer(
        GoDaddyReply reply,
        RegistrarRefusalReason whenInvalid)
    {
        return reply.Failure is { } failure
            ? GoDaddyOutcomes.ActionFailure(failure, whenInvalid)
            : OperationResult<RegistrarRefusalReason>.Done();
    }
}
