using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;

/// <summary>
/// Sends a call over the host's transport and reads the answer within limits. Every request is built here, so the key
/// pair is put in the authorization header of the request and nowhere else, and the address is the environment's own.
/// </summary>
/// <remarks>
/// <para>
/// The whole call, from the first byte sent to the last byte read, runs under one deadline, and an answer longer than
/// <see cref="GoDaddyLimits.MaxResponseBytes"/>, announced or read, is not read to the end. An answer that did not come
/// from the host, scheme and port of the environment, for example after a redirect, is not trusted. Rate limiting
/// (429), a server error (5xx), a missed deadline and a transport failure, before or while the body is read, leave the
/// result unknown, so they throw; nothing here retries, because the host retries an operation and every operation is
/// idempotent.
/// </para>
/// <para>
/// The key pair is sent as <c>sso-key</c>. The documentation still supports that credential for the Domains v1 API this
/// plugin calls (and also accepts a personal access token there), but marks it as deprecated for Domains through 2026,
/// so the scheme is kept in this one place.
/// </para>
/// </remarks>
internal sealed class GoDaddyHttp
{
    /// <summary>The scheme of the authorization header.</summary>
    private const string AuthorizationScheme = "sso-key";

    /// <summary>The media type of every body, sent and expected.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The header that carries the tracking id of a call.</summary>
    private const string RequestIdHeader = "X-Request-Id";

    /// <summary>The size of the chunk the body is read in.</summary>
    private const int ReadChunkBytes = 8192;

    /// <summary>The host's transport, the only way the plugin reaches GoDaddy.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The longest a whole call may take.</summary>
    private readonly TimeSpan _deadline;

    /// <summary>The clock the deadline runs on, so a test can move it.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyHttp"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    /// <param name="time">The clock the deadline runs on.</param>
    public GoDaddyHttp(IPanelTransport transport, TimeSpan deadline, TimeProvider time)
    {
        _transport = transport;
        _deadline = deadline;
        _time = time;
    }

    /// <summary>Sends a call and reads the answer.</summary>
    /// <param name="connection">The account; its key pair goes in the authorization header.</param>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status and the body of an answer that is not rate limiting and not a server error.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, could not be reached, broke off the answer, or did not finish the answer
    /// before the deadline. The cause of a transport failure is not kept, because its text can carry the address that
    /// was called.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The answer is longer than the limit, or did not come from the host, scheme and port of the environment.
    /// </exception>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    public async Task<GoDaddyHttpReply> SendAsync(GoDaddyConnection connection, GoDaddyCall call, CancellationToken ct)
    {
        var requestId = Guid.NewGuid().ToString("N");
        using var deadline = new CancellationTokenSource(_deadline, _time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        try
        {
            // The client is not disposed: the host owns the connection pool behind it.
            var client = _transport.CreateClient();
            using var request = Build(connection, call, requestId);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            RequireEnvironmentHost(connection, call.Operation, response);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new GoDaddyUnavailableException(
                    call.Operation,
                    GoDaddyUnavailableKind.RateLimited,
                    (int)response.StatusCode,
                    requestId);
            }

            if (GoDaddyStatusRanges.IsServerError(response.StatusCode))
            {
                throw new GoDaddyUnavailableException(
                    call.Operation,
                    GoDaddyUnavailableKind.ServerError,
                    (int)response.StatusCode,
                    requestId);
            }

            var body = await ReadBodyAsync(call.Operation, response.Content, limit.Token);
            return new GoDaddyHttpReply(response.StatusCode, body);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            // An answer that breaks off while its body is read is an IOException, not an HttpRequestException.
            throw new GoDaddyUnavailableException(call.Operation, GoDaddyUnavailableKind.Unreachable, null, requestId);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new GoDaddyUnavailableException(call.Operation, GoDaddyUnavailableKind.Timeout, null, requestId);
        }
    }

    /// <summary>
    /// Refuses an answer that did not come from the host, scheme and port of the environment. The transport may follow
    /// a redirect, and the body of another host, or of the same host over a plain connection, is not GoDaddy's.
    /// </summary>
    /// <param name="connection">The account, which names the host.</param>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="response">The answer.</param>
    /// <exception cref="GoDaddyUnexpectedReplyException">The answer came from another address.</exception>
    private static void RequireEnvironmentHost(
        GoDaddyConnection connection,
        string operation,
        HttpResponseMessage response)
    {
        var origin = response.RequestMessage?.RequestUri;
        var expected = connection.BaseUri;
        if (origin is null
            || !string.Equals(origin.Host, expected.Host, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(origin.Scheme, expected.Scheme, StringComparison.OrdinalIgnoreCase)
            || origin.Port != expected.Port)
        {
            throw new GoDaddyUnexpectedReplyException(operation, "the answer did not come from the API host");
        }
    }

    /// <summary>Builds the request of a call.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <param name="requestId">
    /// The tracking id of the call. The documentation describes a client provided request id as a way to track a
    /// request; it is not an idempotency key, which the Domains API does not have.
    /// </param>
    /// <returns>The request, which the caller disposes.</returns>
    private static HttpRequestMessage Build(GoDaddyConnection connection, GoDaddyCall call, string requestId)
    {
        var request = new HttpRequestMessage(call.Method, new Uri(connection.BaseUri, call.PathAndQuery));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            AuthorizationScheme,
            connection.Key + ":" + connection.Secret);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Add(RequestIdHeader, requestId);
        if (call.JsonBody is not null)
        {
            request.Content = new StringContent(call.JsonBody, Encoding.UTF8, JsonMediaType);
        }

        return request;
    }

    /// <summary>Reads the body of an answer, and stops as soon as it is longer than the limit.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="content">The content of the answer.</param>
    /// <param name="ct">The token that carries the deadline.</param>
    /// <returns>The body as text.</returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">
    /// The body is announced as longer than the limit, or turns out to be.
    /// </exception>
    private static async Task<string> ReadBodyAsync(string operation, HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > GoDaddyLimits.MaxResponseBytes)
        {
            throw new GoDaddyUnexpectedReplyException(operation, "the answer is longer than the limit");
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        while (true)
        {
            var read = await stream.ReadAsync(chunk.AsMemory(), ct);
            if (read == 0)
            {
                return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            }

            if (buffer.Length + read > GoDaddyLimits.MaxResponseBytes)
            {
                throw new GoDaddyUnexpectedReplyException(operation, "the answer is longer than the limit");
            }

            buffer.Write(chunk, 0, read);
        }
    }
}
