namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The body of a WHOIS privacy purchase, in GoDaddy's JSON.</summary>
/// <param name="Consent">The accepted agreements.</param>
internal sealed record GoDaddyPrivacyWire(GoDaddyConsentWire Consent);
