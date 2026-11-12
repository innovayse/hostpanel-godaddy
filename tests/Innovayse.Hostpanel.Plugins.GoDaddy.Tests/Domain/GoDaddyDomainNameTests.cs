using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>A domain name is checked before it is put into an address, so no value can add to a path.</summary>
public sealed class GoDaddyDomainNameTests
{
    /// <summary>A plain name is lower-cased and its top level domain is everything after the first label.</summary>
    [Fact]
    public void TryParse_PlainName_LowerCasesAndSplitsTheTld()
    {
        var name = GoDaddyDomainName.TryParse("  Example.COM. ");

        Assert.NotNull(name);
        Assert.Equal("example.com", name.Name);
        Assert.Equal("com", name.Tld);
    }

    /// <summary>A name under a second level top level domain keeps both labels in the top level domain.</summary>
    [Fact]
    public void TryParse_SecondLevelTld_KeepsBothLabelsInTheTld()
    {
        var name = GoDaddyDomainName.TryParse("shop.co.uk");

        Assert.NotNull(name);
        Assert.Equal("co.uk", name.Tld);
    }

    /// <summary>A name that could change the path, add a query or is not ASCII is refused.</summary>
    /// <param name="text">The text the host sent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("com")]
    [InlineData("a..com")]
    [InlineData(".com")]
    [InlineData("..")]
    [InlineData("-a.com")]
    [InlineData("a-.com")]
    [InlineData("a b.com")]
    [InlineData("a_b.com")]
    [InlineData("a.com/records")]
    [InlineData("a.com?x=1")]
    [InlineData("a.com#x")]
    [InlineData("a%2Ecom")]
    [InlineData("пример.com")]
    public void TryParse_UnsafeOrMalformedName_IsRefused(string? text)
    {
        Assert.Null(GoDaddyDomainName.TryParse(text));
    }

    /// <summary>A label of 64 characters is one too long; 63 is the most.</summary>
    [Fact]
    public void TryParse_LabelLength_IsBoundedAtSixtyThree()
    {
        Assert.NotNull(GoDaddyDomainName.TryParse(new string('a', 63) + ".com"));
        Assert.Null(GoDaddyDomainName.TryParse(new string('a', 64) + ".com"));
    }

    /// <summary>A name over 253 characters is refused even when every label is valid.</summary>
    [Fact]
    public void TryParse_TotalLength_IsBoundedAtTwoHundredFiftyThree()
    {
        var label = new string('a', 60);
        var tooLong = string.Join('.', label, label, label, label, label, "com");

        Assert.Null(GoDaddyDomainName.TryParse(tooLong));
    }
}
