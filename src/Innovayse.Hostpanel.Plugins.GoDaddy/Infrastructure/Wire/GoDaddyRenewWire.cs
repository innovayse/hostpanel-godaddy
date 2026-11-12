namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The body of a renewal, in GoDaddy's JSON.</summary>
/// <param name="Period">The period in years.</param>
internal sealed record GoDaddyRenewWire(int Period);
