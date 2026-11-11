namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>The consent GoDaddy asks for with every purchase: who accepted which agreements, and when.</summary>
/// <param name="AgreedAt">When the agreements were accepted, taken from the clock of the plugin.</param>
/// <param name="AgreedBy">The address recorded as the one that accepted them.</param>
/// <param name="AgreementKeys">The keys of the agreements GoDaddy listed for the top level domain.</param>
internal sealed record GoDaddyConsent(DateTimeOffset AgreedAt, string AgreedBy, IReadOnlyList<string> AgreementKeys);
