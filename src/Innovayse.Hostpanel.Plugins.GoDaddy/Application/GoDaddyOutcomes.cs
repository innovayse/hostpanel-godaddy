using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The one place a failure of GoDaddy becomes an outcome of the SDK, so every operation answers the same way.
/// </summary>
internal static class GoDaddyOutcomes
{
    /// <summary>Gets the SDK's refusal reason for a failure.</summary>
    /// <param name="failure">The failure.</param>
    /// <param name="whenInvalid">
    /// What a rejected request body means for the operation that sent it, because GoDaddy's error does not always say.
    /// </param>
    /// <returns>
    /// The reason. A missing domain is not a refusal and is answered before this is asked, so it maps to the generic
    /// reason only as a last resort. A state that does not allow the operation, and a missing consent address, have no
    /// reason of their own in the contract, so they are the generic reason too.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="failure"/> is not a defined value.</exception>
    public static RegistrarRefusalReason ReasonOf(GoDaddyFailure failure, RegistrarRefusalReason whenInvalid)
    {
        return failure switch
        {
            GoDaddyFailure.DomainUnavailable => RegistrarRefusalReason.DomainUnavailable,
            GoDaddyFailure.TldNotSupported => RegistrarRefusalReason.TldNotSupported,
            GoDaddyFailure.ContactInvalid => RegistrarRefusalReason.ContactInvalid,
            GoDaddyFailure.NameserverInvalid => RegistrarRefusalReason.NameserverInvalid,
            GoDaddyFailure.EppCodeInvalid => RegistrarRefusalReason.EppCodeInvalid,
            GoDaddyFailure.InsufficientFunds => RegistrarRefusalReason.InsufficientFunds,
            GoDaddyFailure.AccessDenied => RegistrarRefusalReason.AccessDenied,
            GoDaddyFailure.InvalidRequest => whenInvalid,
            GoDaddyFailure.NotFound => RegistrarRefusalReason.Other,
            GoDaddyFailure.StateConflict => RegistrarRefusalReason.Other,
            GoDaddyFailure.ConsentAddressMissing => RegistrarRefusalReason.Other,
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Not a GoDaddy failure."),
        };
    }

    /// <summary>Answers a value operation that must never answer not found with a refusal.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <param name="failure">The failure.</param>
    /// <param name="whenInvalid">What a rejected request body means for the operation.</param>
    /// <returns>A refusal.</returns>
    public static ValueResult<T, RegistrarRefusalReason> Refused<T>(
        GoDaddyFailure failure,
        RegistrarRefusalReason whenInvalid)
        where T : class
    {
        return ValueResult<T, RegistrarRefusalReason>.Refused(ReasonOf(failure, whenInvalid));
    }

    /// <summary>Answers a value operation with what GoDaddy refused.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <param name="failure">The failure.</param>
    /// <param name="whenInvalid">What a rejected request body means for the operation.</param>
    /// <returns>Not found for a domain the account does not hold, otherwise a refusal.</returns>
    public static ValueResult<T, RegistrarRefusalReason> ValueFailure<T>(
        GoDaddyFailure failure,
        RegistrarRefusalReason whenInvalid)
        where T : class
    {
        return failure == GoDaddyFailure.NotFound
            ? ValueResult<T, RegistrarRefusalReason>.NotFound()
            : Refused<T>(failure, whenInvalid);
    }

    /// <summary>Answers a change with what GoDaddy refused.</summary>
    /// <param name="failure">The failure.</param>
    /// <param name="whenInvalid">What a rejected request body means for the operation.</param>
    /// <returns>Not found for a domain the account does not hold, otherwise a refusal.</returns>
    public static OperationResult<RegistrarRefusalReason> ActionFailure(
        GoDaddyFailure failure,
        RegistrarRefusalReason whenInvalid)
    {
        return failure == GoDaddyFailure.NotFound
            ? OperationResult<RegistrarRefusalReason>.NotFound()
            : OperationResult<RegistrarRefusalReason>.Refused(ReasonOf(failure, whenInvalid));
    }

    /// <summary>Answers a value operation of an account that is not configured.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <returns>A refusal for access.</returns>
    public static ValueResult<T, RegistrarRefusalReason> Denied<T>()
        where T : class
    {
        return ValueResult<T, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
    }
}
