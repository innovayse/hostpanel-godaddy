using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The list of the domains the account holds, one page at a time, so the host can import them. It only reads.
/// </summary>
internal sealed class GoDaddyDomainListOperations
{
    /// <summary>The calls to GoDaddy.</summary>
    private readonly IGoDaddyApi _api;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyDomainListOperations"/> class.</summary>
    /// <param name="api">The calls to GoDaddy.</param>
    public GoDaddyDomainListOperations(IGoDaddyApi api)
    {
        _api = api;
    }

    /// <summary>Lists one page of the domains of the account.</summary>
    /// <param name="context">The account and the cursor of the page wanted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The page, with the last domain of the page as the cursor of the next one until a page comes back short, or a
    /// refusal. A cursor that is not a domain name is refused and never sent. A domain that left the account (a
    /// cancelled one, one transferred out) is not listed, so it is not imported.
    /// </returns>
    public async Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        if (GoDaddyConnection.TryCreate(context.Connection) is not { } connection)
        {
            return GoDaddyOutcomes.Denied<RegistrarDomainPage>();
        }

        var marker = GoDaddyDomainName.TryParse(context.Cursor);
        if (context.Cursor is not null && marker is null)
        {
            return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var reply = await _api.ListDomainsAsync(connection, marker, GoDaddyLimits.DomainPageSize, ct);
        if (reply.Failure is { } failure)
        {
            return GoDaddyOutcomes.Refused<RegistrarDomainPage>(failure, RegistrarRefusalReason.Other);
        }

        var rows = reply.Value.Rows;
        var listed = rows
            .Where(row => row.Status != GoDaddyDomainStatus.Failed)
            .Select(row => new RegistrarListedDomain(new RegistrarDomain(row.Name.Name, row.Name.Name), row.ExpiresAt))
            .ToList();

        // A page shorter than the limit is the last one; the cursor counts every row, also the ones not listed.
        var next = rows.Count < GoDaddyLimits.DomainPageSize ? null : rows[^1].Name.Name;
        return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Done(new RegistrarDomainPage(listed, next));
    }
}
