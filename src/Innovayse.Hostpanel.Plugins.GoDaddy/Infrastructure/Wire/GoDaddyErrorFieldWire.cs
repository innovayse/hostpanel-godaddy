namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>One field an error names, in GoDaddy's JSON.</summary>
/// <param name="Path">The path of the field in the request body, such as <c>contactRegistrant.nameFirst</c>.</param>
internal sealed record GoDaddyErrorFieldWire(string? Path);
