using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>
/// The connection picks the environment and the address in one place, and refuses anything that could send a call to
/// the wrong one or put more than the key pair into a header.
/// </summary>
public sealed class GoDaddyConnectionTests
{
    /// <summary>Builds the account the way the host hands it over.</summary>
    /// <param name="key">The key.</param>
    /// <param name="secret">The secret.</param>
    /// <param name="apiUrl">The saved address, or null.</param>
    /// <param name="testMode">Whether the test environment was asked for.</param>
    /// <param name="clientIp">The saved consent address, or null.</param>
    /// <returns>The account.</returns>
    private static RegistrarConnection Raw(
        string? key = "key-1",
        string? secret = "secret-1",
        string? apiUrl = null,
        bool testMode = false,
        string? clientIp = "203.0.113.10")
    {
        return new RegistrarConnection(key, secret, apiUrl, clientIp, testMode);
    }

    /// <summary>With the test mode off, the connection goes to the live host.</summary>
    [Fact]
    public void TryCreate_TestModeOff_UsesTheProductionHost()
    {
        var connection = GoDaddyConnection.TryCreate(Raw());

        Assert.NotNull(connection);
        Assert.Equal("https://api.godaddy.com/", connection.BaseUri.AbsoluteUri);
    }

    /// <summary>With the test mode on, the connection goes to the OTE host.</summary>
    [Fact]
    public void TryCreate_TestModeOn_UsesTheOteHost()
    {
        var connection = GoDaddyConnection.TryCreate(Raw(testMode: true));

        Assert.NotNull(connection);
        Assert.Equal("https://api.ote-godaddy.com/", connection.BaseUri.AbsoluteUri);
    }

    /// <summary>A saved address that is the host of the other environment is refused, so the two never mix.</summary>
    [Fact]
    public void TryCreate_AddressOfTheOtherEnvironment_IsRefused()
    {
        Assert.Null(GoDaddyConnection.TryCreate(Raw(apiUrl: "https://api.ote-godaddy.com", testMode: false)));
        Assert.Null(GoDaddyConnection.TryCreate(Raw(apiUrl: "https://api.godaddy.com", testMode: true)));
    }

    /// <summary>A saved address that is the right host is accepted, whatever its case or trailing slash.</summary>
    [Fact]
    public void TryCreate_AddressOfTheSameEnvironment_IsAccepted()
    {
        var live = GoDaddyConnection.TryCreate(Raw(apiUrl: " https://API.godaddy.com/ "));
        var test = GoDaddyConnection.TryCreate(Raw(apiUrl: "https://api.ote-godaddy.com/", testMode: true));

        Assert.Equal("https://api.godaddy.com/", live?.BaseUri.AbsoluteUri);
        Assert.Equal("https://api.ote-godaddy.com/", test?.BaseUri.AbsoluteUri);
    }

    /// <summary>A saved address that is not the plain https address of the host is refused.</summary>
    /// <param name="apiUrl">The saved address.</param>
    [Theory]
    [InlineData("http://api.godaddy.com")]
    [InlineData("https://api.godaddy.com:8443")]
    [InlineData("https://user:pass@api.godaddy.com")]
    [InlineData("https://api.godaddy.com/v1")]
    [InlineData("https://api.godaddy.com/?x=1")]
    [InlineData("https://api.godaddy.com/#top")]
    [InlineData("https://api.godaddy.com.evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("not an address")]
    public void TryCreate_OtherAddress_IsRefused(string apiUrl)
    {
        Assert.Null(GoDaddyConnection.TryCreate(Raw(apiUrl: apiUrl)));
    }

    /// <summary>
    /// A missing key or secret is refused, and so is one with a character that does not belong in a header.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="secret">The secret.</param>
    [Theory]
    [InlineData(null, "secret")]
    [InlineData("key", null)]
    [InlineData("", "secret")]
    [InlineData("key", "  ")]
    [InlineData("ke y", "secret")]
    [InlineData("key", "sec:ret")]
    [InlineData("key\r\nX-Evil: 1", "secret")]
    [InlineData("key", "sec\nret")]
    [InlineData("kéy", "secret")]
    public void TryCreate_BadCredentials_IsRefused(string? key, string? secret)
    {
        Assert.Null(GoDaddyConnection.TryCreate(Raw(key: key, secret: secret)));
    }

    /// <summary>The longest credential is 128 characters.</summary>
    [Fact]
    public void TryCreate_CredentialLength_IsBoundedAtOneHundredTwentyEight()
    {
        Assert.NotNull(GoDaddyConnection.TryCreate(Raw(key: new string('k', 128))));
        Assert.Null(GoDaddyConnection.TryCreate(Raw(key: new string('k', 129))));
    }

    /// <summary>The consent address is kept only when it is a full IPv4 or IPv6 address.</summary>
    /// <param name="clientIp">The saved text.</param>
    /// <param name="expected">The address that is kept, or null.</param>
    [Theory]
    [InlineData("203.0.113.10", "203.0.113.10")]
    [InlineData(" 203.0.113.10 ", "203.0.113.10")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData("1", null)]
    [InlineData("1.2.3", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("not an address", null)]
    public void TryCreate_ConsentAddress_IsKeptOnlyWhenComplete(string? clientIp, string? expected)
    {
        var connection = GoDaddyConnection.TryCreate(Raw(clientIp: clientIp));

        Assert.NotNull(connection);
        Assert.Equal(expected, connection.ConsentAddress);
    }

    /// <summary>The printed form of the connection hides the key and the secret.</summary>
    [Fact]
    public void ToString_Connection_HidesTheKeyAndTheSecret()
    {
        var connection = GoDaddyConnection.TryCreate(Raw(key: "visible-key-marker", secret: "visible-secret-marker"));

        var text = connection?.ToString() ?? string.Empty;

        Assert.DoesNotContain("visible-key-marker", text, StringComparison.Ordinal);
        Assert.DoesNotContain("visible-secret-marker", text, StringComparison.Ordinal);
        Assert.Contains("***", text, StringComparison.Ordinal);
    }
}
