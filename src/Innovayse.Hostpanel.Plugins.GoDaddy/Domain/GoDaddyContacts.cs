using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>What the plugin checks and fixes about a contact before it compares it or sends it.</summary>
internal static class GoDaddyContacts
{
    /// <summary>The length of an ISO 3166 alpha-2 country code.</summary>
    private const int CountryCodeLength = 2;

    /// <summary>
    /// Tells whether a contact has every field GoDaddy cannot register a domain without. The documented address needs a
    /// street, a city, a state, a postal code and a country, so a contact without one is refused before anything is
    /// sent to GoDaddy.
    /// </summary>
    /// <param name="contact">The contact. Personal data: it is read here and never written anywhere.</param>
    /// <returns>
    /// True when names, e-mail, phone, street, city, state and postal code are filled and the country is two letters.
    /// </returns>
    public static bool IsComplete(RegistrarContact contact)
    {
        var country = contact.Country.Trim();
        return country.Length == CountryCodeLength
            && country.All(char.IsAsciiLetter)
            && !string.IsNullOrWhiteSpace(contact.FirstName)
            && !string.IsNullOrWhiteSpace(contact.LastName)
            && !string.IsNullOrWhiteSpace(contact.Email)
            && !string.IsNullOrWhiteSpace(contact.Phone)
            && !string.IsNullOrWhiteSpace(contact.Address1)
            && !string.IsNullOrWhiteSpace(contact.City)
            && !string.IsNullOrWhiteSpace(contact.State)
            && !string.IsNullOrWhiteSpace(contact.PostalCode);
    }

    /// <summary>Puts a contact in one form, so a contact from the host and one from GoDaddy can be compared.</summary>
    /// <param name="contact">The contact. Personal data.</param>
    /// <returns>
    /// The contact with every text trimmed, an empty organization or second address line as null, and the country in
    /// upper case.
    /// </returns>
    public static RegistrarContact Normalize(RegistrarContact contact)
    {
        return new RegistrarContact(
            contact.FirstName.Trim(),
            contact.LastName.Trim(),
            NullWhenBlank(contact.Organization),
            contact.Email.Trim(),
            contact.Phone.Trim(),
            contact.Address1.Trim(),
            NullWhenBlank(contact.Address2),
            contact.City.Trim(),
            contact.State.Trim(),
            contact.PostalCode.Trim(),
            contact.Country.Trim().ToUpperInvariant());
    }

    /// <summary>Trims an optional text.</summary>
    /// <param name="text">The text, possibly null.</param>
    /// <returns>The trimmed text, or null when nothing is left.</returns>
    private static string? NullWhenBlank(string? text)
    {
        var trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
