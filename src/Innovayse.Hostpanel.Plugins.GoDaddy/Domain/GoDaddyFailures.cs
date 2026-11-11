using System.Net;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// The one place that turns a refused call into a <see cref="GoDaddyFailure"/>. It reads the HTTP status and the
/// structured error code and field paths only, never a message, and it compares each with an exact ordinal match.
/// </summary>
internal static class GoDaddyFailures
{
    /// <summary>The code of the answer to a domain the account does not hold.</summary>
    public const string NotFoundCode = "NOT_FOUND";

    /// <summary>The code of a purchase for a name that cannot be registered.</summary>
    public const string UnavailableDomainCode = "UNAVAILABLE_DOMAIN";

    /// <summary>The code of a purchase for a name that is already ordered or registered.</summary>
    public const string DuplicateDomainCode = "DUPLICATE_DOMAIN";

    /// <summary>The code of a purchase under a top level domain GoDaddy does not sell.</summary>
    public const string UnavailableTldCode = "UNAVAILABLE_TLD";

    /// <summary>The code of a request body that failed validation.</summary>
    public const string InvalidBodyCode = "INVALID_BODY";

    /// <summary>The start of the path of every contact field.</summary>
    private const string ContactPath = "contact";

    /// <summary>The path of the nameservers.</summary>
    private const string NameserversPath = "nameServers";

    /// <summary>The path of the authorization code.</summary>
    private const string AuthCodePath = "authCode";

    /// <summary>The first status of the client errors.</summary>
    private const int FirstClientError = 400;

    /// <summary>The first status after the client errors.</summary>
    private const int FirstServerError = 500;

    /// <summary>Decides why GoDaddy refused a call.</summary>
    /// <param name="error">
    /// The parts of the answer the plugin may act on. 429 and 5xx never get here: they throw.
    /// </param>
    /// <returns>
    /// The failure, or null when the answer is not one GoDaddy's API gives: a status outside the client errors, or
    /// a 404 that does not carry the not-found code, which a proxy or a wrong address would produce.
    /// </returns>
    public static GoDaddyFailure? Classify(GoDaddyError error)
    {
        var status = (int)error.Status;
        if (status < FirstClientError || status >= FirstServerError)
        {
            return null;
        }

        switch (error.Status)
        {
            case HttpStatusCode.Unauthorized:
            case HttpStatusCode.Forbidden:
                return GoDaddyFailure.AccessDenied;
            case HttpStatusCode.PaymentRequired:
                return GoDaddyFailure.InsufficientFunds;
            case HttpStatusCode.NotFound:
                return error.Code == NotFoundCode ? GoDaddyFailure.NotFound : null;
            default:
                return ClassifyRefusal(error);
        }
    }

    /// <summary>Decides why GoDaddy refused a request it understood but would not carry out.</summary>
    /// <param name="error">The answer.</param>
    /// <returns>The failure.</returns>
    private static GoDaddyFailure ClassifyRefusal(GoDaddyError error)
    {
        if (error.Code == UnavailableDomainCode || error.Code == DuplicateDomainCode)
        {
            return GoDaddyFailure.DomainUnavailable;
        }

        if (error.Code == UnavailableTldCode)
        {
            return GoDaddyFailure.TldNotSupported;
        }

        foreach (var path in error.FieldPaths)
        {
            if (path.StartsWith(ContactPath, StringComparison.Ordinal))
            {
                return GoDaddyFailure.ContactInvalid;
            }

            if (path.StartsWith(NameserversPath, StringComparison.Ordinal))
            {
                return GoDaddyFailure.NameserverInvalid;
            }

            if (path.StartsWith(AuthCodePath, StringComparison.Ordinal))
            {
                return GoDaddyFailure.EppCodeInvalid;
            }
        }

        return error.Code == InvalidBodyCode ? GoDaddyFailure.InvalidRequest : GoDaddyFailure.Other;
    }
}
