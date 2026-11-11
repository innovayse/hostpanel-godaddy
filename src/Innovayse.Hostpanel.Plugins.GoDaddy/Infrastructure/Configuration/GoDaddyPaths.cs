namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Configuration;

/// <summary>
/// The paths of GoDaddy's Domains API, written once. A domain name or a record name is escaped as a path segment here,
/// so no value can add a segment of its own; the callers have already checked the names as well.
/// </summary>
internal static class GoDaddyPaths
{
    /// <summary>The path that asks whether a domain is available.</summary>
    public const string Available = "/v1/domains/available";

    /// <summary>The path that lists the agreements for a top level domain.</summary>
    public const string Agreements = "/v1/domains/agreements";

    /// <summary>The path that registers a domain.</summary>
    public const string Purchase = "/v1/domains/purchase";

    /// <summary>The path that lists the domains of the account.</summary>
    public const string Domains = "/v1/domains";

    /// <summary>The path every domain of the account sits under, with its trailing slash.</summary>
    private const string DomainRoot = "/v1/domains/";

    /// <summary>The text of a query flag that is on.</summary>
    private const string FlagOn = "true";

    /// <summary>The text of a query flag that is off.</summary>
    private const string FlagOff = "false";

    /// <summary>Gets the path of one domain.</summary>
    /// <param name="name">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string Domain(string name)
    {
        return DomainRoot + Uri.EscapeDataString(name);
    }

    /// <summary>Gets the path of the contacts of a domain.</summary>
    /// <param name="name">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string Contacts(string name)
    {
        return Domain(name) + "/contacts";
    }

    /// <summary>Gets the path that renews a domain.</summary>
    /// <param name="name">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string Renew(string name)
    {
        return Domain(name) + "/renew";
    }

    /// <summary>Gets the path that transfers a domain in.</summary>
    /// <param name="name">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string Transfer(string name)
    {
        return Domain(name) + "/transfer";
    }

    /// <summary>Gets the path of the WHOIS privacy of a domain.</summary>
    /// <param name="name">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string Privacy(string name)
    {
        return Domain(name) + "/privacy";
    }

    /// <summary>Gets the path that buys the WHOIS privacy of a domain.</summary>
    /// <param name="name">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string PrivacyPurchase(string name)
    {
        return Privacy(name) + "/purchase";
    }

    /// <summary>Gets the path of the records of a zone.</summary>
    /// <param name="name">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string Records(string name)
    {
        return Domain(name) + "/records";
    }

    /// <summary>Gets the path of one set of a zone: every record of one type and name.</summary>
    /// <param name="name">The checked domain name.</param>
    /// <param name="type">The record type word GoDaddy uses.</param>
    /// <param name="host">The checked record name.</param>
    /// <returns>The path.</returns>
    public static string RecordSet(string name, string type, string host)
    {
        return Records(name) + "/" + Uri.EscapeDataString(type) + "/" + Uri.EscapeDataString(host);
    }

    /// <summary>Adds a query to a path.</summary>
    /// <param name="path">The path.</param>
    /// <param name="query">The keys and values; each value is escaped here.</param>
    /// <returns>The path and the query.</returns>
    public static string WithQuery(string path, params (string Key, string Value)[] query)
    {
        var pairs = query.Select(pair => pair.Key + "=" + Uri.EscapeDataString(pair.Value));
        return path + "?" + string.Join("&", pairs);
    }

    /// <summary>Writes a flag as a query value.</summary>
    /// <param name="flag">The flag.</param>
    /// <returns>The text GoDaddy reads.</returns>
    public static string Flag(bool flag)
    {
        return flag ? FlagOn : FlagOff;
    }
}
