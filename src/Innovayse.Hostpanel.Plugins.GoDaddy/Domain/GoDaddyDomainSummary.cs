using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>One row of the list of the domains of the account.</summary>
/// <param name="Name">The domain.</param>
/// <param name="Status">What the status word means for the domain.</param>
/// <param name="ExpiresAt">When the registration ends, or null when GoDaddy did not say.</param>
internal sealed record GoDaddyDomainSummary(
    GoDaddyDomainName Name,
    GoDaddyDomainStatus Status,
    DateTimeOffset? ExpiresAt);
