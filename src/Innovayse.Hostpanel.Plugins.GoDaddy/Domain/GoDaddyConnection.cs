using System.Net;
using System.Net.Sockets;
using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>The GoDaddy account a call runs against, checked and ready to use.</summary>
/// <param name="Key">The API key. Sent in the authorization header and nowhere else.</param>
/// <param name="Secret">The API secret. Sent in the authorization header and nowhere else.</param>
/// <param name="ConsentAddress">The address recorded as the one that accepted the agreements, or null.</param>
/// <param name="BaseUri">The address of the API of the environment the test mode asked for, with an empty path.</param>
internal sealed record GoDaddyConnection(string Key, string Secret, string? ConsentAddress, Uri BaseUri)
{
    /// <summary>The number of dots in a dotted IPv4 address.</summary>
    private const int Ipv4Dots = 3;

    /// <summary>
    /// Builds the connection from what the host saved. A connection that cannot be used is refused here, so no call is
    /// sent with half an account, with a header that could carry more than the credentials, or to the wrong
    /// environment. The consent address is not part of that check: it is null when none was saved, and only a purchase
    /// needs it.
    /// </summary>
    /// <param name="connection">The account as the host hands it over. The key arrives as the account name.</param>
    /// <returns>
    /// The connection, or null when the key or the secret is missing or has a character outside letters, digits, hyphen
    /// and underscore, or when the saved address is not the API of the environment the test mode asks for. The consent
    /// address of the connection is null when the saved one is empty or not a full IP address.
    /// </returns>
    public static GoDaddyConnection? TryCreate(RegistrarConnection connection)
    {
        var key = connection.AccountName?.Trim();
        var secret = connection.ApiKey?.Trim();
        if (key is null || secret is null || !IsCredential(key) || !IsCredential(secret))
        {
            return null;
        }

        var environment = connection.TestMode ? GoDaddyEnvironment.Ote : GoDaddyEnvironment.Production;
        var baseUri = ResolveBase(connection.ApiUrl, environment);
        return baseUri is null
            ? null
            : new GoDaddyConnection(key, secret, ParseAddress(connection.ClientIp), baseUri);
    }

    /// <summary>Tells whether a text can be a key or a secret.</summary>
    /// <param name="text">The trimmed text.</param>
    /// <returns>True for 1 to 128 letters, digits, hyphens and underscores.</returns>
    private static bool IsCredential(string text)
    {
        return text.Length is >= GoDaddyLimits.MinLength and <= GoDaddyLimits.MaxCredentialLength
            && text.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
    }

    /// <summary>
    /// Picks the API address. Only the host of the environment is accepted, so a test mode that is on can never reach
    /// the live API and a test mode that is off can never reach the test API, whatever address was saved.
    /// </summary>
    /// <param name="apiUrl">The saved address, or null for the environment's own.</param>
    /// <param name="environment">The environment.</param>
    /// <returns>The address, or null when the saved one is anything but the plain https address of that host.</returns>
    private static Uri? ResolveBase(string? apiUrl, GoDaddyEnvironment environment)
    {
        var host = GoDaddyEndpoints.HostOf(environment);
        var expected = new Uri(Uri.UriSchemeHttps + Uri.SchemeDelimiter + host + "/");
        if (string.IsNullOrWhiteSpace(apiUrl))
        {
            return expected;
        }

        var accepted = Uri.TryCreate(apiUrl.Trim(), UriKind.Absolute, out var saved)
            && saved.Scheme == Uri.UriSchemeHttps
            && saved.IsDefaultPort
            && saved.UserInfo.Length == 0
            && saved.AbsolutePath == "/"
            && saved.Query.Length == 0
            && saved.Fragment.Length == 0
            && string.Equals(saved.Host, host, StringComparison.OrdinalIgnoreCase);
        return accepted ? expected : null;
    }

    /// <summary>Reads the consent address.</summary>
    /// <param name="text">The saved text.</param>
    /// <returns>
    /// The address in its canonical form, or null when it is empty or not a full IPv4 or IPv6 address.
    /// </returns>
    private static string? ParseAddress(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || !IPAddress.TryParse(text.Trim(), out var address))
        {
            return null;
        }

        // IPAddress accepts short forms such as "1" or "1.2.3"; the consent record needs a full address.
        var complete = address.AddressFamily == AddressFamily.InterNetworkV6
            || text.Count(character => character == '.') == Ipv4Dots;
        return complete ? address.ToString() : null;
    }

    /// <summary>Prints the record without its secret members, so the generated ToString never reveals them.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Key = ").Append(SecretMask.Text);
        builder.Append(", Secret = ").Append(SecretMask.Text);
        builder.Append(", ConsentAddress = ").Append(ConsentAddress);
        builder.Append(", BaseUri = ").Append(BaseUri);
        return true;
    }
}
