using System.Net;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>How a refusal is told from an unknown result, and what a refusal leaves in the log.</summary>
public sealed class GoDaddyApiClientFailureTests
{
    /// <summary>The consent the purchases of these tests send.</summary>
    private static readonly GoDaddyConsent Consent = new(GoDaddyHarness.Now, "203.0.113.10", ["DNRA"]);

    /// <summary>Builds the purchase the failure tests send.</summary>
    /// <param name="rig">The rig that holds the domain.</param>
    /// <returns>The purchase.</returns>
    private static GoDaddyPurchase Purchase(ClientRig rig)
    {
        return new GoDaddyPurchase(rig.Domain, 1, false, false, [], FakeContacts.Host(), Consent);
    }

    /// <summary>A missing domain is a failure of the reply and is not logged: it is an expected answer.</summary>
    [Fact]
    public async Task GetDomainAsync_NotFoundWithItsCode_IsNotFoundAndNotLogged()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.NotFound,
            "{\"code\":\"NOT_FOUND\",\"message\":\"No such domain.\"}");

        var reply = await rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(GoDaddyFailure.NotFound, reply.Failure);
        Assert.Empty(rig.Logger.Entries);
    }

    /// <summary>
    /// A 404 without the code is not GoDaddy's answer, so the call throws instead of reporting a missing domain.
    /// </summary>
    [Fact]
    public async Task GetDomainAsync_NotFoundWithoutItsCode_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, "<html>Not Found</html>");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None));
    }

    /// <summary>A redirect is not an answer of the API, so the call throws.</summary>
    [Fact]
    public async Task GetDomainAsync_Redirect_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Found, string.Empty);

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None));
    }

    /// <summary>A refused key pair is an access failure by status alone, whatever the body says.</summary>
    [Fact]
    public async Task GetDomainAsync_Unauthorized_IsAccessDenied()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Unauthorized, "not json at all");

        var reply = await rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(GoDaddyFailure.AccessDenied, reply.Failure);
    }

    /// <summary>
    /// A refused purchase is logged with the operation, the status and the code, and with nothing else.
    /// </summary>
    [Fact]
    public async Task PurchaseAsync_Refusal_LogsOnlyTheOperationTheStatusAndTheCode()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"UNAVAILABLE_DOMAIN\",\"message\":\"example.com is taken for jane.doe@example.test\"}");

        var reply = await rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None);

        Assert.Equal(GoDaddyFailure.DomainUnavailable, reply.Failure);
        var line = Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning));
        Assert.Contains("Purchase", line, StringComparison.Ordinal);
        Assert.Contains("422", line, StringComparison.Ordinal);
        Assert.Contains("UNAVAILABLE_DOMAIN", line, StringComparison.Ordinal);
        Assert.DoesNotContain("example.com", line, StringComparison.Ordinal);
        Assert.DoesNotContain("jane.doe", line, StringComparison.Ordinal);
        Assert.DoesNotContain(GoDaddyHarness.Secret, line, StringComparison.Ordinal);
    }

    /// <summary>A sentence that echoes a code is not a code: the failure comes from the structured code only.</summary>
    [Fact]
    public async Task PurchaseAsync_CodeOnlyInTheMessage_IsAGenericRefusal()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"message\":\"UNAVAILABLE_DOMAIN: example.com\"}");

        var reply = await rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None);

        Assert.Equal(GoDaddyFailure.Other, reply.Failure);
        Assert.Contains("code none", Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning)), StringComparison.Ordinal);
    }

    /// <summary>A code of an unexpected shape is dropped and never reaches the log.</summary>
    [Fact]
    public async Task PurchaseAsync_CodeOfAnUnexpectedShape_IsDroppedFromTheLog()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"example.com is taken\"}");

        await rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None);

        var line = Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning));
        Assert.DoesNotContain("example.com", line, StringComparison.Ordinal);
        Assert.Contains("code none", line, StringComparison.Ordinal);
    }

    /// <summary>A rejected authorization code is named by the field path, and the code is never logged.</summary>
    [Fact]
    public async Task TransferInAsync_AuthCodeRejected_IsEppCodeInvalidAndTheCodeIsNotLogged()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"INVALID_BODY\",\"fields\":"
            + "[{\"code\":\"INVALID\",\"path\":\"authCode\",\"message\":\"AUTH-SECRET-1 is wrong\"}]}");
        var transfer = new GoDaddyTransfer(rig.Domain, "AUTH-SECRET-1", false, FakeContacts.Host(), Consent);

        var reply = await rig.Client.TransferInAsync(rig.Connection, transfer, CancellationToken.None);

        Assert.Equal(GoDaddyFailure.EppCodeInvalid, reply.Failure);
        Assert.All(
            rig.Logger.Entries,
            entry => Assert.DoesNotContain("AUTH-SECRET-1", entry.Message, StringComparison.Ordinal));
    }

    /// <summary>A rejected nameserver and a rejected contact are told apart by the path of the field.</summary>
    [Fact]
    public async Task ChangeAsync_RejectedFields_AreToldApartByTheirPaths()
    {
        var servers = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"INVALID_BODY\",\"fields\":[{\"path\":\"nameServers[0]\"}]}");
        var contact = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"INVALID_BODY\",\"fields\":[{\"path\":\"contactRegistrant.email\"}]}");

        var serversReply = await servers.Client.ChangeDomainAsync(
            servers.Connection,
            servers.Domain,
            GoDaddyDomainChange.Servers(["bad.example.net"]),
            CancellationToken.None);
        var contactReply = await contact.Client.ChangeContactsAsync(
            contact.Connection,
            contact.Domain,
            FakeContacts.Host(),
            CancellationToken.None);

        Assert.Equal(GoDaddyFailure.NameserverInvalid, serversReply.Failure);
        Assert.Equal(GoDaddyFailure.ContactInvalid, contactReply.Failure);
    }
}
