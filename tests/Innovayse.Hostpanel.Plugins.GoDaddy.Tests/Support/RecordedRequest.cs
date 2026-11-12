namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

/// <summary>One request a fake GoDaddy received, as the plugin sent it.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="PathAndQuery">The escaped path and query.</param>
/// <param name="Authorization">The authorization header as sent, scheme and parameter, or an empty text.</param>
/// <param name="Body">The body as text, or an empty text when there was none.</param>
/// <param name="RequestId">The tracking id sent in the request id header, or an empty text when there was none.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Host,
    string PathAndQuery,
    string Authorization,
    string Body,
    string RequestId)
{
    /// <summary>The header that carries the tracking id of a call.</summary>
    private const string RequestIdHeader = "X-Request-Id";

    /// <summary>Records a request a fake handler received.</summary>
    /// <param name="request">The request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The request as recorded.</returns>
    /// <exception cref="InvalidOperationException">The request has no address.</exception>
    public static async Task<RecordedRequest> ReadAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
        var authorization = request.Headers.Authorization is { } header
            ? header.Scheme + " " + header.Parameter
            : string.Empty;
        var requestId = request.Headers.TryGetValues(RequestIdHeader, out var values)
            ? values.SingleOrDefault() ?? string.Empty
            : string.Empty;
        return new RecordedRequest(request.Method, uri.Host, uri.PathAndQuery, authorization, body, requestId);
    }
}
