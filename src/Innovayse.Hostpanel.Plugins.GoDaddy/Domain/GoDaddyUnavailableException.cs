using System.Net;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// GoDaddy did not give an answer the plugin can act on: it limited the rate (429), failed (5xx) or did not answer in
/// time. Whether the call took effect is not known, so the plugin throws and the host retries; every operation is
/// idempotent, so the retry is safe. The message names the operation and the status, never the response body.
/// </summary>
internal sealed class GoDaddyUnavailableException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="GoDaddyUnavailableException"/> class.</summary>
    /// <param name="operation">The name of the operation, one of the documented operation constants.</param>
    /// <param name="status">The HTTP status, or null when no answer arrived in time.</param>
    public GoDaddyUnavailableException(string operation, HttpStatusCode? status)
        : base(Describe(operation, status))
    {
        Operation = operation;
        Status = status;
    }

    /// <summary>Gets the name of the operation that got no usable answer.</summary>
    public string Operation { get; }

    /// <summary>Gets the HTTP status, or null when no answer arrived in time.</summary>
    public HttpStatusCode? Status { get; }

    /// <summary>Writes the message.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="status">The status, or null.</param>
    /// <returns>The message.</returns>
    private static string Describe(string operation, HttpStatusCode? status)
    {
        return status is { } code
            ? $"GoDaddy answered {operation} with HTTP {(int)code} and the result is not known."
            : $"GoDaddy did not answer {operation} in time and the result is not known.";
    }
}
