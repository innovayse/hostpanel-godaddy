namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// The names of the calls the plugin makes to GoDaddy. They are the plugin's own words: they appear in log lines and in
/// the message of an exception, and they never carry a domain, a contact or a credential.
/// </summary>
internal static class GoDaddyOperations
{
    /// <summary>Reads one domain of the account.</summary>
    public const string GetDomain = "GetDomain";

    /// <summary>Asks whether a domain can be registered.</summary>
    public const string CheckAvailability = "CheckAvailability";

    /// <summary>Lists the agreements for a top level domain.</summary>
    public const string GetAgreements = "GetAgreements";

    /// <summary>Registers a domain.</summary>
    public const string Purchase = "Purchase";

    /// <summary>Renews a domain.</summary>
    public const string Renew = "Renew";

    /// <summary>Starts an incoming transfer.</summary>
    public const string TransferIn = "TransferIn";

    /// <summary>Changes the lock, the nameservers or the automatic renewal.</summary>
    public const string ChangeDomain = "ChangeDomain";

    /// <summary>Replaces the contacts of a domain.</summary>
    public const string ChangeContacts = "ChangeContacts";

    /// <summary>Reads the records of a zone.</summary>
    public const string GetRecords = "GetRecords";

    /// <summary>Reads the records of one type and name.</summary>
    public const string GetRecordSet = "GetRecordSet";

    /// <summary>Adds records to a zone.</summary>
    public const string AddRecords = "AddRecords";

    /// <summary>Replaces the records of one type and name.</summary>
    public const string ReplaceRecords = "ReplaceRecords";

    /// <summary>Removes the records of one type and name.</summary>
    public const string DeleteRecords = "DeleteRecords";

    /// <summary>Lists the domains of the account.</summary>
    public const string ListDomains = "ListDomains";

    /// <summary>Asks for domain names that match a search term.</summary>
    public const string GetSuggestions = "GetSuggestions";
}
