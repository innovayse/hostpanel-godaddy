using System.Net;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>
/// A refusal is decided from the HTTP status and the structured code only, with exact matches, and only for the
/// statuses and codes the documentation gives; anything else is not classified.
/// </summary>
public sealed class GoDaddyFailuresTests
{
    /// <summary>Classifies an answer that names no field, for a call that does not read one domain.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="code">The error code, or null.</param>
    /// <returns>The failure, or null.</returns>
    private static GoDaddyFailure? Classify(HttpStatusCode status, string? code)
    {
        return GoDaddyFailures.Classify(new GoDaddyError(status, code, []), false);
    }

    /// <summary>Classifies an answer that names fields.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="paths">The field paths.</param>
    /// <returns>The failure, or null.</returns>
    private static GoDaddyFailure? ClassifyFields(string? code, params string[] paths)
    {
        return GoDaddyFailures.Classify(new GoDaddyError(HttpStatusCode.UnprocessableEntity, code, paths), false);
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

    /// <summary>
    /// The two funding codes of the error guide mean the account cannot pay, on the status that carries them.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="code">The error code.</param>
    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, "NO_PAYMENT_PROFILE")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "BILLING_DECLINED")]
    [InlineData(HttpStatusCode.Forbidden, "NO_PAYMENT_PROFILE")]
    [InlineData(HttpStatusCode.Forbidden, "BILLING_DECLINED")]
    public void Classify_FundingCode_IsInsufficientFunds(HttpStatusCode status, string code)
    {
        Assert.Equal(GoDaddyFailure.InsufficientFunds, Classify(status, code));
    }

    /// <summary>
    /// Payment required is not a status the documentation gives for a purchase, so it is not a refusal the plugin can
    /// act on.
    /// </summary>
    [Fact]
    public void Classify_PaymentRequired_IsNotClassified()
    {
        Assert.Null(Classify(HttpStatusCode.PaymentRequired, null));
        Assert.Null(Classify(HttpStatusCode.PaymentRequired, "NO_PAYMENT_PROFILE"));
    }

    /// <summary>
    /// A 404 says the account does not hold the domain by its status alone, whatever code it carries, but only for a
    /// call that reads one domain.
    /// </summary>
    /// <param name="code">The error code, or null.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("SOMETHING_ELSE")]
    [InlineData("NOT_FOUND")]
    public void Classify_NotFound_IsAMissingDomainOnlyForAReadOfOneDomain(string? code)
    {
        var error = new GoDaddyError(HttpStatusCode.NotFound, code, []);

        Assert.Equal(GoDaddyFailure.NotFound, GoDaddyFailures.Classify(error, true));
        Assert.Null(GoDaddyFailures.Classify(error, false));
    }

    /// <summary>The one purchase code of the error guide, a name someone else registered, is a taken domain.</summary>
    [Fact]
    public void Classify_DomainNotAvailable_IsDomainUnavailable()
    {
        Assert.Equal(
            GoDaddyFailure.DomainUnavailable,
            Classify(HttpStatusCode.UnprocessableEntity, "DOMAIN_NOT_AVAILABLE"));
    }

    /// <summary>
    /// A code the error guide does not name is not a refusal the plugin can act on, even if an earlier API used it.
    /// </summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData("UNAVAILABLE_DOMAIN")]
    [InlineData("DUPLICATE_DOMAIN")]
    [InlineData("UNAVAILABLE_TLD")]
    public void Classify_CodeTheErrorGuideDoesNotName_IsNotClassified(string code)
    {
        Assert.Null(Classify(HttpStatusCode.UnprocessableEntity, code));
        Assert.Null(Classify(HttpStatusCode.BadRequest, code));
    }

    /// <summary>A conflict without a code the plugin knows says the state of the domain does not allow it.</summary>
    [Fact]
    public void Classify_ConflictWithoutAKnownCode_IsAStateConflict()
    {
        Assert.Equal(GoDaddyFailure.StateConflict, Classify(HttpStatusCode.Conflict, null));
        Assert.Equal(GoDaddyFailure.StateConflict, Classify(HttpStatusCode.Conflict, "SOMETHING_ELSE"));
    }

    /// <summary>The path of a contact field an invalid body names tells that a contact was rejected.</summary>
    [Fact]
    public void Classify_InvalidBodyContactPath_IsContactInvalid()
    {
        Assert.Equal(GoDaddyFailure.ContactInvalid, ClassifyFields("INVALID_BODY", "contactRegistrant.nameFirst"));
        Assert.Equal(GoDaddyFailure.ContactInvalid, ClassifyFields("INVALID_BODY", "contactTech.addressMailing.city"));
    }

    /// <summary>
    /// The nameserver and the authorization code paths are not documented, so a body that names them is a generic
    /// rejection, and a contact path without the documented code counts for nothing.
    /// </summary>
    [Fact]
    public void Classify_PathsTheDocsDoNotGive_AreAGenericRejectionOrNothing()
    {
        Assert.Equal(GoDaddyFailure.InvalidRequest, ClassifyFields("INVALID_BODY", "nameServers[1]"));
        Assert.Equal(GoDaddyFailure.InvalidRequest, ClassifyFields("INVALID_BODY", "authCode"));
        Assert.Null(ClassifyFields("SOMETHING_ELSE", "contactRegistrant.nameFirst"));
        Assert.Null(ClassifyFields(null, "contactRegistrant.nameFirst"));
    }

    /// <summary>A path is matched from its start, so a path that only contains a word does not count.</summary>
    [Fact]
    public void Classify_PathThatOnlyContainsAWord_IsNotMatched()
    {
        Assert.Equal(GoDaddyFailure.InvalidRequest, ClassifyFields("INVALID_BODY", "records[0].contactName"));
    }

    /// <summary>An invalid body with no usable field is a generic rejection.</summary>
    [Fact]
    public void Classify_InvalidBodyWithoutAUsableField_IsInvalidRequest()
    {
        Assert.Equal(GoDaddyFailure.InvalidRequest, ClassifyFields("INVALID_BODY"));
        Assert.Equal(GoDaddyFailure.InvalidRequest, Classify(HttpStatusCode.BadRequest, "INVALID_BODY"));
    }

    /// <summary>
    /// A 400 or 422 whose code the plugin does not know, or that has none, is not classified: the call must throw
    /// instead of reporting a refusal that was guessed at.
    /// </summary>
    [Fact]
    public void Classify_UnknownCodeOnARefusal_IsNotClassified()
    {
        Assert.Null(ClassifyFields("SOMETHING_ELSE"));
        Assert.Null(ClassifyFields(null));
        Assert.Null(Classify(HttpStatusCode.BadRequest, "SOMETHING_ELSE"));
    }

    /// <summary>
    /// A code is matched exactly: another case does not count, so text that merely resembles a code is no code.
    /// </summary>
    [Fact]
    public void Classify_CodeInAnotherCase_IsNotMatched()
    {
        Assert.Null(Classify(HttpStatusCode.UnprocessableEntity, "domain_not_available"));
        Assert.Null(Classify(HttpStatusCode.UnprocessableEntity, "DOMAIN_NOT_AVAILABLE "));
        Assert.Null(Classify(HttpStatusCode.UnprocessableEntity, "no_payment_profile"));
    }

    /// <summary>A status the documentation does not give for a refusal is not classified.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    [InlineData(HttpStatusCode.Gone)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void Classify_StatusTheApiDoesNotDocumentForARefusal_IsNull(HttpStatusCode status)
    {
        Assert.Null(Classify(status, "DOMAIN_NOT_AVAILABLE"));
    }
}
