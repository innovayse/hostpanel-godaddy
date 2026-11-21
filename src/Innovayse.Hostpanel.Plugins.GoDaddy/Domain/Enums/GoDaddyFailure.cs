namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

/// <summary>Why a call was refused, decided from the HTTP status and the structured error code only.</summary>
internal enum GoDaddyFailure
{
    /// <summary>The account holds no such domain.</summary>
    NotFound = 1,

    /// <summary>The domain cannot be registered: someone else registered it first.</summary>
    DomainUnavailable = 2,

    /// <summary>A contact field was rejected.</summary>
    ContactInvalid = 3,

    /// <summary>The account cannot pay for the order: no billing method on file, or one that was declined.</summary>
    InsufficientFunds = 4,

    /// <summary>The key pair is unknown or not allowed to do this.</summary>
    AccessDenied = 5,

    /// <summary>The request body was rejected and the error names no contact field.</summary>
    InvalidRequest = 6,

    /// <summary>The state of the domain does not allow the operation, such as a transfer it is not open for.</summary>
    StateConflict = 7,

    /// <summary>
    /// The host passed no address of the buyer and the account saved no usable consent address, which every purchase
    /// needs. Nothing was sent.
    /// </summary>
    ConsentAddressMissing = 8,

    /// <summary>
    /// The address the host passed as the one that accepted the agreements is not a full IP address. Nothing was sent.
    /// </summary>
    ConsentAddressInvalid = 9,
}
