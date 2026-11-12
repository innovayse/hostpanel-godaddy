namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

/// <summary>A DNS record the fake GoDaddy holds in a zone.</summary>
/// <param name="Type">The type word, as GoDaddy writes it.</param>
/// <param name="Name">The record name relative to the zone.</param>
/// <param name="Data">The record value.</param>
/// <param name="Ttl">The time to live in seconds.</param>
/// <param name="Priority">The priority, or null.</param>
internal sealed record FakeRecord(string Type, string Name, string Data, int Ttl, int? Priority = null);
