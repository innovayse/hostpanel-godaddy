namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>One agreement of an agreement list, in GoDaddy's JSON. Only its key is read.</summary>
/// <param name="AgreementKey">The key the consent names.</param>
internal sealed record GoDaddyAgreementWire(string? AgreementKey);
