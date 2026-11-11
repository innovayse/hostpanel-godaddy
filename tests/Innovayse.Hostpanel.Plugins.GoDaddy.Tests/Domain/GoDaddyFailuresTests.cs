using System.Net;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>A refusal is decided from the HTTP status and the structured code only, with exact matches.</summary>
public sealed class GoDaddyFailuresTests
{
    /// <summary>Classifies an answer that names no field.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="code">The error code, or null.</param>
    /// <returns>The failure, or null.</returns>
    private static GoDaddyFailure? Classify(HttpStatusCode status, string? code)
    {
        return GoDaddyFailures.Classify(new GoDaddyError(status, code, []));
    }

    /// <summary>Classifies an answer that names fields.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="paths">The field paths.</param>
    /// <returns>The failure, or null.</returns>
    private static GoDaddyFailure? ClassifyFields(string? code, params string[] paths)
    {
        return GoDaddyFailures.Classify(new GoDaddyError(HttpStatusCode.UnprocessableEntity, code, paths));
    }

    /// <summary>A key pair that is unknown or not allowed is an access refusal by status alone.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public void Classify_UnauthorizedOrForbidden_IsAccessDeniedWithoutACode(HttpStatusCode status)
    {
        Assert.Equal(GoDaddyFailure.AccessDenied, Classify(status, null));
    }

    /// <summary>Payment required means the account cannot pay.</summary>
    [Fact]
    public void Classify_PaymentRequired_IsInsufficientFunds()
    {
        Assert.Equal(GoDaddyFailure.InsufficientFunds, Classify(HttpStatusCode.PaymentRequired, null));
    }

    /// <summary>
    /// Only a 404 that carries the not-found code is a missing domain; any other 404 is not GoDaddy's answer.
    /// </summary>
    [Fact]
    public void Classify_NotFound_NeedsTheCodeToBeAMissingDomain()
    {
        Assert.Equal(GoDaddyFailure.NotFound, Classify(HttpStatusCode.NotFound, "NOT_FOUND"));
        Assert.Null(Classify(HttpStatusCode.NotFound, null));
        Assert.Null(Classify(HttpStatusCode.NotFound, "SOMETHING_ELSE"));
    }

    /// <summary>The codes of a purchase that cannot be made map to their failures.</summary>
    [Fact]
    public void Classify_PurchaseCodes_MapToTheirFailures()
    {
        Assert.Equal(
            GoDaddyFailure.DomainUnavailable,
            Classify(HttpStatusCode.UnprocessableEntity, "UNAVAILABLE_DOMAIN"));
        Assert.Equal(GoDaddyFailure.DomainUnavailable, Classify(HttpStatusCode.Conflict, "DUPLICATE_DOMAIN"));
        Assert.Equal(GoDaddyFailure.TldNotSupported, Classify(HttpStatusCode.UnprocessableEntity, "UNAVAILABLE_TLD"));
    }

    /// <summary>The path of the field an invalid body names tells which part was rejected.</summary>
    [Fact]
    public void Classify_InvalidBodyFieldPath_NamesThePartThatWasRejected()
    {
        Assert.Equal(GoDaddyFailure.ContactInvalid, ClassifyFields("INVALID_BODY", "contactRegistrant.nameFirst"));
        Assert.Equal(GoDaddyFailure.ContactInvalid, ClassifyFields("INVALID_BODY", "contactTech.addressMailing.city"));
        Assert.Equal(GoDaddyFailure.NameserverInvalid, ClassifyFields("INVALID_BODY", "nameServers[1]"));
        Assert.Equal(GoDaddyFailure.EppCodeInvalid, ClassifyFields("INVALID_BODY", "authCode"));
    }

    /// <summary>A path is matched from its start, so a path that only contains a word does not count.</summary>
    [Fact]
    public void Classify_PathThatOnlyContainsAWord_IsNotMatched()
    {
        Assert.Equal(GoDaddyFailure.InvalidRequest, ClassifyFields("INVALID_BODY", "records[0].contactName"));
    }

    /// <summary>
    /// An invalid body with no usable field is a generic rejection; any other code is a generic refusal.
    /// </summary>
    [Fact]
    public void Classify_NoUsableField_IsGeneric()
    {
        Assert.Equal(GoDaddyFailure.InvalidRequest, ClassifyFields("INVALID_BODY"));
        Assert.Equal(GoDaddyFailure.Other, ClassifyFields("SOMETHING_ELSE"));
        Assert.Equal(GoDaddyFailure.Other, ClassifyFields(null));
    }

    /// <summary>
    /// A code is matched exactly: another case does not count, so text that merely resembles a code is no code.
    /// </summary>
    [Fact]
    public void Classify_CodeInAnotherCase_IsNotMatched()
    {
        Assert.Equal(GoDaddyFailure.Other, Classify(HttpStatusCode.UnprocessableEntity, "unavailable_domain"));
        Assert.Equal(GoDaddyFailure.Other, Classify(HttpStatusCode.UnprocessableEntity, "UNAVAILABLE_DOMAIN "));
    }

    /// <summary>A status that is not a client error is not an answer of the API, so it is not classified.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void Classify_StatusOutsideTheClientErrors_IsNull(HttpStatusCode status)
    {
        Assert.Null(Classify(status, "UNAVAILABLE_DOMAIN"));
    }
}
