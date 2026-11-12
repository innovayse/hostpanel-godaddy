using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>
/// The rules about which DNS records the plugin writes, when two are the same, and how a set changes.
/// </summary>
public sealed class GoDaddyDnsRecordsTests
{
    /// <summary>Builds a record without an id.</summary>
    /// <param name="type">The type.</param>
    /// <param name="host">The record name.</param>
    /// <param name="value">The value.</param>
    /// <param name="ttl">The time to live.</param>
    /// <param name="priority">The priority, or null.</param>
    /// <returns>The record.</returns>
    private static RegistrarDnsRecord Record(
        RegistrarDnsRecordType type,
        string host,
        string value,
        int ttl = 3600,
        int? priority = null)
    {
        return new RegistrarDnsRecord(null, type, host, value, ttl, priority);
    }

    /// <summary>Every type but the service record is supported.</summary>
    [Fact]
    public void IsSupported_ServiceRecord_IsTheOnlyTypeWithoutSupport()
    {
        foreach (var type in Enum.GetValues<RegistrarDnsRecordType>())
        {
            Assert.Equal(type != RegistrarDnsRecordType.Srv, GoDaddyDnsRecords.IsSupported(type));
        }
    }

    /// <summary>A record with a supported type, a safe name, a value and a sensible TTL is acceptable.</summary>
    [Fact]
    public void IsAcceptable_ValidRecords_AreAccepted()
    {
        Assert.True(GoDaddyDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "@", "192.0.2.1")));
        var mail = Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 3600, 10);
        Assert.True(GoDaddyDnsRecords.IsAcceptable(mail));
        Assert.True(GoDaddyDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.Txt, "_dmarc", "v=DMARC1", 0)));
    }

    /// <summary>
    /// A service record, a name that could change the path, an empty value and a mail exchanger without a priority are
    /// refused before anything is sent.
    /// </summary>
    [Fact]
    public void IsAcceptable_InvalidRecords_AreRefused()
    {
        var service = Record(RegistrarDnsRecordType.Srv, "_sip._tcp", "sip.example.net", 3600, 1);
        Assert.False(GoDaddyDnsRecords.IsAcceptable(service));
        Assert.False(GoDaddyDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "..", "192.0.2.1")));
        Assert.False(GoDaddyDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "a/b", "192.0.2.1")));
        Assert.False(GoDaddyDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "@", "  ")));
        Assert.False(GoDaddyDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "@", "192.0.2.1", -1)));
        Assert.False(GoDaddyDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net")));
        var tooHigh = Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 3600, 70000);
        Assert.False(GoDaddyDnsRecords.IsAcceptable(tooHigh));
    }

    /// <summary>A text record is compared exactly; other values ignore case and a trailing dot.</summary>
    [Fact]
    public void Same_TextIsExactAndOtherValuesAreNot()
    {
        Assert.False(GoDaddyDnsRecords.Same(
            Record(RegistrarDnsRecordType.Txt, "@", "v=spf1 -all"),
            Record(RegistrarDnsRecordType.Txt, "@", "V=SPF1 -ALL")));
        Assert.True(GoDaddyDnsRecords.Same(
            Record(RegistrarDnsRecordType.Cname, "WWW", "Target.Example.net."),
            Record(RegistrarDnsRecordType.Cname, "www", "target.example.net")));
    }

    /// <summary>
    /// Records of another type, name or value are not the same, and a mail exchanger also needs its priority.
    /// </summary>
    [Fact]
    public void Same_DifferentTypeNameValueOrPriority_IsNotTheSame()
    {
        var record = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");

        Assert.False(GoDaddyDnsRecords.Same(record, record with { Type = RegistrarDnsRecordType.Aaaa }));
        Assert.False(GoDaddyDnsRecords.Same(record, record with { Host = "api" }));
        Assert.False(GoDaddyDnsRecords.Same(record, record with { Value = "192.0.2.2" }));
        var mail = Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 3600, 10);
        Assert.False(GoDaddyDnsRecords.Same(mail, mail with { Priority = 20 }));
        Assert.True(GoDaddyDnsRecords.Same(mail, mail with { Ttl = 600 }));
    }

    /// <summary>A record held satisfies the wanted content when the TTL agrees or none was asked for.</summary>
    [Fact]
    public void Satisfies_TtlOfZeroMeansAnyTtl()
    {
        var held = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 600);

        Assert.True(GoDaddyDnsRecords.Satisfies(held, held with { Ttl = 0 }));
        Assert.True(GoDaddyDnsRecords.Satisfies(held, held with { Ttl = 600 }));
        Assert.False(GoDaddyDnsRecords.Satisfies(held, held with { Ttl = 3600 }));
    }

    /// <summary>A set holds the records of one type and name, in their order.</summary>
    [Fact]
    public void SetOf_PicksTheRecordsOfOneTypeAndName()
    {
        var first = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var other = Record(RegistrarDnsRecordType.A, "api", "192.0.2.3");
        var second = Record(RegistrarDnsRecordType.A, "WWW", "192.0.2.2");

        var set = GoDaddyDnsRecords.SetOf([first, other, second], first);

        Assert.Equal(new[] { first, second }, set);
    }

    /// <summary>Replacing a record puts the updated one in its place and leaves the others.</summary>
    [Fact]
    public void Replace_PutsTheUpdatedRecordInThePlaceOfTheCurrentOne()
    {
        var first = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var second = Record(RegistrarDnsRecordType.A, "www", "192.0.2.2");
        var updated = Record(RegistrarDnsRecordType.A, "www", "192.0.2.9");

        var result = GoDaddyDnsRecords.Replace([first, second], first, updated);

        Assert.Equal(new[] { updated, second }, result);
    }

    /// <summary>When the updated content is already in the set, the current record is only removed.</summary>
    [Fact]
    public void Replace_UpdatedContentAlreadyThere_OnlyRemovesTheCurrentRecord()
    {
        var first = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var second = Record(RegistrarDnsRecordType.A, "www", "192.0.2.2");

        var result = GoDaddyDnsRecords.Replace([first, second], first, second);

        Assert.Equal(new[] { second }, result);
    }

    /// <summary>Removing a record leaves the others of its set.</summary>
    [Fact]
    public void Without_RemovesOnlyTheNamedRecord()
    {
        var first = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var second = Record(RegistrarDnsRecordType.A, "www", "192.0.2.2");

        Assert.Equal(new[] { second }, GoDaddyDnsRecords.Without([first, second], first));
        Assert.Empty(GoDaddyDnsRecords.Without([first], first));
    }
}
