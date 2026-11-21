namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>One suggestion of the list GoDaddy answers, in its JSON.</summary>
/// <param name="Domain">The suggested domain name.</param>
internal sealed record GoDaddySuggestionWire(string? Domain);
