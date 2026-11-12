using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>The calls that change something: the method, the address and the body each one sends.</summary>
public sealed class GoDaddyApiClientChangeTests
{
    /// <summary>The consent every purchase test sends.</summary>
    private static readonly GoDaddyConsent Consent = new(GoDaddyHarness.Now, "203.0.113.10", ["DNRA", "DNPA"]);

    /// <summary>
    /// A registration is posted with the consent, the same contact in all four roles and the options.
    /// </summary>
    [Fact]
    public async Task PurchaseAsync_Registration_SendsConsentContactsAndOptions()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{\"orderId\":5}");
        var servers = new[] { "ns1.example.net", "ns2.example.net" };
        var purchase = new GoDaddyPurchase(rig.Domain, 2, true, true, servers, FakeContacts.Host(), Consent);

        var reply = await rig.Client.PurchaseAsync(rig.Connection, purchase, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v1/domains/purchase", request.PathAndQuery);
        Assert.Null(reply.Failure);
        var body = JsonNode.Parse(request.Body);
        Assert.Equal("example.com", (string?)body?["domain"]);
        Assert.Equal(2, (int?)body?["period"]);
        Assert.True((bool?)body?["privacy"]);
        Assert.True((bool?)body?["renewAuto"]);
        Assert.Equal("2026-11-12T10:00:00Z", (string?)body?["consent"]?["agreedAt"]);
        Assert.Equal("203.0.113.10", (string?)body?["consent"]?["agreedBy"]);
        var keys = body?["consent"]?["agreementKeys"]?.AsArray().Select(key => key?.ToString() ?? string.Empty);
        Assert.Equal(new[] { "DNRA", "DNPA" }, keys);
        var sent = body?["nameServers"]?.AsArray().Select(server => server?.ToString() ?? string.Empty);
        Assert.Equal(servers, sent);
        foreach (var role in new[] { "contactAdmin", "contactBilling", "contactRegistrant", "contactTech" })
        {
            Assert.Equal("Jane", (string?)body?[role]?["nameFirst"]);
            Assert.Equal("jane.doe@example.test", (string?)body?[role]?["email"]);
            Assert.Equal("US", (string?)body?[role]?["addressMailing"]?["country"]);
            Assert.Equal("1 Example Street", (string?)body?[role]?["addressMailing"]?["address1"]);
        }
    }

    /// <summary>A registration without nameservers leaves the member out, so GoDaddy keeps its own.</summary>
    [Fact]
    public async Task PurchaseAsync_NoNameservers_LeavesTheMemberOut()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{\"orderId\":5}");
        var purchase = new GoDaddyPurchase(rig.Domain, 1, false, false, [], FakeContacts.Host(), Consent);

        await rig.Client.PurchaseAsync(rig.Connection, purchase, CancellationToken.None);

