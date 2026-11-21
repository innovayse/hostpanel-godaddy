using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The GoDaddy domain registrar plugin: the entry point named in <c>plugin.json</c>. It implements the domain
/// operations of <see cref="IRegistrarOperationsPlugin"/> and hands each one to the class that owns it. It is the one
/// place that composes the Infrastructure client, since the host builds the plugin from its configuration and the
/// transport it passes in.
/// </summary>
/// <remarks>
/// <para>
/// One plugin serves one GoDaddy account, which arrives in every call as a <see cref="RegistrarConnection"/>; the
/// plugin keeps no state between calls. A refusal, a domain the account does not hold and an operation GoDaddy lacks
/// are outcomes. The plugin throws only when it does not know what happened. The key, the secret, the authorization
/// code, the contact and GoDaddy's own sentences never reach a result, a log line or an exception message.
/// </para>
/// <para>
/// GoDaddy's Domains API has no e-mail forwarding, no DNS management switch and no WHOIS lookup, and the calls for
/// child nameservers, DNSSEC and restore need the customer id of the account, which the connection does not carry, so
/// the optional interfaces for those are not implemented and the manifest does not declare their capabilities. It
/// implements <see cref="IRegistrarDomainListPlugin"/> and <see cref="IRegistrarSuggestionsPlugin"/>.
/// </para>
/// <para>
/// It implements <see cref="IPluginStatus"/>, so the Integrations page shows the connection test run with the saved
/// settings, with a sentence of its own for a missing consent address and for an account GoDaddy does not open the
/// Domains API to.
/// </para>
/// </remarks>
public sealed class GoDaddyRegistrarPlugin : RegistrarProviderBase,
    IRegistrarOperationsPlugin,
    IRegistrarDomainListPlugin,
    IRegistrarSuggestionsPlugin,
    IPluginStatus
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "godaddy";

    /// <summary>The operations that sell a domain.</summary>
    private readonly GoDaddyOrderOperations _orders;

    /// <summary>The operations that change or read the settings of a domain.</summary>
    private readonly GoDaddySettingsOperations _settings;

    /// <summary>The DNS operations.</summary>
    private readonly GoDaddyDnsOperations _dns;

    /// <summary>The operation about the account.</summary>
    private readonly GoDaddyAccountOperations _account;

    /// <summary>The list of the domains of the account.</summary>
    private readonly GoDaddyDomainListOperations _domainList;

    /// <summary>The domain names GoDaddy suggests.</summary>
    private readonly GoDaddySuggestionsOperations _suggestions;

    /// <summary>Initializes the plugin; the host builds it from its configuration and its transport.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the API client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches GoDaddy.</param>
    public GoDaddyRegistrarPlugin(
        IConfiguration configuration,
        ILogger<GoDaddyRegistrarPlugin> logger,
        IPanelTransport transport)
        : this(configuration, logger, transport, GoDaddyLimits.ResponseDeadline, TimeProvider.System)
    {
    }

    /// <summary>Initializes the plugin with the deadline and the clock chosen by the caller.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the API client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches GoDaddy.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    /// <param name="time">The clock that stamps the consent and runs the deadline of a call.</param>
    internal GoDaddyRegistrarPlugin(
        IConfiguration configuration,
        ILogger<GoDaddyRegistrarPlugin> logger,
        IPanelTransport transport,
        TimeSpan deadline,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        var api = new GoDaddyApiClient(new GoDaddyHttp(transport, deadline, time), logger);
        var loader = new GoDaddyDomainLoader(api);
        _orders = new GoDaddyOrderOperations(api, loader, time);
        _settings = new GoDaddySettingsOperations(api, loader);
        _dns = new GoDaddyDnsOperations(api, loader);
        _account = new GoDaddyAccountOperations(api, logger);
        _domainList = new GoDaddyDomainListOperations(api);
        _suggestions = new GoDaddySuggestionsOperations(api);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        return _orders.CheckAvailabilityAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        return _orders.RegisterAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        return _orders.TransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        return _orders.RenewAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _orders.CheckDomainActiveAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The Domains v1 API this plugin calls has no call that cancels an incoming transfer. Domains v2 has one, the post
    /// to <c>/v2/customers/{customerId}/domains/{domain}/transferInCancel</c>, but it needs the customer id of the
    /// account (a UUID that is not the shopper number), which the connection the host passes does not carry. So the
    /// operation is not supported.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> CancelTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _settings.InitiateOutgoingTransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _settings.GetEppCodeAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        return _settings.SetNameserversAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _settings.SetAutoRenewAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A domain already in the wanted state is answered as applied. A change is not supported: the published Domains v1
    /// file has no call that buys or cancels privacy for a domain the account holds, and the v2 call needs the customer
    /// id of the account, which the connection the host passes does not carry. Privacy is bought with the registration
    /// or the transfer, through the documented <c>privacy</c> flag of their bodies.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _settings.SetWhoisPrivacyAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _settings.SetRegistrarLockAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _settings.GetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        return _settings.SetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _dns.GetDnsRecordsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        return _dns.AddDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        return _dns.UpdateDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        return _dns.DeleteDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// GoDaddy's Domains API has no price list for the top level domains, so it is not supported.
    /// </remarks>
    public Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        return Task.FromResult(ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        return _domainList.ListDomainsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>> GetSuggestionsAsync(
        RegistrarSuggestionsContext context,
        CancellationToken ct)
    {
        return _suggestions.GetSuggestionsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        return _account.TestConnectionAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads the saved settings (the status check has no connection to take them from) and runs the connection test,
    /// the read of one domain, with them. The detail never carries the key, the secret or a word GoDaddy wrote.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        var testMode = bool.TryParse(GetConfig(GoDaddyConfigKeys.TestMode), out var saved)
            ? saved
            : GoDaddyConfigKeys.TestModeDefault;
        var connection = new RegistrarConnection(
            GetConfig(GoDaddyConfigKeys.ApiKey),
            GetConfig(GoDaddyConfigKeys.ApiSecret),
            null,
            GetConfig(GoDaddyConfigKeys.ConsentAddress),
            testMode);
        var test = await TestConnectionAsync(new RegistrarTestConnectionContext(connection), ct);
        return GoDaddyStatusReports.From(test, connection);
    }
}
