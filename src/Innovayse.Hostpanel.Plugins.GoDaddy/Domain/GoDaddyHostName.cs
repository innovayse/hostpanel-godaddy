namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// The one place that decides whether a text can be a host name. A name is checked before it is put into an address, so
/// a value from the host can never add a path segment, a dot segment or a query to a call.
/// </summary>
internal static class GoDaddyHostName
{
    /// <summary>The name of the zone apex in a record, as GoDaddy writes it.</summary>
    public const string Apex = "@";

    /// <summary>The label that stands for any label in a record name.</summary>
    private const string Wildcard = "*";

    /// <summary>Tells whether a label can be a part of a domain name or a nameserver.</summary>
    /// <param name="label">The label, without dots.</param>
    /// <returns>True for 1 to 63 ASCII letters, digits and hyphens that neither start nor end with a hyphen.</returns>
    public static bool IsLabel(string label)
    {
        return label.Length is >= GoDaddyLimits.MinLength and <= GoDaddyLimits.MaxLabelLength
            && label[0] != '-'
            && label[^1] != '-'
            && label.All(character => char.IsAsciiLetterOrDigit(character) || character == '-');
    }

    /// <summary>Puts a domain name or a nameserver in its one canonical form.</summary>
    /// <param name="text">The text the host sent.</param>
    /// <returns>
    /// The name in lower case without a trailing dot, or null when it is empty, too long, has fewer than two labels or
    /// has a label that is not valid.
    /// </returns>
    public static string? Normalize(string? text)
    {
        var name = text?.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrEmpty(name) || name.Length > GoDaddyLimits.MaxNameLength)
        {
            return null;
        }

        var labels = name.Split('.');
        return labels.Length >= 2 && labels.All(IsLabel) ? name : null;
    }

    /// <summary>Puts a list of nameservers in its canonical form.</summary>
    /// <param name="servers">The nameservers the host sent.</param>
    /// <returns>
    /// The nameservers normalized, in the order given, or null when one is not a valid host name, one is listed twice
    /// or there are more than thirteen. An empty list is valid and stays empty.
    /// </returns>
    public static IReadOnlyList<string>? NormalizeServers(IEnumerable<string> servers)
    {
        var result = new List<string>();
        foreach (var server in servers)
        {
            var name = Normalize(server);
            if (name is null || result.Contains(name))
            {
                return null;
            }

            result.Add(name);
        }

        return result.Count <= GoDaddyLimits.MaxNameservers ? result : null;
    }

    /// <summary>
    /// Tells whether two lists of normalized nameservers hold the same servers; the order does not matter.
    /// </summary>
    /// <param name="first">The first list.</param>
    /// <param name="second">The second list.</param>
    /// <returns>True when both hold exactly the same names.</returns>
    public static bool SameServers(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        return first.Count == second.Count && !first.Except(second, StringComparer.Ordinal).Any();
    }

    /// <summary>Tells whether a text can be the name of a DNS record inside a zone.</summary>
    /// <param name="host">The record name relative to the zone: the apex sign, a label, or labels with dots.</param>
    /// <returns>
    /// True for the apex sign or for labels of letters, digits, hyphens and underscores, a label being also allowed to
    /// be a single wildcard. Empty labels are refused, so a name can never be a dot segment.
    /// </returns>
    public static bool IsRecordName(string? host)
    {
        if (string.IsNullOrEmpty(host) || host.Length > GoDaddyLimits.MaxNameLength)
        {
            return false;
        }

        return host == Apex || host.Split('.').All(IsRecordLabel);
    }

    /// <summary>Tells whether a label can be a part of a record name.</summary>
    /// <param name="label">The label, without dots.</param>
    /// <returns>True for a single wildcard or 1 to 63 letters, digits, hyphens and underscores.</returns>
    private static bool IsRecordLabel(string label)
    {
        return label == Wildcard
            || (label.Length is >= GoDaddyLimits.MinLength and <= GoDaddyLimits.MaxLabelLength
                && label.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'));
    }
}
