using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>The one rule for the address that is recorded as the one that accepted the agreements.</summary>
public sealed class GoDaddyConsentAddressTests
{
    /// <summary>An address is kept only when it is a full IPv4 or IPv6 address, in its canonical form.</summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The address that is kept, or null.</param>
    [Theory]
    [InlineData("203.0.113.10", "203.0.113.10")]
    [InlineData(" 203.0.113.10 ", "203.0.113.10")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData("2001:0DB8:0:0:0:0:0:1", "2001:db8::1")]
    [InlineData("1", null)]
    [InlineData("1.2.3", null)]
    [InlineData("", null)]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    [InlineData("not an address", null)]
    public void TryParse_Text_IsKeptOnlyWhenComplete(string? text, string? expected)
    {
        Assert.Equal(expected, GoDaddyConsentAddress.TryParse(text));
    }
}
