using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>The domain names GoDaddy suggests: what is asked, and which answers are passed on.</summary>
public sealed class GoDaddySuggestionsTests
{
    /// <summary>Makes the fake GoDaddy answer every request with a list of suggested names.</summary>
    /// <param name="harness">The harness that holds the account.</param>
    /// <param name="body">The JSON body.</param>
    private static void Suggest(GoDaddyHarness harness, string body)
    {
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(HttpStatusCode.OK, body);
    }

    /// <summary>Asks for suggestions.</summary>
    /// <param name="harness">The harness that holds the account.</param>
    /// <param name="query">The search term.</param>
    /// <param name="tlds">The top level domains.</param>
    /// <param name="limit">The most names wanted.</param>
    /// <returns>The answer.</returns>
    private static Task<ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>> Ask(
        GoDaddyHarness harness,
        string query = "example",
        IReadOnlyList<string>? tlds = null,
        int limit = 5)
    {
        return harness.Plugin.GetSuggestionsAsync(
            new RegistrarSuggestionsContext(harness.Connection(), query, tlds ?? [], limit),
            CancellationToken.None);
    }

    /// <summary>The search term, the top level domains and the limit are sent as the documented query.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_Term_IsSentWithTheTopLevelDomainsAndTheLimit()
    {
        var harness = new GoDaddyHarness();
        Suggest(harness, "[]");

        var result = await Ask(harness, " example ", ["com", "net"]);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<RegistrarSuggestion>>(result.Value));
        Assert.Equal(
            "/v1/domains/suggest?query=example&tlds=com%2Cnet&limit=5",
            Assert.Single(harness.Server.Requests).PathAndQuery);
    }

    /// <summary>Without top level domains the member is left out, so GoDaddy picks its own.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_NoTopLevelDomains_LeavesTheMemberOut()
    {
        var harness = new GoDaddyHarness();
        Suggest(harness, "[]");

        await Ask(harness);

        Assert.Equal("/v1/domains/suggest?query=example&limit=5", Assert.Single(harness.Server.Requests).PathAndQuery);
    }

    /// <summary>
    /// The names are in lower case, none is twice, what is not a domain name is dropped, no more than the limit is
    /// answered, and no premium price is claimed.
    /// </summary>
    [Fact]
    public async Task GetSuggestionsAsync_Answer_IsCheckedCappedAndWithoutAPremiumPrice()
    {
        var harness = new GoDaddyHarness();
        Suggest(
            harness,
            "[{\"domain\":\"Example.COM\"},{\"domain\":\"example.com\"},{\"domain\":\"bad name\"},{\"domain\":null},"
            + "{\"domain\":\"example.net\"},{\"domain\":\"example.org\"}]");

        var result = await Ask(harness, limit: 2);

        var suggestions = Assert.IsAssignableFrom<IReadOnlyList<RegistrarSuggestion>>(result.Value);
        Assert.Equal(new[] { "example.com", "example.net" }, suggestions.Select(suggestion => suggestion.DomainName));
        Assert.All(suggestions, suggestion => Assert.Null(suggestion.PremiumPrice));
    }

    /// <summary>A blank term or a limit below one is answered with no names, and nothing is sent.</summary>
    /// <param name="query">The search term.</param>
    /// <param name="limit">The limit.</param>
    [Theory]
    [InlineData(" ", 5)]
    [InlineData("example", 0)]
    public async Task GetSuggestionsAsync_BlankTermOrNoLimit_AnswersNothingAndSendsNothing(string query, int limit)
    {
        var harness = new GoDaddyHarness();

        var result = await Ask(harness, query, limit: limit);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<RegistrarSuggestion>>(result.Value));
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>An account whose key pair is unusable is refused for access and nothing is sent.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_NoKeyPair_IsRefusedForAccess()
    {
        var harness = new GoDaddyHarness();
        var connection = harness.Connection() with { AccountName = null };
        var context = new RegistrarSuggestionsContext(connection, "example", [], 5);

        var result = await harness.Plugin.GetSuggestionsAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A refusal of GoDaddy becomes the reason of the contract.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_AccessRefused_IsRefusedForAccess()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.Forbidden,
            "{\"code\":\"ACCESS_DENIED\"}");

        var result = await Ask(harness);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>An answer that is not a list of suggestions is not GoDaddy's, so the call throws.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_AnswerThatIsNotAList_Throws()
    {
        var harness = new GoDaddyHarness();
        Suggest(harness, "{\"domain\":\"example.com\"}");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(() => Ask(harness));
    }

    /// <summary>The read changes nothing, so a repeat sends nothing that changes.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_Repeated_ChangesNothing()
    {
        var harness = new GoDaddyHarness();

        await Ask(harness);
        await Ask(harness);

        Assert.Empty(harness.Server.Changes);
    }
}
