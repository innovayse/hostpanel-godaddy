namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The answer to an availability check, in GoDaddy's JSON.</summary>
/// <param name="Available">Whether the name can be registered.</param>
/// <param name="Definitive">Whether the answer comes from the registry and can be relied on.</param>
internal sealed record GoDaddyAvailabilityWire(bool? Available, bool? Definitive);
