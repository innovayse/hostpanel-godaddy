using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>
/// A contact is checked for the fields GoDaddy cannot register without, and put in one form to be compared.
/// </summary>
public sealed class GoDaddyContactsTests
{
    /// <summary>A contact with every required field is complete.</summary>
    [Fact]
    public void IsComplete_FullContact_IsTrue()
    {
        Assert.True(GoDaddyContacts.IsComplete(FakeContacts.Host()));
    }

    /// <summary>
    /// A contact missing a required field, or with a country that is not two letters, is not complete.
    /// </summary>
    [Fact]
    public void IsComplete_MissingFieldOrBadCountry_IsFalse()
    {
        var contact = FakeContacts.Host();

        Assert.False(GoDaddyContacts.IsComplete(contact with { FirstName = " " }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { LastName = string.Empty }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { Email = string.Empty }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { Phone = string.Empty }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { Address1 = string.Empty }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { City = string.Empty }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { State = string.Empty }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { PostalCode = " " }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { Country = "USA" }));
        Assert.False(GoDaddyContacts.IsComplete(contact with { Country = "U1" }));
    }

    /// <summary>
    /// The state and the postal code are required, because the documented address of GoDaddy requires them; the
    /// optional organization and second street line are not.
    /// </summary>
    [Fact]
    public void IsComplete_WithoutOrganizationAndSecondLine_IsStillTrue()
    {
        var contact = FakeContacts.Host() with { Organization = null, Address2 = null };

        Assert.True(GoDaddyContacts.IsComplete(contact));
    }

    /// <summary>
    /// Normalizing trims every text, turns a blank optional field into null and upper-cases the country.
    /// </summary>
    [Fact]
    public void Normalize_TrimsBlanksAndUpperCases()
    {
        var contact = FakeContacts.Host() with
        {
            FirstName = " Jane ",
            Organization = "  ",
            Address2 = string.Empty,
            Country = " us ",
        };

        var normalized = GoDaddyContacts.Normalize(contact);

        Assert.Equal("Jane", normalized.FirstName);
        Assert.Null(normalized.Organization);
        Assert.Null(normalized.Address2);
        Assert.Equal("US", normalized.Country);
    }

    /// <summary>
    /// Two contacts that differ only in white space and case of the country are equal once normalized.
    /// </summary>
    [Fact]
    public void Normalize_SameContactInTwoForms_IsEqual()
    {
        var plain = FakeContacts.Host();
        var untidy = plain with { City = " Example City ", Country = "us" };

        Assert.Equal(GoDaddyContacts.Normalize(plain), GoDaddyContacts.Normalize(untidy));
    }
}
