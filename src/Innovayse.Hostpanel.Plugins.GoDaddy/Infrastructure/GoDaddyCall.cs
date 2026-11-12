using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;

/// <summary>One call to GoDaddy, ready to be sent.</summary>
/// <param name="Operation">The name of the operation, one of the documented operation constants.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="PathAndQuery">The escaped path and query, starting with a slash.</param>
/// <param name="JsonBody">The JSON body, or null for a call without one. It can carry personal data.</param>
/// <param name="NotFoundIsAbsence">
/// Whether a 404 answer to this call means that the account does not hold the domain it reads. The error guide names no
/// code for a 404, so it is true only for the reads of one domain; for any other call a 404 is not understood.
/// </param>
internal sealed record GoDaddyCall(
    string Operation,
    HttpMethod Method,
    string PathAndQuery,
    string? JsonBody = null,
    bool NotFoundIsAbsence = false)
{
    /// <summary>Prints the record without its path and body, which carry a domain and personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Operation = ").Append(Operation);
        builder.Append(", Method = ").Append(Method);
        return true;
    }
}
