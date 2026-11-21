using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// The four contacts GoDaddy keeps for a domain, one per role. Personal data: every member prints masked.
/// </summary>
/// <param name="Registrant">The registrant contact.</param>
/// <param name="Admin">The administrative contact.</param>
/// <param name="Technical">The technical contact.</param>
/// <param name="Billing">The billing contact.</param>
internal sealed record GoDaddyRoleContacts(
    RegistrarContact Registrant,
    RegistrarContact Admin,
    RegistrarContact Technical,
    RegistrarContact Billing)
{
    /// <summary>
    /// Builds the four contacts from what the host sent. A role the host has no contact for gets the registrant.
    /// </summary>
    /// <param name="registrant">The registrant contact.</param>
    /// <param name="roles">The contacts of the other roles, as the host sent them.</param>
    /// <returns>The four contacts.</returns>
    public static GoDaddyRoleContacts Of(RegistrarContact registrant, RegistrarRoleContacts roles)
    {
        return new GoDaddyRoleContacts(
            registrant,
            roles.AdminOr(registrant),
            roles.TechnicalOr(registrant),
            roles.BillingOr(registrant));
    }

    /// <summary>Tells whether every contact has what GoDaddy cannot register a domain without.</summary>
    /// <returns>True when all four are complete.</returns>
    public bool IsComplete()
    {
        return GoDaddyContacts.IsComplete(Registrant)
            && GoDaddyContacts.IsComplete(Admin)
            && GoDaddyContacts.IsComplete(Technical)
            && GoDaddyContacts.IsComplete(Billing);
    }

    /// <summary>Tells whether the contacts of a domain are already these four.</summary>
    /// <param name="info">What GoDaddy holds for the domain.</param>
    /// <returns>True when GoDaddy shows a contact for every role and each one equals the wanted contact.</returns>
    public bool IsHeldBy(GoDaddyDomainInfo info)
    {
        return Holds(info.Registrant, Registrant)
            && Holds(info.Admin, Admin)
            && Holds(info.Technical, Technical)
            && Holds(info.Billing, Billing);
    }

    /// <summary>Puts every contact in one form, which is how a change of the contacts is sent.</summary>
    /// <returns>The four contacts, normalized.</returns>
    public GoDaddyRoleContacts Normalized()
    {
        return new GoDaddyRoleContacts(
            GoDaddyContacts.Normalize(Registrant),
            GoDaddyContacts.Normalize(Admin),
            GoDaddyContacts.Normalize(Technical),
            GoDaddyContacts.Normalize(Billing));
    }

    /// <summary>Compares the contact GoDaddy holds for a role with the wanted one.</summary>
    /// <param name="held">The contact GoDaddy shows, or null when it shows none.</param>
    /// <param name="wanted">The wanted contact.</param>
    /// <returns>True when GoDaddy shows a contact and it equals the wanted one once both are normalized.</returns>
    private static bool Holds(RegistrarContact? held, RegistrarContact wanted)
    {
        return held is not null && GoDaddyContacts.Normalize(held) == GoDaddyContacts.Normalize(wanted);
    }
}
