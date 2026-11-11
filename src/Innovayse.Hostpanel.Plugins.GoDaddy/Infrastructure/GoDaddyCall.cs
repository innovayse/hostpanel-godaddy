using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;

/// <summary>One call to GoDaddy, ready to be sent.</summary>
/// <param name="Operation">The name of the operation, one of the documented operation constants.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="PathAndQuery">The escaped path and query, starting with a slash.</param>
/// <param name="JsonBody">The JSON body, or null for a call without one. It can carry personal data.</param>
internal sealed record GoDaddyCall(string Operation, HttpMethod Method, string PathAndQuery, string? JsonBody = null)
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
