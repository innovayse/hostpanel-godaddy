namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The consent of a purchase, in GoDaddy's JSON.</summary>
/// <param name="AgreedAt">When the agreements were accepted, as ISO 8601 text in UTC.</param>
/// <param name="AgreedBy">The address that accepted them.</param>
/// <param name="AgreementKeys">The keys of the accepted agreements.</param>
internal sealed record GoDaddyConsentWire(string AgreedAt, string AgreedBy, IReadOnlyList<string> AgreementKeys);
