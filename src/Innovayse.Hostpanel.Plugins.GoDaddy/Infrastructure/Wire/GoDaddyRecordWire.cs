namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>A DNS record, in GoDaddy's JSON.</summary>
/// <param name="Type">The record type word.</param>
/// <param name="Name">The record name relative to the zone.</param>
/// <param name="Data">The record value.</param>
/// <param name="Ttl">The time to live in seconds, or null to let GoDaddy choose.</param>
/// <param name="Priority">The priority of a mail exchanger, or null.</param>
internal sealed record GoDaddyRecordWire(string? Type, string? Name, string? Data, int? Ttl, int? Priority);
