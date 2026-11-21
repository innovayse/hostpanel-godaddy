namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>One domain of the list of the account, in GoDaddy's JSON. Only the members read are listed.</summary>
/// <param name="Domain">The name of the domain.</param>
/// <param name="Status">The status word.</param>
/// <param name="Expires">When the registration ends, as ISO 8601 text.</param>
internal sealed record GoDaddyDomainSummaryWire(string? Domain, string? Status, string? Expires);
