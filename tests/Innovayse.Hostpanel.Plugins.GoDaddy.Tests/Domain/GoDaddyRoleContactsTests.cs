using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>The four contacts of a domain: how they are built, checked and compared with what GoDaddy holds.</summary>
public sealed class GoDaddyRoleContactsTests
{
    /// <summary>Builds what GoDaddy holds for a domain.</summary>
    /// <param name="registrant">The registrant contact.</param>
    /// <param name="admin">The administrative contact.</param>
    /// <param name="technical">The technical contact.</param>
    /// <param name="billing">The billing contact.</param>
    /// <returns>The domain.</returns>
    private static GoDaddyDomainInfo Held(
        RegistrarContact? registrant,
        RegistrarContact? admin,
        RegistrarContact? technical,
        RegistrarContact? billing)
    {
        var name = GoDaddyDomainName.TryParse("example.com") ?? throw new InvalidOperationException("Not a name.");
        return new GoDaddyDomainInfo(
            name,
            GoDaddyDomainStatus.Active,
            null,
            false,
            false,
            false,
            [],
            null,
            registrant,
            admin,
            technical,
            billing);
    }

    /// <summary>A role the host has no contact for gets the registrant, and the others keep their own.</summary>
    [Fact]
    public void Of_RolesWithoutAContact_UseTheRegistrant()
    {
        var registrant = FakeContacts.Host();
        var admin = FakeContacts.Host("Ada", "Admin", "ada@example.test");

        var roles = GoDaddyRoleContacts.Of(registrant, new RegistrarRoleContacts(admin, null, null));

        Assert.Equal(registrant, roles.Registrant);
        Assert.Equal(admin, roles.Admin);
        Assert.Equal(registrant, roles.Technical);
        Assert.Equal(registrant, roles.Billing);
    }

    /// <summary>The four contacts are complete only when every one of them is.</summary>
    [Fact]
    public void IsComplete_OneIncompleteRole_IsFalse()
    {
        var incomplete = FakeContacts.Host() with { City = " " };

        var oneBad = GoDaddyRoleContacts.Of(FakeContacts.Host(), new RegistrarRoleContacts(null, null, incomplete));

        Assert.True(FakeContacts.Roles().IsComplete());
        Assert.False(oneBad.IsComplete());
    }

    /// <summary>
    /// The contacts are held when GoDaddy shows all four and each equals the wanted one once both are normalized.
    /// </summary>
    [Fact]
    public void IsHeldBy_AllFourEqual_IsTrueWhateverTheWhitespaceAndTheCase()
    {
        var wanted = FakeContacts.Roles();
        var shown = FakeContacts.Host() with { FirstName = " Jane ", Country = "us" };

        Assert.True(wanted.IsHeldBy(Held(shown, shown, shown, shown)));
    }

    /// <summary>A role that differs, or that GoDaddy shows no contact for, is not held.</summary>
    [Fact]
    public void IsHeldBy_OneRoleDiffersOrIsMissing_IsFalse()
    {
        var wanted = FakeContacts.Roles();
        var same = FakeContacts.Host();
        var other = FakeContacts.Host("Max", "Mustermann", "max@example.test");

        Assert.False(wanted.IsHeldBy(Held(same, other, same, same)));
        Assert.False(wanted.IsHeldBy(Held(same, same, same, null)));
        Assert.False(wanted.IsHeldBy(Held(null, same, same, same)));
    }

    /// <summary>Normalizing puts every contact in the one form a change is sent in.</summary>
    [Fact]
    public void Normalized_Contacts_AreTrimmedAndTheCountryIsUpperCase()
    {
        var shown = FakeContacts.Host() with { FirstName = " Jane ", Country = "us" };

        var roles = GoDaddyRoleContacts.Of(shown, RegistrarRoleContacts.None).Normalized();

        Assert.Equal("Jane", roles.Billing.FirstName);
        Assert.Equal("US", roles.Admin.Country);
    }
}
