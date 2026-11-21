using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

/// <summary>Contacts for the tests, in the form of the host and in the form of GoDaddy. All data is made up.</summary>
internal static class FakeContacts
{
    /// <summary>Builds a contact of the host.</summary>
    /// <param name="first">The first name.</param>
    /// <param name="last">The last name.</param>
    /// <param name="email">The e-mail address.</param>
    /// <returns>A complete contact.</returns>
    public static RegistrarContact Host(
        string first = "Jane",
        string last = "Doe",
        string email = "jane.doe@example.test")
    {
        return new RegistrarContact(
            first,
            last,
            "Example Trading",
            email,
            "+1.5550100",
            "1 Example Street",
            "Suite 2",
            "Example City",
            "Example State",
            "12345",
            "US");
    }

    /// <summary>Builds the four contacts of a domain from one contact of the host, the same in every role.</summary>
    /// <param name="registrant">The contact, or null for <see cref="Host"/>.</param>
    /// <returns>The four contacts.</returns>
    public static GoDaddyRoleContacts Roles(RegistrarContact? registrant = null)
    {
        return GoDaddyRoleContacts.Of(registrant ?? Host(), RegistrarRoleContacts.None);
    }

    /// <summary>Builds a contact in the form GoDaddy writes it, the same one <see cref="Host"/> builds.</summary>
    /// <param name="first">The first name.</param>
    /// <param name="last">The last name.</param>
    /// <param name="email">The e-mail address.</param>
    /// <returns>The JSON node.</returns>
    public static JsonNode Wire(string first, string last, string email)
    {
        return new JsonObject
        {
            ["nameFirst"] = first,
            ["nameLast"] = last,
            ["organization"] = "Example Trading",
            ["email"] = email,
            ["phone"] = "+1.5550100",
            ["addressMailing"] = new JsonObject
            {
                ["address1"] = "1 Example Street",
                ["address2"] = "Suite 2",
                ["city"] = "Example City",
                ["state"] = "Example State",
                ["postalCode"] = "12345",
                ["country"] = "US",
            },
        };
    }
}
