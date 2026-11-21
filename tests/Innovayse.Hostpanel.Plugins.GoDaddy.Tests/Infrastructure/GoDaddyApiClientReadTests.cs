using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>The calls that read: the address and query each one builds, and how the answer is understood.</summary>
public sealed class GoDaddyApiClientReadTests
{
    /// <summary>The detail of a domain as GoDaddy writes it, with some members the plugin does not read.</summary>
    private const string DomainBody =
        "{\"domain\":\"example.com\",\"domainId\":7,\"status\":\"ACTIVE\",\"expires\":\"2027-03-04T05:06:07.000Z\","
        + "\"renewAuto\":true,\"privacy\":true,\"locked\":false,"
        + "\"nameServers\":[\"NS1.Example.net.\",\"ns2.example.net\"],"
        + "\"authCode\":\" AUTH-77 \",\"transferProtected\":false,"
        + "\"contactRegistrant\":{\"nameFirst\":\"Jane\",\"nameLast\":\"Doe\",\"email\":\"jane.doe@example.test\","
        + "\"phone\":\"+1.5550100\",\"addressMailing\":{\"address1\":\"1 Example Street\",\"city\":\"Example City\","
        + "\"state\":\"Example State\",\"postalCode\":\"12345\",\"country\":\"US\"}}}";

