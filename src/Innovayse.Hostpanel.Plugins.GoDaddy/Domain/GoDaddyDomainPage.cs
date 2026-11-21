namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>One page of the list of the domains of the account, as GoDaddy answered it.</summary>
/// <param name="Rows">The rows of the page, in the order GoDaddy lists them.</param>
internal sealed record GoDaddyDomainPage(IReadOnlyList<GoDaddyDomainSummary> Rows);
