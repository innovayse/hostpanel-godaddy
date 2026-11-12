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
    public Task<GoDaddyLoaded<GoDaddyDomainInfo>> LoadDomainAsync(
        RegistrarConnection raw,
        RegistrarDomain domain,
        CancellationToken ct)
    {
        return LoadAsync(raw, domain, (connection, name) => _api.GetDomainAsync(connection, name, ct));
    }

    /// <summary>Reads every DNS record GoDaddy holds for a domain.</summary>
    /// <param name="raw">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, or the failure, as for <see cref="LoadDomainAsync"/>.</returns>
    public Task<GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>>> LoadZoneAsync(
        RegistrarConnection raw,
        RegistrarDomain domain,
        CancellationToken ct)
    {
        return LoadAsync(raw, domain, (connection, name) => _api.GetRecordsAsync(connection, name, ct));
    }

    /// <summary>Reads the DNS records GoDaddy holds for one set of a domain: one type and name.</summary>
    /// <param name="raw">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="like">A record that names the set by its type and name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records of the set, or the failure, as for <see cref="LoadDomainAsync"/>.</returns>
    public Task<GoDaddyLoaded<IReadOnlyList<RegistrarDnsRecord>>> LoadRecordSetAsync(
        RegistrarConnection raw,
        RegistrarDomain domain,
        RegistrarDnsRecord like,
        CancellationToken ct)
    {
        return LoadAsync(raw, domain, (connection, name) => _api.GetRecordSetAsync(connection, name, like, ct));
    }

    /// <summary>Checks the account and the name, and then reads what the account holds with the given call.</summary>
    /// <typeparam name="T">What the call reads.</typeparam>
    /// <param name="raw">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="read">Reads from GoDaddy with the checked account and the checked name.</param>
    /// <returns>What was read, or the failure.</returns>
    private static async Task<GoDaddyLoaded<T>> LoadAsync<T>(
        RegistrarConnection raw,
        RegistrarDomain domain,
        Func<GoDaddyConnection, GoDaddyDomainName, Task<GoDaddyReply<T>>> read)
        where T : class
    {
        if (GoDaddyConnection.TryCreate(raw) is not { } connection)
        {
            return GoDaddyLoaded<T>.Failed(GoDaddyFailure.AccessDenied);
        }

        if (GoDaddyDomainName.TryParse(domain.Name) is not { } name)
        {
            return GoDaddyLoaded<T>.Failed(GoDaddyFailure.NotFound);
        }

        var reply = await read(connection, name);
        return reply.Failure is { } failure
            ? GoDaddyLoaded<T>.Failed(failure)
            : GoDaddyLoaded<T>.Found(connection, name, reply.Value);
    }
}
