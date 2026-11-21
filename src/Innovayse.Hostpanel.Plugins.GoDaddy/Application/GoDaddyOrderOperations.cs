using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The operations that sell a domain: availability, registration, transfer in, renewal, and the check on an order that
/// is still being worked on. Every one reads what the account holds first, so a repeat after a lost answer never buys
/// the same thing twice.
/// </summary>
internal sealed class GoDaddyOrderOperations
{
    /// <summary>The calls to GoDaddy.</summary>
    private readonly IGoDaddyApi _api;

    /// <summary>Reads what the account holds before an operation changes it.</summary>
    private readonly GoDaddyDomainLoader _loader;

    /// <summary>The clock that stamps the consent while the host sends no agreement of the buyer.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyOrderOperations"/> class.</summary>
    /// <param name="api">The calls to GoDaddy.</param>
    /// <param name="loader">Reads what the account holds before an operation changes it.</param>
    /// <param name="time">The clock that stamps the consent while the host sends no agreement of the buyer.</param>
    public GoDaddyOrderOperations(IGoDaddyApi api, GoDaddyDomainLoader loader, TimeProvider time)
    {
        _api = api;
        _loader = loader;
        _time = time;
    }

    /// <summary>Checks whether a domain name can be registered now.</summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The availability, or a refusal; a name that cannot be a domain is not available to register.</returns>
    public async Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        if (GoDaddyConnection.TryCreate(context.Connection) is not { } connection)
        {
            return GoDaddyOutcomes.Denied<RegistrarAvailability>();
        }