        var body = JsonNode.Parse(rig.OnlyRequest().Body)?.AsObject();
        Assert.NotNull(body);
        Assert.False(body.ContainsKey("nameServers"));
    }

    /// <summary>A purchase answered with success but without an order is not confirmed, so the call throws.</summary>
    [Fact]
    public async Task PurchaseAsync_SuccessWithoutAnOrder_ThrowsBecauseNothingIsConfirmed()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{}");
        var purchase = new GoDaddyPurchase(rig.Domain, 1, false, false, [], FakeContacts.Host(), Consent);

        var thrown = await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.PurchaseAsync(rig.Connection, purchase, CancellationToken.None));

        Assert.Contains(GoDaddyOperations.Purchase, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A renewal is posted with its period, and a transfer with the code, the privacy wish and a period of one year.
    /// </summary>
    [Fact]
    public async Task RenewAsync_AndTransferInAsync_SendTheirBodies()
    {
        var renew = ClientRig.Answering(HttpStatusCode.OK, "{\"orderId\":6}");
        await renew.Client.RenewAsync(renew.Connection, renew.Domain, 3, CancellationToken.None);
        var transfer = ClientRig.Answering(HttpStatusCode.OK, "{\"orderId\":7}");
        var moved = new GoDaddyTransfer(transfer.Domain, "AUTH-9", true, FakeContacts.Host(), Consent);
        await transfer.Client.TransferInAsync(transfer.Connection, moved, CancellationToken.None);

        Assert.Equal("/v1/domains/example.com/renew", renew.OnlyRequest().PathAndQuery);
        Assert.Equal("{\"period\":3}", renew.OnlyRequest().Body);
        Assert.Equal("/v1/domains/example.com/transfer", transfer.OnlyRequest().PathAndQuery);
        var body = JsonNode.Parse(transfer.OnlyRequest().Body);
        Assert.Equal("AUTH-9", (string?)body?["authCode"]);
        Assert.Equal(1, (int?)body?["period"]);
        Assert.True((bool?)body?["privacy"]);
        Assert.False((bool?)body?["renewAuto"]);
    }

    /// <summary>A change to one setting sends only that setting.</summary>
    [Fact]
    public async Task ChangeDomainAsync_OneSetting_SendsOnlyThatSetting()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NoContent, string.Empty);

        await rig.Client.ChangeDomainAsync(
            rig.Connection,
            rig.Domain,
            GoDaddyDomainChange.Lock(false),
            CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/v1/domains/example.com", request.PathAndQuery);
        Assert.Equal("{\"locked\":false}", request.Body);
    }

    /// <summary>The nameservers and the automatic renewal are sent in their own members.</summary>
    [Fact]
    public async Task ChangeDomainAsync_NameserversAndRenewal_UseTheirOwnMembers()
    {
        var servers = ClientRig.Answering(HttpStatusCode.NoContent, string.Empty);
        await servers.Client.ChangeDomainAsync(
            servers.Connection,
            servers.Domain,
            GoDaddyDomainChange.Servers(["ns1.example.net", "ns2.example.net"]),
            CancellationToken.None);
        var renewal = ClientRig.Answering(HttpStatusCode.NoContent, string.Empty);
        await renewal.Client.ChangeDomainAsync(
            renewal.Connection,
            renewal.Domain,
            GoDaddyDomainChange.Renewal(true),
            CancellationToken.None);

        Assert.Equal("{\"nameServers\":[\"ns1.example.net\",\"ns2.example.net\"]}", servers.OnlyRequest().Body);
        Assert.Equal("{\"renewAuto\":true}", renewal.OnlyRequest().Body);
    }

    /// <summary>The contacts are patched with the same contact in all four roles.</summary>
    [Fact]
    public async Task ChangeContactsAsync_Contact_IsSentInAllFourRoles()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NoContent, string.Empty);

        await rig.Client.ChangeContactsAsync(rig.Connection, rig.Domain, FakeContacts.Host(), CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/v1/domains/example.com/contacts", request.PathAndQuery);
        var body = JsonNode.Parse(request.Body)?.AsObject();
        Assert.NotNull(body);
        Assert.Equal(4, body.Count);
        Assert.All(body, role => Assert.Equal("Doe", (string?)role.Value?["nameLast"]));
    }

    /// <summary>Privacy is bought with the consent and cancelled with a delete.</summary>
    [Fact]
    public async Task PurchasePrivacyAsync_AndCancelPrivacyAsync_UseTheirAddresses()
    {
        var buy = ClientRig.Answering(HttpStatusCode.OK, "{\"orderId\":8}");
        await buy.Client.PurchasePrivacyAsync(buy.Connection, buy.Domain, Consent, CancellationToken.None);
        var cancel = ClientRig.Answering(HttpStatusCode.NoContent, string.Empty);
        await cancel.Client.CancelPrivacyAsync(cancel.Connection, cancel.Domain, CancellationToken.None);

        Assert.Equal(HttpMethod.Post, buy.OnlyRequest().Method);
        Assert.Equal("/v1/domains/example.com/privacy/purchase", buy.OnlyRequest().PathAndQuery);
        Assert.Equal("DNRA", (string?)JsonNode.Parse(buy.OnlyRequest().Body)?["consent"]?["agreementKeys"]?[0]);
        Assert.Equal(HttpMethod.Delete, cancel.OnlyRequest().Method);
        Assert.Equal("/v1/domains/example.com/privacy", cancel.OnlyRequest().PathAndQuery);
    }

    /// <summary>A privacy purchase spends money, so it counts only when GoDaddy answers with an order.</summary>
    [Fact]
    public async Task PurchasePrivacyAsync_SuccessWithoutAnOrder_ThrowsBecauseNothingIsConfirmed()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{}");

        var thrown = await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.PurchasePrivacyAsync(rig.Connection, rig.Domain, Consent, CancellationToken.None));

        Assert.Contains(GoDaddyOperations.PurchasePrivacy, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>Records are added with a patch, as a list of records with their type and name.</summary>
    [Fact]
    public async Task AddRecordsAsync_Record_IsPatchedWithTypeAndName()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{}");
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 600, null);

        await rig.Client.AddRecordsAsync(rig.Connection, rig.Domain, [record], CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/v1/domains/example.com/records", request.PathAndQuery);
        Assert.Equal("[{\"type\":\"A\",\"name\":\"www\",\"data\":\"192.0.2.1\",\"ttl\":600}]", request.Body);
    }

    /// <summary>
    /// A set is replaced with a put to its type and name, and the apex sign is escaped in the address.
    /// </summary>
    [Fact]
    public async Task ReplaceRecordsAsync_Set_IsPutToItsTypeAndName()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{}");
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.net", 0, 10);

        await rig.Client.ReplaceRecordsAsync(rig.Connection, rig.Domain, mail, [mail], CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("/v1/domains/example.com/records/MX/%40", request.PathAndQuery);
        Assert.Equal("[{\"data\":\"mail.example.net\",\"priority\":10}]", request.Body);
    }

    /// <summary>A set is removed with a delete to its type and name.</summary>
    [Fact]
    public async Task DeleteRecordsAsync_Set_IsDeletedByItsTypeAndName()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NoContent, string.Empty);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "_dmarc", "v=DMARC1", 600, null);

        await rig.Client.DeleteRecordsAsync(rig.Connection, rig.Domain, record, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal("/v1/domains/example.com/records/TXT/_dmarc", request.PathAndQuery);
        Assert.Equal(string.Empty, request.Body);
    }

    /// <summary>A record of a type the plugin cannot write is never put into an address.</summary>
    [Fact]
    public async Task ReplaceRecordsAsync_ServiceRecord_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{}");
        var service = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Srv, "_sip", "sip.example.net", 600, 1);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => rig.Client.ReplaceRecordsAsync(
                rig.Connection,
                rig.Domain,
                service,
                [service],
                CancellationToken.None));

        Assert.Empty(rig.Handler.Requests);
    }
}
