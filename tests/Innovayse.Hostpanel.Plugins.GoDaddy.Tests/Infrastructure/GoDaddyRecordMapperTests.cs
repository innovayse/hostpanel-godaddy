using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>
/// Record types are matched by exact name, and the members of a record are written as GoDaddy expects.
/// </summary>
public sealed class GoDaddyRecordMapperTests
{
    /// <summary>Every supported type has its word.</summary>
    [Fact]
    public void WordOf_Types_HaveTheirWords()
    {
        Assert.Equal("A", GoDaddyRecordMapper.WordOf(RegistrarDnsRecordType.A));
        Assert.Equal("AAAA", GoDaddyRecordMapper.WordOf(RegistrarDnsRecordType.Aaaa));
        Assert.Equal("CNAME", GoDaddyRecordMapper.WordOf(RegistrarDnsRecordType.Cname));
        Assert.Equal("MX", GoDaddyRecordMapper.WordOf(RegistrarDnsRecordType.Mx));
        Assert.Equal("TXT", GoDaddyRecordMapper.WordOf(RegistrarDnsRecordType.Txt));
        Assert.Equal("NS", GoDaddyRecordMapper.WordOf(RegistrarDnsRecordType.Ns));
    }

    /// <summary>A service record has no word, and a value that is not a type at all has none either.</summary>
    [Fact]
    public void WordOf_TypeThePluginCannotWrite_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GoDaddyRecordMapper.WordOf(RegistrarDnsRecordType.Srv));
        Assert.Throws<ArgumentOutOfRangeException>(() => GoDaddyRecordMapper.WordOf((RegistrarDnsRecordType)99));
    }

    /// <summary>A word of GoDaddy is read to the type with the same name, and only by its exact spelling.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The type, or null when the word is not read.</param>
    [Theory]
    [InlineData("A", RegistrarDnsRecordType.A)]
    [InlineData("AAAA", RegistrarDnsRecordType.Aaaa)]
    [InlineData("CNAME", RegistrarDnsRecordType.Cname)]
    [InlineData("MX", RegistrarDnsRecordType.Mx)]
    [InlineData("TXT", RegistrarDnsRecordType.Txt)]
    [InlineData("NS", RegistrarDnsRecordType.Ns)]
    [InlineData("a", null)]
    [InlineData("Mx", null)]
    [InlineData("7", null)]
    [InlineData("A,MX", null)]
    [InlineData("SRV", null)]
    [InlineData("SOA", null)]
    [InlineData("CAA", null)]
    [InlineData(null, null)]
    public void FromWire_TypeWord_IsReadByExactNameOnly(string? word, RegistrarDnsRecordType? expected)
    {
        var record = GoDaddyRecordMapper.FromWire(new GoDaddyRecordWire(word, "www", "value", 600, 5));

        Assert.Equal(expected, record?.Type);
    }

    /// <summary>The priority is kept for a mail exchanger and dropped for every other type.</summary>
    [Fact]
    public void FromWire_Priority_IsKeptOnlyForAMailExchanger()
    {
        var mail = GoDaddyRecordMapper.FromWire(new GoDaddyRecordWire("MX", "@", "mail.example.net", 600, 10));
        var address = GoDaddyRecordMapper.FromWire(new GoDaddyRecordWire("A", "www", "192.0.2.1", 600, 0));

        Assert.Equal(10, mail?.Priority);
        Assert.Null(address?.Priority);
    }

    /// <summary>A record without a name or a value is not read.</summary>
    [Fact]
    public void FromWire_MissingNameOrValue_IsNotRead()
    {
        Assert.Null(GoDaddyRecordMapper.FromWire(new GoDaddyRecordWire("A", null, "192.0.2.1", 600, null)));
        Assert.Null(GoDaddyRecordMapper.FromWire(new GoDaddyRecordWire("A", "www", null, 600, null)));
    }

    /// <summary>
    /// A time to live of zero is not sent, so GoDaddy chooses; the priority is sent for a mail exchanger only.
    /// </summary>
    [Fact]
    public void ToWire_TtlOfZeroAndPriorityOfANonMailRecord_AreLeftOut()
    {
        var address = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 0, 7);
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.net", 600, 7);

        var wire = GoDaddyRecordMapper.ToWire(address);
        var mailWire = GoDaddyRecordMapper.ToWire(mail);

        Assert.Null(wire.Ttl);
        Assert.Null(wire.Priority);
        Assert.Equal(600, mailWire.Ttl);
        Assert.Equal(7, mailWire.Priority);
    }
}
