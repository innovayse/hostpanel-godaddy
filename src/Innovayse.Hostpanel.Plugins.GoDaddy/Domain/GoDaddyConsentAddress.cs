using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// The one rule for the address that is recorded as the one that accepted the agreements, whether the operator saved
/// it or the host passed the address of the buyer.
/// </summary>
internal static class GoDaddyConsentAddress
{
    /// <summary>The number of dots in a dotted IPv4 address.</summary>
    private const int Ipv4Dots = 3;

    /// <summary>Reads a consent address.</summary>
    /// <param name="text">The saved or passed text.</param>
    /// <returns>
    /// The address in its canonical form, or null when it is empty or not a full IPv4 or IPv6 address.
    /// </returns>
    public static string? TryParse(string? text)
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
}
