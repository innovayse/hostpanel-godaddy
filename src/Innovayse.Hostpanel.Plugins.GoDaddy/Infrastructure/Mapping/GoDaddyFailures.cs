using System.Net;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

/// <summary>
/// The one place that turns a refused call into a <see cref="GoDaddyFailure"/>. It reads the HTTP status and the
/// structured error code and field paths only, never a message, and it compares each with an exact ordinal match. Only
/// the statuses the Domains API documents for a refusal (400, 401, 403, 404, 409 and 422) and the four codes the
/// published error guide names (<c>DOMAIN_NOT_AVAILABLE</c>, <c>NO_PAYMENT_PROFILE</c>, <c>BILLING_DECLINED</c> and
/// <c>INVALID_BODY</c>) are classified; anything else is not a refusal the plugin can act on and is left unclassified.
/// The published file documents a 409 for a transfer in and a renewal but not for a registration, so reading a 409 on
/// a registration as a taken name is an assumption, listed in the README for the sandbox.
/// </summary>
internal static class GoDaddyFailures
{
    /// <summary>The code of a domain that someone else registered first; named in the error guide.</summary>
    public const string DomainNotAvailableCode = "DOMAIN_NOT_AVAILABLE";

    /// <summary>The code of an account without a billing method on file; named in the error guide.</summary>
    public const string NoPaymentProfileCode = "NO_PAYMENT_PROFILE";

    /// <summary>The code of a payment method that was declined; named in the error guide.</summary>
    public const string BillingDeclinedCode = "BILLING_DECLINED";

    /// <summary>The code of a request body that failed validation; shown in the error guide.</summary>
    public const string InvalidBodyCode = "INVALID_BODY";

    /// <summary>The start of the path of every contact field.</summary>
    private const string ContactPath = "contact";

    /// <summary>Decides why GoDaddy refused a call.</summary>
    /// <param name="error">
    /// The parts of the answer the plugin may act on. 429 and 5xx never get here: they throw.
    /// </param>
    /// <param name="absenceIsKnown">
    /// Whether a 404 of this call means that the account does not hold the domain the call is about. The error guide
    /// names no code for a 404, so the status alone says it, and only for a read of one domain.
    /// </param>
    /// <returns>
    /// The failure, or null when the answer is not one the plugin can act on: a status the API does not document for a
    /// refusal (a payment required answer or a redirect, for instance), a 404 of a call that does not read a domain, or
    /// a 400 or 422 with a code the error guide does not name.
    /// </returns>
    public static GoDaddyFailure? Classify(GoDaddyError error, bool absenceIsKnown)
    {
        switch (error.Status)
        {
            case HttpStatusCode.Unauthorized:
                return GoDaddyFailure.AccessDenied;
            case HttpStatusCode.Forbidden:
                return IsFundingCode(error.Code) ? GoDaddyFailure.InsufficientFunds : GoDaddyFailure.AccessDenied;
            case HttpStatusCode.NotFound:
                return absenceIsKnown ? GoDaddyFailure.NotFound : null;
            case HttpStatusCode.Conflict:
                return ClassifyRefusal(error) ?? GoDaddyFailure.StateConflict;
            case HttpStatusCode.BadRequest:
            case HttpStatusCode.UnprocessableEntity:
                return ClassifyRefusal(error);
            default:
                return null;
        }
    }

    /// <summary>Tells whether a code says that the account cannot pay.</summary>
    /// <param name="code">The error code, or null.</param>
    /// <returns>True for a missing billing method and for a declined one.</returns>
    private static bool IsFundingCode(string? code)
    {
        return code is NoPaymentProfileCode or BillingDeclinedCode;
    }

    /// <summary>Decides why GoDaddy refused a request it understood but would not carry out.</summary>
    /// <param name="error">The answer.</param>
    /// <returns>
    /// The failure, or null when the code is not one the error guide names. A rejected body whose field paths start
    /// with <c>contact</c> is a contact failure; any other rejected body is an invalid request.
    /// </returns>
    private static GoDaddyFailure? ClassifyRefusal(GoDaddyError error)
    {
        if (IsFundingCode(error.Code))
        {
            return GoDaddyFailure.InsufficientFunds;
        }

        if (error.Code == DomainNotAvailableCode)
        {
            return GoDaddyFailure.DomainUnavailable;
        }

        if (error.Code != InvalidBodyCode)
        {
            return null;
        }

        return error.FieldPaths.Any(path => path.StartsWith(ContactPath, StringComparison.Ordinal))
            ? GoDaddyFailure.ContactInvalid
            : GoDaddyFailure.InvalidRequest;
    }
}
