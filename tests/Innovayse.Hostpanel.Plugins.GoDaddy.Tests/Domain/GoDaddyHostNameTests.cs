using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>Nameservers and record names are checked before they are sent or put into an address.</summary>
public sealed class GoDaddyHostNameTests
{
    /// <summary>The apex sign, labels, a wildcard and an underscore label are record names.</summary>
    /// <param name="host">The record name.</param>
    [Theory]
    [InlineData("@")]
    [InlineData("www")]
    [InlineData("*")]
    [InlineData("*.shop")]
    [InlineData("_dmarc")]
    [InlineData("mail.eu")]
    public void IsRecordName_ValidName_IsAccepted(string host)
    {
        Assert.True(GoDaddyHostName.IsRecordName(host));
    }

    /// <summary>A name that is empty, has an empty label or could change the path is not a record name.</summary>
    /// <param name="host">The record name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a..b")]
    [InlineData("a b")]
    [InlineData("a/b")]
    [InlineData("a?b")]
    [InlineData("%2e%2e")]
    [InlineData("w*w")]
    public void IsRecordName_UnsafeName_IsRefused(string? host)
    {
        Assert.False(GoDaddyHostName.IsRecordName(host));
    }

    /// <summary>Nameservers are put in lower case without a trailing dot, in the order given.</summary>
    [Fact]
    public void NormalizeServers_ValidList_IsLowerCasedInOrder()
    {
        var servers = GoDaddyHostName.NormalizeServers(["NS2.Example.net.", " ns1.example.net "]);

        Assert.Equal(new[] { "ns2.example.net", "ns1.example.net" }, servers);
    }

    /// <summary>An empty list is valid and stays empty; the caller decides whether that is allowed.</summary>
    [Fact]
    public void NormalizeServers_EmptyList_StaysEmpty()
    {
        Assert.Empty(GoDaddyHostName.NormalizeServers([])!);
    }

    /// <summary>A list with a bad name, a repeated name or more than thirteen names is refused whole.</summary>
    [Fact]
    public void NormalizeServers_BadOrRepeatedOrTooMany_IsRefused()
    {
        Assert.Null(GoDaddyHostName.NormalizeServers(["ns1.example.net", "bad name"]));
        Assert.Null(GoDaddyHostName.NormalizeServers(["ns1.example.net", "NS1.example.net."]));
        var fourteen = Enumerable.Range(1, 14).Select(number => "ns" + number + ".example.net").ToList();
        Assert.Null(GoDaddyHostName.NormalizeServers(fourteen));
        Assert.NotNull(GoDaddyHostName.NormalizeServers(fourteen.Take(13).ToList()));
    }

    /// <summary>Two lists hold the same servers whatever their order, and differ when one name differs.</summary>
    [Fact]
    public void SameServers_IgnoresOrderButNotContent()
    {
        var pair = new[] { "a.example.net", "b.example.net" };

        Assert.True(GoDaddyHostName.SameServers(pair, ["b.example.net", "a.example.net"]));
        Assert.False(GoDaddyHostName.SameServers(pair, ["a.example.net", "c.example.net"]));
        Assert.False(GoDaddyHostName.SameServers(["a.example.net"], ["a.example.net", "b.example.net"]));
    }
}
