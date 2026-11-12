using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// GoDaddy did not give an answer the plugin can act on: it limited the rate (429), failed (5xx), did not answer in
/// time or could not be reached. Whether the call took effect is not known, so the plugin throws and the host retries;
/// every operation is idempotent, so the retry is safe. The message names the operation, the status and the number the
/// plugin sent as the request id, never the response body or the cause of a transport failure.
/// </summary>
internal sealed class GoDaddyUnavailableException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="GoDaddyUnavailableException"/> class.</summary>
    /// <param name="operation">The name of the operation, one of the documented operation constants.</param>
    /// <param name="kind">Why no answer came.</param>
    /// <param name="status">The HTTP status, or null when no answer arrived.</param>
    /// <param name="requestId">The tracking id the plugin sent with the call, so GoDaddy's side can be matched.</param>
    public GoDaddyUnavailableException(string operation, GoDaddyUnavailableKind kind, int? status, string requestId)
        : base(Describe(operation, status, requestId))
    {
        Kind = kind;
    }

    /// <summary>Gets why no answer came.</summary>
    public GoDaddyUnavailableKind Kind { get; }

    /// <summary>Writes the message.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="status">The status, or null.</param>
    /// <param name="requestId">The tracking id of the call.</param>
    /// <returns>The message.</returns>
    private static string Describe(string operation, int? status, string requestId)
    {
        return status is { } code
            ? $"GoDaddy answered {operation} with HTTP {code} and the result is not known (request {requestId})."
            : $"GoDaddy gave no answer to {operation} and the result is not known (request {requestId}).";
    }
}
