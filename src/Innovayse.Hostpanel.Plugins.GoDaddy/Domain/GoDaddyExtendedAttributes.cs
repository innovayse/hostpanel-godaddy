namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// The attributes a registry asks for beyond the contact. The plugin has no confirmed way to send them to GoDaddy, so
/// an order or a change that carries any is refused instead of being sent without them.
/// </summary>
internal static class GoDaddyExtendedAttributes
{
    /// <summary>Tells whether the plugin cannot carry out an order or a change because of its attributes.</summary>
    /// <param name="attributes">The attributes the host sent. Personal data: they are only counted.</param>
    /// <returns>True when there is at least one attribute, because the plugin cannot send it.</returns>
    public static bool CannotBeSent(IReadOnlyDictionary<string, string> attributes)
    {
        return attributes.Count > 0;
    }
}
