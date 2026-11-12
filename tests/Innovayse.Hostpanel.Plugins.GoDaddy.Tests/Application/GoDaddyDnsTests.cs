using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>
/// DNS records: GoDaddy edits a zone by sets, so each change reads the set it touches and writes the set that results.
/// </summary>
public sealed class GoDaddyDnsTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>Builds a harness that holds the domain with the given records in its zone.</summary>
    /// <param name="records">The records of the zone.</param>
    /// <returns>The harness.</returns>
    private static GoDaddyHarness WithZone(params FakeRecord[] records)
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        harness.Server.ZoneOf(Name).AddRange(records);
        return harness;
    }

    /// <summary>Builds a record of the host.</summary>
    /// <param name="type">The type.</param>
    /// <param name="host">The record name.</param>
    /// <param name="value">The value.</param>
    /// <param name="priority">The priority, or null.</param>
    /// <returns>The record.</returns>
    private static RegistrarDnsRecord Record(
        RegistrarDnsRecordType type,
        string host,
        string value,
        int? priority = null)
    {
        return new RegistrarDnsRecord(null, type, host, value, 600, priority);
    }

    /// <summary>The zone is read whole, except the records the contract has no member for.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_Zone_AnswersTheRepresentableRecords()
    {
        var harness = WithZone(
            new FakeRecord("A", "@", "192.0.2.1", 600),
            new FakeRecord("MX", "@", "mail.example.net", 3600, 10),
            new FakeRecord("SOA", "@", "ns1.example.net", 3600),
            new FakeRecord("SRV", "_sip", "sip.example.net", 3600));

        var result = await harness.Plugin.GetDnsRecordsAsync(harness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, result.Value?.Count);
        Assert.Equal(10, result.Value?[1].Priority);
    }

    /// <summary>
    /// A change reads only the set it touches, with the documented read of one type and name, and never the whole zone.
    /// </summary>
    [Fact]
    public async Task AddDnsRecordAsync_Record_ReadsOnlyItsSetBeforeWriting()
    {
        var harness = WithZone(new FakeRecord("A", "api", "192.0.2.7", 600));
        var context = new RegistrarDnsRecordContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"));

        await harness.Plugin.AddDnsRecordAsync(context, CancellationToken.None);

        var calls = harness.Server.Requests.Select(request => request.Method + " " + request.PathAndQuery);
        Assert.Equal(
            new[] { "GET /v1/domains/example.com/records/A/www", "PATCH /v1/domains/example.com/records" },
            calls);
    }

    /// <summary>A record that moves to another set reads both sets and not the zone.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_RecordThatChangesItsName_ReadsBothSets()
    {
        var harness = WithZone(new FakeRecord("A", "www", "192.0.2.1", 600));
        var context = new RegistrarDnsRecordUpdateContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"),
            Record(RegistrarDnsRecordType.A, "api", "192.0.2.1"));

        await harness.Plugin.UpdateDnsRecordAsync(context, CancellationToken.None);

        var reads = harness.Server.Requests.Where(request => request.Method == HttpMethod.Get);
        Assert.Equal(
            new[] { "/v1/domains/example.com/records/A/www", "/v1/domains/example.com/records/A/api" },
            reads.Select(request => request.PathAndQuery));
    }

    /// <summary>A record that is already in the zone is not added again.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_RecordAlreadyThere_IsAlreadyAppliedAndNothingIsSent()
    {
        var harness = WithZone(new FakeRecord("A", "www", "192.0.2.1", 600));
        var context = new RegistrarDnsRecordContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "WWW", "192.0.2.1"));

        var result = await harness.Plugin.AddDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A second record of the same set is added next to the first, which is left alone.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_SecondRecordOfASet_IsAddedNextToTheFirst()
    {
        var harness = WithZone(new FakeRecord("A", "www", "192.0.2.1", 600));
        var context = new RegistrarDnsRecordContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.2"));

        var result = await harness.Plugin.AddDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, harness.Server.ZoneOf(Name).Count);
    }

    /// <summary>
    /// A mail exchanger is added with its priority, and without one it is refused before anything is sent.
    /// </summary>
    [Fact]
    public async Task AddDnsRecordAsync_MailExchanger_NeedsAPriority()
    {
        var harness = WithZone();
        var withPriority = new RegistrarDnsRecordContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 10));
        var withoutPriority = withPriority with { Record = Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net") };

        var refused = await harness.Plugin.AddDnsRecordAsync(withoutPriority, CancellationToken.None);
        Assert.Empty(harness.Server.Requests);
        var added = await harness.Plugin.AddDnsRecordAsync(withPriority, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, refused.Reason);
        Assert.Equal(PanelOperationOutcome.Succeeded, added.Outcome);
        Assert.Equal(10, harness.Server.ZoneOf(Name).Single().Priority);
    }

    /// <summary>A service record and a name that could change the path are refused before anything is sent.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_ServiceRecordAndUnsafeName_AreRefusedBeforeAnythingIsSent()
    {
        var harness = WithZone();
        var service = new RegistrarDnsRecordContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.Srv, "_sip._tcp", "sip.example.net", 1));
        var unsafeName = service with { Record = Record(RegistrarDnsRecordType.A, "../x", "192.0.2.1") };

        var serviceResult = await harness.Plugin.AddDnsRecordAsync(service, CancellationToken.None);
        var unsafeResult = await harness.Plugin.AddDnsRecordAsync(unsafeName, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, serviceResult.Reason);
        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, unsafeResult.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A record GoDaddy rejects is refused with the DNS reason, whatever field the error names.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_RejectedByGoDaddy_IsRefusedAsDnsRecordInvalid()
    {
        var harness = WithZone();
        harness.Server.Interceptor = request => request.Method == HttpMethod.Patch
            ? ScriptedHandler.Reply(
                HttpStatusCode.UnprocessableEntity,
                "{\"code\":\"INVALID_BODY\",\"fields\":[{\"path\":\"data\"}]}")
            : null;
        var context = new RegistrarDnsRecordContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"));

        var result = await harness.Plugin.AddDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, result.Reason);
    }

    /// <summary>A record of a set of two is changed inside the set and the other record is kept.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_RecordOfASetOfTwo_IsChangedInsideTheSet()
    {
        var harness = WithZone(
            new FakeRecord("A", "www", "192.0.2.1", 600),
            new FakeRecord("A", "www", "192.0.2.2", 600));
        var context = new RegistrarDnsRecordUpdateContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.9"));

        var result = await harness.Plugin.UpdateDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var values = harness.Server.ZoneOf(Name).Select(record => record.Data).ToList();
        Assert.Equal(new[] { "192.0.2.9", "192.0.2.2" }, values);
        Assert.Equal(HttpMethod.Put, Assert.Single(harness.Server.Changes).Method);
    }

    /// <summary>
    /// A record that changes its name moves between sets: the new one is added first, then the old one is removed.
    /// </summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_RecordThatChangesItsName_IsAddedFirstAndThenRemoved()
    {
        var harness = WithZone(new FakeRecord("A", "www", "192.0.2.1", 600));
        var context = new RegistrarDnsRecordUpdateContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"),
            Record(RegistrarDnsRecordType.A, "api", "192.0.2.1"));

        var result = await harness.Plugin.UpdateDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var methods = harness.Server.Changes.Select(change => change.Method);
        Assert.Equal(new[] { HttpMethod.Patch, HttpMethod.Delete }, methods);
        Assert.Equal("api", Assert.Single(harness.Server.ZoneOf(Name)).Name);
    }

    /// <summary>A repeat of a move whose first half was done only removes the old record.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_MoveWhoseFirstHalfWasDone_OnlyRemovesTheOldRecord()
    {
        var harness = WithZone(
            new FakeRecord("A", "www", "192.0.2.1", 600),
            new FakeRecord("A", "api", "192.0.2.1", 600));
        var context = new RegistrarDnsRecordUpdateContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"),
            Record(RegistrarDnsRecordType.A, "api", "192.0.2.1"));

        var result = await harness.Plugin.UpdateDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(HttpMethod.Delete, Assert.Single(harness.Server.Changes).Method);
        Assert.Equal("api", Assert.Single(harness.Server.ZoneOf(Name)).Name);
    }

    /// <summary>A record that is gone, with no sign of the update, is not found.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_RecordThatIsGone_IsNotFound()
    {
        var harness = WithZone(new FakeRecord("A", "other", "192.0.2.5", 600));
        var context = new RegistrarDnsRecordUpdateContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.9"));

        var result = await harness.Plugin.UpdateDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>One record of a set of two is removed by writing the set without it.</summary>
    [Fact]
    public async Task DeleteDnsRecordAsync_RecordOfASetOfTwo_WritesTheSetWithoutIt()
    {
        var harness = WithZone(
            new FakeRecord("A", "www", "192.0.2.1", 600),
            new FakeRecord("A", "www", "192.0.2.2", 600));
        var context = new RegistrarDnsRecordRemovalContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"));

        var result = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("192.0.2.2", Assert.Single(harness.Server.ZoneOf(Name)).Data);
        Assert.Equal(HttpMethod.Put, Assert.Single(harness.Server.Changes).Method);
    }

    /// <summary>
    /// The only record of a set is removed by deleting the set, and a record that is gone is already applied.
    /// </summary>
    [Fact]
    public async Task DeleteDnsRecordAsync_OnlyRecordAndGoneRecord_DeletesOnceAndThenIsAlreadyApplied()
    {
        var harness = WithZone(new FakeRecord("TXT", "note", "hello", 600));
        var context = new RegistrarDnsRecordRemovalContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.Txt, "note", "hello"));

        var first = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);
        var second = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal(HttpMethod.Delete, Assert.Single(harness.Server.Changes).Method);
        Assert.Empty(harness.Server.ZoneOf(Name));
    }

    /// <summary>
    /// A record of a type the plugin cannot write is refused when it is removed, not reported as gone.
    /// </summary>
    [Fact]
    public async Task DeleteDnsRecordAsync_ServiceRecord_IsRefused()
    {
        var harness = WithZone();
        var context = new RegistrarDnsRecordRemovalContext(
            harness.Connection(),
            harness.DomainOf(Name),
            Record(RegistrarDnsRecordType.Srv, "_sip", "sip.example.net", 1));

        var result = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }
}
