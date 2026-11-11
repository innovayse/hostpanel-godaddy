using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;

/// <summary>
/// Sends a call over the host's transport and reads the answer within limits. Every request is built here, so the key
/// pair is put in the authorization header of the request and nowhere else, and the address is the environment's own.
/// </summary>
/// <remarks>
/// The whole call, from the first byte sent to the last byte read, runs under one deadline, and an answer longer than
/// <see cref="GoDaddyLimits.MaxResponseBytes"/> is not read to the end. Rate limiting (429), a server error (5xx), a
/// missed deadline and a transport failure leave the result unknown, so they throw; nothing here retries, because the
/// host retries an operation and every operation is idempotent.
/// </remarks>
internal sealed class GoDaddyHttp
{
    /// <summary>The scheme of the authorization header.</summary>
    private const string AuthorizationScheme = "sso-key";

    /// <summary>The media type of every body, sent and expected.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The size of the chunk the body is read in.</summary>
    private const int ReadChunkBytes = 8192;

    /// <summary>The first status of the server errors.</summary>
    private const int FirstServerError = 500;

    /// <summary>The host's transport, the only way the plugin reaches GoDaddy.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The longest a whole call may take.</summary>
    private readonly TimeSpan _deadline;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyHttp"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    public GoDaddyHttp(IPanelTransport transport, TimeSpan deadline)
    {
        _transport = transport;
        _deadline = deadline;
    }

    /// <summary>Sends a call and reads the answer.</summary>
    /// <param name="connection">The account; its key pair goes in the authorization header.</param>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status and the body of an answer that is not rate limiting and not a server error.</returns>
    /// <exception cref="GoDaddyUnavailableException">
    /// GoDaddy limited the rate, failed, or did not finish the answer before the deadline.
    /// </exception>
    /// <exception cref="GoDaddyUnexpectedReplyException">The answer is longer than the limit.</exception>
    /// <exception cref="HttpRequestException">The request could not be sent.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    public async Task<GoDaddyHttpReply> SendAsync(GoDaddyConnection connection, GoDaddyCall call, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(_deadline);
        try
        {
            // The client is not disposed: the host owns the connection pool behind it.
            var client = _transport.CreateClient();
            using var request = Build(connection, call);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            if (response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= FirstServerError)
            {
                throw new GoDaddyUnavailableException(call.Operation, response.StatusCode);
            }

            var body = await ReadBodyAsync(call.Operation, response.Content, limit.Token);
            return new GoDaddyHttpReply(response.StatusCode, body);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new GoDaddyUnavailableException(call.Operation, null);
        }
    }

    /// <summary>Builds the request of a call.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <returns>The request, which the caller disposes.</returns>
    private static HttpRequestMessage Build(GoDaddyConnection connection, GoDaddyCall call)
    {
        var request = new HttpRequestMessage(call.Method, new Uri(connection.BaseUri, call.PathAndQuery));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            AuthorizationScheme,
            connection.Key + ":" + connection.Secret);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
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
    /// <exception cref="GoDaddyUnexpectedReplyException">The body is longer than the limit.</exception>
    private static async Task<string> ReadBodyAsync(string operation, HttpContent content, CancellationToken ct)
    {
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
