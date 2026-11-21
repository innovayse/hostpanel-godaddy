using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

/// <summary>A domain the fake GoDaddy holds for the account.</summary>
internal sealed class FakeDomain
{
    /// <summary>Gets or sets the status word, as GoDaddy writes it.</summary>
    public string Status { get; set; } = "ACTIVE";

    /// <summary>Gets or sets the moment the registration ends.</summary>
    public DateTimeOffset Expires { get; set; } = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Gets or sets a value that says whether GoDaddy renews the domain by itself.</summary>
    public bool RenewAuto { get; set; }

    /// <summary>Gets or sets a value that says whether WHOIS privacy is on.</summary>
    public bool Privacy { get; set; }

    /// <summary>Gets or sets a value that says whether the registrar lock is on.</summary>
    public bool Locked { get; set; } = true;

    /// <summary>Gets or sets the nameservers.</summary>
    public List<string> Nameservers { get; set; } = ["ns1.domaincontrol.com", "ns2.domaincontrol.com"];

    /// <summary>Gets or sets the authorization code, or null when GoDaddy shows none.</summary>
    public string? AuthCode { get; set; } = "AUTH-CODE-1234";

    /// <summary>Gets or sets the registrant contact as GoDaddy writes it, or null when there is none.</summary>
    public JsonNode? Registrant { get; set; } = FakeContacts.Wire("Jane", "Doe", "jane.doe@example.test");

    /// <summary>Gets or sets the administrative contact as GoDaddy writes it, or null when there is none.</summary>
    public JsonNode? Admin { get; set; } = FakeContacts.Wire("Jane", "Doe", "jane.doe@example.test");

    /// <summary>Gets or sets the technical contact as GoDaddy writes it, or null when there is none.</summary>
    public JsonNode? Technical { get; set; } = FakeContacts.Wire("Jane", "Doe", "jane.doe@example.test");

    /// <summary>Gets or sets the billing contact as GoDaddy writes it, or null when there is none.</summary>
    public JsonNode? Billing { get; set; } = FakeContacts.Wire("Jane", "Doe", "jane.doe@example.test");
}
