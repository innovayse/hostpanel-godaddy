namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The confirmation of a purchase, a renewal or a transfer, in GoDaddy's JSON.</summary>
/// <param name="OrderId">The number of the order; it is present only when GoDaddy took the order.</param>
internal sealed record GoDaddyOrderWire(long? OrderId);