    /// <summary>The domain is read from its own address and every member the plugin uses is understood.</summary>
    [Fact]
    public async Task GetDomainAsync_Detail_IsReadFromItsAddressAndUnderstood()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, DomainBody);

        var reply = await rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/v1/domains/example.com", request.PathAndQuery);
        Assert.Null(reply.Failure);
        var info = reply.Value;
        Assert.Equal(GoDaddyDomainStatus.Active, info.Status);
        Assert.Equal(new DateTimeOffset(2027, 3, 4, 5, 6, 7, TimeSpan.Zero), info.ExpiresAt);
        Assert.True(info.AutoRenew);
        Assert.True(info.Privacy);
        Assert.False(info.Locked);
        Assert.Equal(new[] { "ns1.example.net", "ns2.example.net" }, info.Nameservers);
        Assert.Equal("AUTH-77", info.AuthCode);
        Assert.Equal("Jane", info.Registrant?.FirstName);
        Assert.Equal("US", info.Registrant?.Country);
        Assert.Null(info.Registrant?.Address2);
    }

    /// <summary>
    /// A flag, an expiry, a contact and a code that GoDaddy leaves out are off, unknown, absent and absent.
    /// </summary>
    [Fact]
    public async Task GetDomainAsync_MembersLeftOut_AreOffOrUnknown()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{\"status\":\"PENDING_SETUP\",\"expires\":\"soon\"}");

        var info = (await rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None)).Value;

        Assert.Equal(GoDaddyDomainStatus.Pending, info.Status);
        Assert.Null(info.ExpiresAt);
        Assert.False(info.AutoRenew);
        Assert.False(info.Privacy);
        Assert.False(info.Locked);
        Assert.Empty(info.Nameservers);
        Assert.Null(info.AuthCode);
        Assert.Null(info.Registrant);
    }

    /// <summary>An answer that is not JSON of the documented shape throws without repeating the body.</summary>
    [Fact]
    public async Task GetDomainAsync_BodyThatIsNotJson_ThrowsWithoutTheBody()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "<html>BODY-MARKER-4711</html>");

        var thrown = await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None));

        Assert.Contains(GoDaddyOperations.GetDomain, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("BODY-MARKER-4711", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The availability check asks for the full check and is available only when the answer is definitive.
    /// </summary>
    /// <param name="body">The answer.</param>
    /// <param name="expected">Whether the name is reported as available.</param>
    [Theory]
    [InlineData("{\"available\":true,\"definitive\":true}", true)]
    [InlineData("{\"available\":true,\"definitive\":false}", false)]
    [InlineData("{\"available\":true}", false)]
    [InlineData("{\"available\":false,\"definitive\":true}", false)]
    public async Task CheckAvailabilityAsync_Answer_IsAvailableOnlyWhenDefinitive(string body, bool expected)
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        var reply = await rig.Client.CheckAvailabilityAsync(rig.Connection, rig.Domain, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/v1/domains/available?domain=example.com&checkType=FULL", request.PathAndQuery);
        Assert.Equal(expected, reply.Value.IsAvailable);
    }

    /// <summary>
    /// The agreements are asked for the top level domain with the privacy and transfer flags, and blank keys are
    /// dropped from the list.
    /// </summary>
    [Fact]
    public async Task GetAgreementKeysAsync_Answer_ListsTheKeysThatArePresent()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "[{\"agreementKey\":\"DNRA\"},{\"agreementKey\":\"  \"},"
            + "{\"title\":\"no key\"},{\"agreementKey\":\"DNPA\"}]");

        var reply = await rig.Client.GetAgreementKeysAsync(
            rig.Connection,
            "co.uk",
            true,
            false,
            CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal("/v1/domains/agreements?tlds=co.uk&privacy=true&forTransfer=false", request.PathAndQuery);
        Assert.Equal(new[] { "DNRA", "DNPA" }, reply.Value);
    }

    /// <summary>
    /// The records are read from the zone, and records of a type the contract has no member for are left out.
    /// </summary>
    [Fact]
    public async Task GetRecordsAsync_Zone_KeepsOnlyTheTypesThePluginRepresents()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "[{\"type\":\"A\",\"name\":\"www\",\"data\":\"192.0.2.1\",\"ttl\":600,\"priority\":0},"
            + "{\"type\":\"MX\",\"name\":\"@\",\"data\":\"mail.example.net\",\"ttl\":3600,\"priority\":10},"
            + "{\"type\":\"SOA\",\"name\":\"@\",\"data\":\"ns1.example.net\",\"ttl\":3600},"
            + "{\"type\":\"SRV\",\"name\":\"_sip\",\"data\":\"sip.example.net\",\"ttl\":3600},"
            + "{\"type\":\"CAA\",\"name\":\"@\",\"data\":\"0 issue letsencrypt.org\",\"ttl\":3600},"
            + "{\"type\":\"a\",\"name\":\"lower\",\"data\":\"192.0.2.9\",\"ttl\":600},"
            + "{\"type\":\"TXT\",\"name\":\"@\",\"ttl\":600}]");

        var reply = await rig.Client.GetRecordsAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal("/v1/domains/example.com/records", rig.OnlyRequest().PathAndQuery);
        var records = reply.Value;
        Assert.Equal(2, records.Count);
        Assert.Equal(RegistrarDnsRecordType.A, records[0].Type);
        Assert.Null(records[0].Priority);
        Assert.Equal(RegistrarDnsRecordType.Mx, records[1].Type);
        Assert.Equal(10, records[1].Priority);
        Assert.All(records, record => Assert.Null(record.Id));
    }

    /// <summary>
    /// One set is read with the documented read of a type and a name, the apex sign escaped in the address, and a 404
    /// says the account does not hold the domain.
    /// </summary>
    [Fact]
    public async Task GetRecordSetAsync_Set_IsReadByItsTypeAndName()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "[{\"type\":\"MX\",\"name\":\"@\",\"data\":\"mail.example.net\","
            + "\"ttl\":3600,\"priority\":10}]");
        var gone = ClientRig.Answering(HttpStatusCode.NotFound, "{}");
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.net", 0, 10);

        var reply = await rig.Client.GetRecordSetAsync(rig.Connection, rig.Domain, mail, CancellationToken.None);
        var absent = await gone.Client.GetRecordSetAsync(gone.Connection, gone.Domain, mail, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/v1/domains/example.com/records/MX/%40", request.PathAndQuery);
        Assert.Equal(10, Assert.Single(reply.Value).Priority);
        Assert.Equal(GoDaddyFailure.NotFound, absent.Failure);
    }

    /// <summary>A list that holds a JSON null is not the documented shape, so the read throws.</summary>
    [Fact]
    public async Task GetAgreementKeysAsync_NullElement_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "[{\"agreementKey\":\"DNRA\"},null]");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.GetAgreementKeysAsync(rig.Connection, "com", false, false, CancellationToken.None));
    }

    /// <summary>A zone that holds a JSON null is not the documented shape, so the read throws.</summary>
    [Fact]
    public async Task GetRecordsAsync_NullElement_Throws()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "[{\"type\":\"A\",\"name\":\"www\",\"data\":\"192.0.2.1\",\"ttl\":600},null]");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.GetRecordsAsync(rig.Connection, rig.Domain, CancellationToken.None));
    }

    /// <summary>The list asks for the number of domains it is given, which for the connection test is one.</summary>
    [Fact]
    public async Task ListDomainsAsync_FirstPage_AsksForTheLimitWithNoMarker()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "[]");

        var reply = await rig.Client.ListDomainsAsync(rig.Connection, null, 1, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/v1/domains?limit=1", request.PathAndQuery);
        Assert.Null(reply.Failure);
        Assert.Empty(reply.Value.Rows);
    }

    /// <summary>A later page names the last domain of the page before as the marker, and each row is read.</summary>
    [Fact]
    public async Task ListDomainsAsync_Marker_IsSentAndTheRowsAreRead()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "[{\"domain\":\"Alpha.com\",\"status\":\"ACTIVE\",\"expires\":\"2027-03-04T05:06:07.000Z\"},"
            + "{\"domain\":\"beta.com\",\"status\":\"CANCELLED\"}]");

        var reply = await rig.Client.ListDomainsAsync(rig.Connection, rig.Domain, 100, CancellationToken.None);

        Assert.Equal("/v1/domains?limit=100&marker=example.com", rig.OnlyRequest().PathAndQuery);
        var alpha = reply.Value.Rows[0];
        var beta = reply.Value.Rows[1];
        Assert.Equal("alpha.com", alpha.Name.Name);
        Assert.Equal(GoDaddyDomainStatus.Active, alpha.Status);
        Assert.Equal(new DateTimeOffset(2027, 3, 4, 5, 6, 7, TimeSpan.Zero), alpha.ExpiresAt);
        Assert.Equal("beta.com", beta.Name.Name);
        Assert.Equal(GoDaddyDomainStatus.Failed, beta.Status);
        Assert.Null(beta.ExpiresAt);
    }

    /// <summary>A list that holds a JSON null, or a row with no usable name, is not the documented shape.</summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("[{\"domain\":\"alpha.com\"},null]")]
    [InlineData("[{\"status\":\"ACTIVE\"}]")]
    [InlineData("[{\"domain\":\"not a domain\"}]")]
    public async Task ListDomainsAsync_BrokenRows_Throw(string body)
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.ListDomainsAsync(rig.Connection, null, 100, CancellationToken.None));
    }

    /// <summary>
    /// The suggestions are asked for with the documented query, the top level domains joined in one member, and the
    /// names that are present are read.
    /// </summary>
    [Fact]
    public async Task GetSuggestionsAsync_Query_IsBuiltAndTheNamesAreRead()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "[{\"domain\":\"example.com\"},{}]");

        var reply = await rig.Client.GetSuggestionsAsync(
            rig.Connection,
            "my shop",
            ["com", "net"],
            7,
            CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/v1/domains/suggest?query=my%20shop&tlds=com%2Cnet&limit=7", request.PathAndQuery);
        Assert.Equal(new[] { "example.com" }, reply.Value);
    }

    /// <summary>A suggestion list that holds a JSON null is not the documented shape, so the read throws.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_NullElement_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "[{\"domain\":\"example.com\"},null]");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.GetSuggestionsAsync(rig.Connection, "example", [], 5, CancellationToken.None));
    }
}
