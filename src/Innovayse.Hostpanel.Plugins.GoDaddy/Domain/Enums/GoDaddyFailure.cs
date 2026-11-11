namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

/// <summary>Why GoDaddy refused a call, decided from the HTTP status and the structured error code only.</summary>
public enum GoDaddyFailure
{
    /// <summary>The account holds no such domain.</summary>
    NotFound = 1,

    /// <summary>The domain cannot be registered: it is taken, reserved or already ordered.</summary>
    DomainUnavailable = 2,

    /// <summary>GoDaddy does not sell the top level domain.</summary>
    TldNotSupported = 3,

    /// <summary>A contact field was rejected.</summary>
    ContactInvalid = 4,

    /// <summary>A nameserver was rejected.</summary>
    NameserverInvalid = 5,

    /// <summary>The authorization code of a transfer was rejected.</summary>
    EppCodeInvalid = 6,

    /// <summary>The account cannot pay for the order.</summary>
    InsufficientFunds = 7,

    /// <summary>The key pair is unknown or not allowed to do this.</summary>
    AccessDenied = 8,

    /// <summary>The request body was rejected and the error names no field the plugin can tell apart.</summary>
    InvalidRequest = 9,

    /// <summary>GoDaddy refused for a reason none of the other values describes.</summary>
    Other = 10,
}