        if (GoDaddyDomainName.TryParse(context.DomainName) is not { } domain)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.DomainUnavailable);
        }

        var reply = await _api.CheckAvailabilityAsync(connection, domain, ct);
        return reply.Failure is { } failure
            ? GoDaddyOutcomes.Refused<RegistrarAvailability>(failure, RegistrarRefusalReason.Other)
            : ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(reply.Value);
    }

    /// <summary>Registers a domain, unless the account already holds it.</summary>
    /// <param name="context">The account, the name, the period, the options and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, <c>AlreadyApplied</c> for a domain the account holds, or a refusal; a 409 is taken to mean that the
    /// name is taken (an assumption).
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        if (GoDaddyConnection.TryCreate(context.Connection) is not { } connection)
        {
            return GoDaddyOutcomes.Denied<RegistrarOrder>();
        }

        if (GoDaddyExtendedAttributes.CannotBeSent(context.ExtendedAttributes))
        {
            return Refused(RegistrarRefusalReason.TldNotSupported);
        }

        var witness = WitnessOf(connection, context.Agreement);
        if (witness.Failure is { } witnessFailure)
        {
            return GoDaddyOutcomes.Refused<RegistrarOrder>(witnessFailure, RegistrarRefusalReason.Other);
        }

        if (GoDaddyDomainName.TryParse(context.DomainName) is not { } domain)
        {
            return Refused(RegistrarRefusalReason.DomainUnavailable);
        }

        if (context.Years is < GoDaddyLimits.MinYears or > GoDaddyLimits.MaxYears)
        {
            return Refused(RegistrarRefusalReason.Other);
        }

        var contacts = GoDaddyRoleContacts.Of(context.Contact, context.RoleContacts);
        if (!contacts.IsComplete())
        {
            return Refused(RegistrarRefusalReason.ContactInvalid);
        }

        if (GoDaddyHostName.NormalizeServers(context.Nameservers) is not { } nameservers)
        {
            return Refused(RegistrarRefusalReason.NameserverInvalid);
        }

        if (await AnswerFromHeldAsync(connection, domain, ct) is { } held)
        {
            return held;
        }

        var agreements = await _api.GetAgreementKeysAsync(connection, domain.Tld, context.WhoisPrivacy, false, ct);
        if (agreements.Failure is { } agreementFailure)
        {
            return GoDaddyOutcomes.Refused<RegistrarOrder>(agreementFailure, RegistrarRefusalReason.Other);
        }

        var purchase = new GoDaddyPurchase(
            domain,
            context.Years,
            context.WhoisPrivacy,
            context.AutoRenew,
            nameservers,
            contacts,
            witness.Value.Keyed(agreements.Value));
        var reply = await _api.PurchaseAsync(connection, purchase, ct);
        return reply.Failure switch
        {
            null => Ordered(domain),
            GoDaddyFailure.StateConflict => Refused(RegistrarRefusalReason.DomainUnavailable),
            { } failure => GoDaddyOutcomes.Refused<RegistrarOrder>(failure, RegistrarRefusalReason.Other),
        };
    }

    /// <summary>Starts an incoming transfer, unless the account already holds the domain.</summary>
    /// <param name="context">The account, the name, the authorization code and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, <c>AlreadyApplied</c> for a transfer under way or done, or a refusal.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        if (GoDaddyConnection.TryCreate(context.Connection) is not { } connection)
        {
            return GoDaddyOutcomes.Denied<RegistrarOrder>();
        }

        if (GoDaddyExtendedAttributes.CannotBeSent(context.ExtendedAttributes))
        {
            return Refused(RegistrarRefusalReason.TldNotSupported);
        }

        var witness = WitnessOf(connection, context.Agreement);
        if (witness.Failure is { } witnessFailure)
        {
            return GoDaddyOutcomes.Refused<RegistrarOrder>(witnessFailure, RegistrarRefusalReason.Other);
        }

        if (GoDaddyDomainName.TryParse(context.DomainName) is not { } domain)
        {
            return Refused(RegistrarRefusalReason.DomainUnavailable);
        }

        if (context.Years is < GoDaddyLimits.MinYears or > GoDaddyLimits.MaxYears)
        {
            return Refused(RegistrarRefusalReason.Other);
        }

        if (string.IsNullOrWhiteSpace(context.EppCode))
        {
            return Refused(RegistrarRefusalReason.EppCodeInvalid);
        }

        var contacts = GoDaddyRoleContacts.Of(context.Contact, context.RoleContacts);
        if (!contacts.IsComplete())
        {
            return Refused(RegistrarRefusalReason.ContactInvalid);
        }

        if (await AnswerFromHeldAsync(connection, domain, ct) is { } held)
        {
            return held;
        }

        var agreements = await _api.GetAgreementKeysAsync(connection, domain.Tld, context.WhoisPrivacy, true, ct);
        if (agreements.Failure is { } agreementFailure)
        {
            return GoDaddyOutcomes.Refused<RegistrarOrder>(agreementFailure, RegistrarRefusalReason.Other);
        }

        var transfer = new GoDaddyTransfer(
            domain,
            context.EppCode.Trim(),
            context.Years,
            context.WhoisPrivacy,
            contacts,
            witness.Value.Keyed(agreements.Value));
        var reply = await _api.TransferInAsync(connection, transfer, ct);
        return reply.Failure switch
        {
            null => Ordered(domain),
            GoDaddyFailure.StateConflict => Refused(RegistrarRefusalReason.TransferNotAllowed),
            { } failure => GoDaddyOutcomes.Refused<RegistrarOrder>(failure, RegistrarRefusalReason.Other),
        };
    }

    /// <summary>Renews a domain, unless its expiry already shows the renewal.</summary>
    /// <param name="context">The account, the domain, the years and the expiry the host holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, <c>AlreadyApplied</c> when the expiry is already there, <c>NotFound</c> or a refusal.
    /// </returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The host holds an expiry but GoDaddy shows none for the domain, so whether the renewal was done is not known.
    /// </exception>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        if (context.Years is < GoDaddyLimits.MinYears or > GoDaddyLimits.MaxYears)
        {
            return Refused(RegistrarRefusalReason.Other);
        }

        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } loadFailure)
        {
            return GoDaddyOutcomes.ValueFailure<RegistrarOrder>(loadFailure, RegistrarRefusalReason.Other);
        }

        if (context.CurrentExpiresAt is { } held)
        {
            var expires = loaded.Value.ExpiresAt
                ?? throw new GoDaddyUnexpectedReplyException(GoDaddyOperations.GetDomain, "the domain shows no expiry");
            if (expires >= held.AddYears(context.Years))
            {
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                    new RegistrarOrder(loaded.Name.Name, expires, false));
            }
        }

        var reply = await _api.RenewAsync(loaded.Connection, loaded.Name, context.Years, ct);
        return reply.Failure is { } failure
            ? GoDaddyOutcomes.ValueFailure<RegistrarOrder>(failure, RegistrarRefusalReason.Other)
            : ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                new RegistrarOrder(loaded.Name.Name, null, false));
    }

    /// <summary>Asks whether a registration or a transfer GoDaddy accepted is now active.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, still polling while GoDaddy works; <c>NotFound</c> or a refusal.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadDomainAsync(context.Connection, context.Domain, ct);
        if (loaded.Failure is { } failure)
        {
            return GoDaddyOutcomes.ValueFailure<RegistrarOrder>(failure, RegistrarRefusalReason.Other);
        }

        return loaded.Value.Status == GoDaddyDomainStatus.Failed
            ? Refused(RegistrarRefusalReason.Other)
            : ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(OrderOf(loaded.Value));
    }

    /// <summary>Answers a purchase from what the account holds, when it holds the domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain about to be ordered.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the order of a domain the account holds, a refusal when it holds one that failed or
    /// the read was refused, and null when the account holds nothing under the name and the order may go on.
    /// </returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>?> AnswerFromHeldAsync(
        GoDaddyConnection connection,
        GoDaddyDomainName domain,
        CancellationToken ct)
    {
        var held = await _api.GetDomainAsync(connection, domain, ct);
        if (held.Failure is { } failure)
        {
            return failure == GoDaddyFailure.NotFound
                ? null
                : GoDaddyOutcomes.Refused<RegistrarOrder>(failure, RegistrarRefusalReason.Other);
        }

        return held.Value.Status == GoDaddyDomainStatus.Failed
            ? Refused(RegistrarRefusalReason.Other)
            : ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(OrderOf(held.Value));
    }

    /// <summary>Builds the order of a purchase GoDaddy accepted. Whether the domain is active is asked later.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The order, still polling, with the domain name as the reference.</returns>
    private static ValueResult<RegistrarOrder, RegistrarRefusalReason> Ordered(GoDaddyDomainName domain)
    {
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(new RegistrarOrder(domain.Name, null, true));
    }

    /// <summary>Builds the order of a domain the account holds.</summary>
    /// <param name="info">What the account holds.</param>
    /// <returns>The order, polling while the domain is not active; the domain name is the reference.</returns>
    private static RegistrarOrder OrderOf(GoDaddyDomainInfo info)
    {
        return new RegistrarOrder(info.Name.Name, info.ExpiresAt, info.Status != GoDaddyDomainStatus.Active);
    }

    /// <summary>
    /// Decides who accepted the agreements and when. The host sends the address of the buyer and the moment of the
    /// acceptance, and they are the record. While a host sends none, the address the operator saved is the fallback,
    /// stamped with the clock of the plugin; that fallback goes when every host sends the agreement.
    /// </summary>
    /// <param name="connection">The account, which holds the saved address.</param>
    /// <param name="agreement">The acceptance the host sent, or null when it sent none.</param>
    /// <returns>
    /// The witness, or a failure: an address of the buyer that is not a full IP address is never replaced by the saved
    /// one, and an account with neither is refused. Nothing is sent in either case.
    /// </returns>
    private GoDaddyReply<GoDaddyConsentWitness> WitnessOf(GoDaddyConnection connection, RegistrarAgreement? agreement)
    {
        if (agreement is not null)
        {
            return GoDaddyConsentAddress.TryParse(agreement.IpAddress) is { } buyer
                ? GoDaddyReply<GoDaddyConsentWitness>.Answered(new GoDaddyConsentWitness(agreement.AcceptedAt, buyer))
                : GoDaddyReply<GoDaddyConsentWitness>.Refused(GoDaddyFailure.ConsentAddressInvalid);
        }

        return connection.ConsentAddress is { } saved
            ? GoDaddyReply<GoDaddyConsentWitness>.Answered(new GoDaddyConsentWitness(_time.GetUtcNow(), saved))
            : GoDaddyReply<GoDaddyConsentWitness>.Refused(GoDaddyFailure.ConsentAddressMissing);
    }

    /// <summary>Builds a refusal.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<RegistrarOrder, RegistrarRefusalReason> Refused(RegistrarRefusalReason reason)
    {
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
    }
}
