using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// Reads the state GoDaddy holds before an operation changes it. Every change starts here, so a repeat finds the work
/// already done and is answered as such, and a domain the account does not hold is told apart from a refusal.
/// </summary>
internal sealed class GoDaddyDomainLoader
{
    /// <summary>The calls to GoDaddy.</summary>
    private readonly IGoDaddyApi _api;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyDomainLoader"/> class.</summary>
    /// <param name="api">The calls to GoDaddy.</param>
    public GoDaddyDomainLoader(IGoDaddyApi api)
    {
        _api = api;
    }

    /// <summary>Reads what the account holds for a domain.</summary>
    /// <param name="raw">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The domain, or the failure: access denied for an account that is not configured, not found for a name that
    /// cannot be a domain or a domain the account does not hold, or the refusal of GoDaddy.
    /// </returns>
    public async Task<GoDaddyLoaded<GoDaddyDomainInfo>> LoadDomainAsync(
        RegistrarConnection raw,
        RegistrarDomain domain,
        CancellationToken ct)
    {
        if (GoDaddyConnection.TryCreate(raw) is not { } connection)
        {
            return GoDaddyLoaded<GoDaddyDomainInfo>.Failed(GoDaddyFailure.AccessDenied);
        }

        if (GoDaddyDomainName.TryParse(domain.Name) is not { } name)
        {
            return GoDaddyLoaded<GoDaddyDomainInfo>.Failed(GoDaddyFailure.NotFound);
        }

        var reply = await _api.GetDomainAsync(connection, name, ct);
        return reply.Failure is { } failure
            ? GoDaddyLoaded<GoDaddyDomainInfo>.Failed(failure)
            : GoDaddyLoaded<GoDaddyDomainInfo>.Found(connection, name, reply.Value);
    }

    /// <summary>Reads the DNS records GoDaddy holds for a domain.</summary>
    /// <param name="raw">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, or the failure, as for <see cref="LoadDomainAsync"/>.</returns>
    public async Task<GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>>> LoadZoneAsync(
        RegistrarConnection raw,
        RegistrarDomain domain,
        CancellationToken ct)
    {
        if (GoDaddyConnection.TryCreate(raw) is not { } connection)
        {
            return GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>>.Failed(GoDaddyFailure.AccessDenied);
        }

        if (GoDaddyDomainName.TryParse(domain.Name) is not { } name)
        {
            return GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>>.Failed(GoDaddyFailure.NotFound);
        }

        var reply = await _api.GetRecordsAsync(connection, name, ct);
        return reply.Failure is { } failure
            ? GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>>.Failed(failure)
            : GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>>.Found(connection, name, reply.Value);
    }
}
