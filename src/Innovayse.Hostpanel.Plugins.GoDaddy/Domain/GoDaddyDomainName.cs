namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>A domain name the plugin has checked: the registered name and the top level domain it sits under.</summary>
/// <param name="Name">The name in lower case without a trailing dot, such as <c>example.co.uk</c>.</param>
/// <param name="Tld">Everything after the first label, such as <c>co.uk</c>.</param>
internal sealed record GoDaddyDomainName(string Name, string Tld)
{
    /// <summary>Checks a name the host sent.</summary>
    /// <param name="text">The text, possibly null.</param>
    /// <returns>The checked name, or null when the text is not a domain name of ASCII labels.</returns>
    public static GoDaddyDomainName? TryParse(string? text)
    {
        var name = GoDaddyHostName.Normalize(text);
        return name is null ? null : new GoDaddyDomainName(name, name[(name.IndexOf('.') + 1)..]);
    }
}
