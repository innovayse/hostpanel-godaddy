using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The domain names GoDaddy suggests for a search term. A suggestion is not a promise that the name is free: the host
/// checks the availability of a name itself before it sells it.
/// </summary>
internal sealed class GoDaddySuggestionsOperations
{
    /// <summary>The calls to GoDaddy.</summary>
    private readonly IGoDaddyApi _api;

    /// <summary>Initializes a new instance of the <see cref="GoDaddySuggestionsOperations"/> class.</summary>
    /// <param name="api">The calls to GoDaddy.</param>
    public GoDaddySuggestionsOperations(IGoDaddyApi api)
    {
        _api = api;
    }

    /// <summary>Asks GoDaddy for names that match a search term.</summary>
    /// <param name="context">The account, the search term, the top level domains and the limit.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// At most the limit of names in lower case, none twice and none that is not a domain name, or a refusal. A blank
    /// term or a limit below one is answered with no names and nothing is sent.
    /// </returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>> GetSuggestionsAsync(
        RegistrarSuggestionsContext context,
        CancellationToken ct)
    {
        if (GoDaddyConnection.TryCreate(context.Connection) is not { } connection)
        {
            return GoDaddyOutcomes.Denied<IReadOnlyList<RegistrarSuggestion>>();
        }

        if (string.IsNullOrWhiteSpace(context.Query) || context.Limit < GoDaddyLimits.MinLength)
        {
            return Answer([]);
        }

        var reply = await _api.GetSuggestionsAsync(connection, context.Query.Trim(), context.Tlds, context.Limit, ct);
        if (reply.Failure is { } failure)
        {
            return GoDaddyOutcomes.Refused<IReadOnlyList<RegistrarSuggestion>>(failure, RegistrarRefusalReason.Other);
        }

        var names = reply.Value
            .Select(GoDaddyDomainName.TryParse)
            .OfType<GoDaddyDomainName>()
            .Select(name => name.Name)
            .Distinct(StringComparer.Ordinal)
            .Take(context.Limit)
            .Select(name => new RegistrarSuggestion(name, null))
            .ToList();
        return Answer(names);
    }

    /// <summary>Builds the answer of a list of suggestions.</summary>
    /// <param name="suggestions">The suggestions.</param>
    /// <returns>The answer.</returns>
    private static ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason> Answer(
        IReadOnlyList<RegistrarSuggestion> suggestions)
    {
        return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Done(suggestions);
    }
}
