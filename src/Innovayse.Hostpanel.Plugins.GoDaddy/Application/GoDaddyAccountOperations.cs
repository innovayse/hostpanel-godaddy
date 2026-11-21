using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The operation about the account itself: whether the host can reach GoDaddy with the saved key pair.
/// </summary>
internal sealed class GoDaddyAccountOperations
{
    /// <summary>The calls to GoDaddy.</summary>
    private readonly IGoDaddyApi _api;

    /// <summary>Where a failed test is recorded, by exception type only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyAccountOperations"/> class.</summary>
    /// <param name="api">The calls to GoDaddy.</param>
    /// <param name="logger">Where a failed test is recorded.</param>
    public GoDaddyAccountOperations(IGoDaddyApi api, ILogger logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>
    /// Tests the connection. A GoDaddy that cannot be reached is the answer this operation exists to give, so it is an
    /// outcome here and not an exception; a cancelled call still throws.
    /// </summary>
    /// <param name="context">The account to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Connected when GoDaddy accepts the key pair, not configured when the key pair is missing or the test mode and
    /// the address disagree, authentication failed when GoDaddy refuses the key pair, otherwise unreachable. The
    /// consent address is not needed: listing a domain records no agreement.
    /// </returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        if (GoDaddyConnection.TryCreate(context.Connection) is not { } connection)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var reply = await _api.ListDomainsAsync(connection, null, GoDaddyLimits.ConnectionProbeSize, ct);
            if (reply.Failure is null)
            {
                return PanelConnectionTestResult.Connected(null, null);
            }

            return PanelConnectionTestResult.Failed(
                reply.Failure == GoDaddyFailure.AccessDenied
                    ? PanelConnectionOutcome.AuthenticationFailed
                    : PanelConnectionOutcome.Unreachable);
        }
        catch (Exception exception) when (exception is GoDaddyUnavailableException
            or GoDaddyUnexpectedReplyException)
        {
            // Only the type is logged: it already says what went wrong, and nothing else may reach the log line.
            _logger.LogWarning("The GoDaddy connection test failed with {ExceptionType}.", exception.GetType().Name);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }
}
