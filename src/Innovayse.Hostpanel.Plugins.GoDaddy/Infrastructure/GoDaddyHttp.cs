using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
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

    /// <summary>The host's transport, the only way the plugin reaches GoDaddy.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The bounded send and read the SDK provides, on the clock the deadline runs on.</summary>
    private readonly PluginHttp _http;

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
        _http = new PluginHttp(time);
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
        var started = _time.GetTimestamp();
        try
        {
            // The client is not disposed: the host owns the connection pool behind it.
            var client = _transport.CreateClient();
            using var request = Build(connection, call, requestId);
            using var response = await _http.SendAsync(client, request, Remaining(started), ct);
            PluginHttp.EnsureFinalHost(response, connection.BaseUri);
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

            var bytes = await _http.ReadBoundedAsync(
                response,
                GoDaddyLimits.MaxResponseBytes,
                Remaining(started),
                ct);
            return new GoDaddyHttpReply(response.StatusCode, Encoding.UTF8.GetString(bytes));
        }
        catch (PluginHttpException exception)
        {
            throw Translate(exception, call.Operation, requestId);
        }
    }

    /// <summary>Works out how much of the deadline of the call is left.</summary>
    /// <param name="started">The timestamp of the clock when the call began.</param>
    /// <returns>The time left, never less than one tick, so a spent deadline fails the next step as a timeout.</returns>
    private TimeSpan Remaining(long started)
    {
        var left = _deadline - _time.GetElapsedTime(started);
        return left > TimeSpan.Zero ? left : TimeSpan.FromTicks(1);
    }

    /// <summary>Maps the fault of the SDK's HTTP helper to the plugin's own error, in this one place.</summary>
    /// <param name="exception">The fault; its message has no address, query or header.</param>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="requestId">The tracking id of the call.</param>
    /// <returns>The exception to throw, without the fault as its cause.</returns>
    private static Exception Translate(PluginHttpException exception, string operation, string requestId)
    {
        return exception.Fault switch
        {
            PluginHttpFault.TooLarge => new GoDaddyUnexpectedReplyException(
                operation,
                "the answer is longer than the limit"),
            PluginHttpFault.UnexpectedHost => new GoDaddyUnexpectedReplyException(
                operation,
                "the answer did not come from the API host"),
            PluginHttpFault.TimedOut => new GoDaddyUnavailableException(
                operation,
                GoDaddyUnavailableKind.Timeout,
                null,
                requestId),
            _ => new GoDaddyUnavailableException(operation, GoDaddyUnavailableKind.Unreachable, null, requestId),
        };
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
}
