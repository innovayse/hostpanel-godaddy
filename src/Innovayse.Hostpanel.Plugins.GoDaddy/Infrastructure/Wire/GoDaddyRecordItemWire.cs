namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>One record of a set that is replaced as a whole; the type and the name are in the address.</summary>
/// <param name="Data">The record value.</param>
/// <param name="Ttl">The time to live in seconds, or null to let GoDaddy choose.</param>
/// <param name="Priority">The priority of a mail exchanger, or null.</param>
internal sealed record GoDaddyRecordItemWire(string? Data, int? Ttl, int? Priority);
