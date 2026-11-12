namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

/// <summary>Why a call was refused, decided from the HTTP status and the structured error code only.</summary>
internal enum GoDaddyFailure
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

    /// <summary>The account cannot pay for the order: no billing method on file, or one that was declined.</summary>
    InsufficientFunds = 7,

    /// <summary>The key pair is unknown or not allowed to do this.</summary>
    AccessDenied = 8,

    /// <summary>The request body was rejected and the error names no field the plugin can tell apart.</summary>
    InvalidRequest = 9,

    /// <summary>The state of the domain does not allow the operation, such as a transfer it is not open for.</summary>
    StateConflict = 10,

    /// <summary>The account saved no usable consent address, which every purchase needs. Nothing was sent.</summary>
    ConsentAddressMissing = 11,
}
