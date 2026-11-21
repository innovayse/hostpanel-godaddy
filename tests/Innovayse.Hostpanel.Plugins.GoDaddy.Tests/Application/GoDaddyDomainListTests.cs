using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>The list of the domains of the account: pages, the cursor, and what is not listed.</summary>
public sealed class GoDaddyDomainListTests
{
    /// <summary>Holds a number of domains named <c>d001.com</c>, <c>d002.com</c> and so on.</summary>
    /// <param name="harness">The harness that holds the account.</param>
    /// <param name="count">How many domains.</param>
    private static void HoldMany(GoDaddyHarness harness, int count)
    {
        for (var number = 1; number <= count; number++)
        {
            harness.Hold("d" + number.ToString("000", CultureInfo.InvariantCulture) + ".com");
        }
    }

    /// <summary>Lists a page.</summary>
    /// <param name="harness">The harness that holds the account.</param>
    /// <param name="cursor">The cursor of the page, or null.</param>
    /// <returns>The answer.</returns>
    private static Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> List(
        GoDaddyHarness harness,
        string? cursor = null)
    {
        return harness.Plugin.ListDomainsAsync(
            new RegistrarDomainListContext(harness.Connection(), cursor),
            CancellationToken.None);
    }

    /// <summary>Reads the page of a successful answer.</summary>
    /// <param name="result">The answer.</param>
    /// <returns>The page.</returns>
    private static RegistrarDomainPage PageOf(ValueResult<RegistrarDomainPage, RegistrarRefusalReason> result)
    {
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        return Assert.IsType<RegistrarDomainPage>(result.Value);
    }

    /// <summary>
    /// A page shorter than the limit is the last one: every domain is listed with its reference and its expiry.
    /// </summary>
    [Fact]
    public async Task ListDomainsAsync_FewDomains_AreListedOnOnePageWithNoCursor()
    {
        var harness = new GoDaddyHarness();
        harness.Hold("beta.com");
        var alpha = harness.Hold("alpha.com");

        var page = PageOf(await List(harness));

        Assert.Null(page.NextCursor);
        Assert.Equal(new[] { "alpha.com", "beta.com" }, page.Domains.Select(domain => domain.Domain.Name));
        Assert.Equal(new[] { "alpha.com", "beta.com" }, page.Domains.Select(domain => domain.Domain.RegistrarRef));
        Assert.Equal(alpha.Expires, page.Domains[0].ExpiresAt);
        Assert.Equal("/v1/domains?limit=100", Assert.Single(harness.Server.Requests).PathAndQuery);
    }

    /// <summary>Following the cursor to the end lists every domain exactly once.</summary>
    [Fact]
    public async Task ListDomainsAsync_MoreThanAPage_FollowingTheCursorListsEveryDomainOnce()
    {
        var harness = new GoDaddyHarness();
        HoldMany(harness, 150);

        var first = PageOf(await List(harness));
        var second = PageOf(await List(harness, first.NextCursor));

        Assert.Equal("d100.com", first.NextCursor);
        Assert.Null(second.NextCursor);
        var names = first.Domains.Concat(second.Domains).Select(domain => domain.Domain.Name).ToList();
        Assert.Equal(150, names.Count);
        Assert.Equal(150, names.Distinct().Count());
        Assert.Contains(
            harness.Server.Requests,
            request => request.PathAndQuery == "/v1/domains?limit=100&marker=d100.com");
    }

    /// <summary>A page that is exactly full gives a cursor, and the page after it is empty and the last.</summary>
    [Fact]
    public async Task ListDomainsAsync_ExactlyOnePage_EndsWithAnEmptyLastPage()
    {
        var harness = new GoDaddyHarness();
        HoldMany(harness, 100);

        var first = PageOf(await List(harness));
        var second = PageOf(await List(harness, first.NextCursor));

        Assert.Equal("d100.com", first.NextCursor);
        Assert.Empty(second.Domains);
        Assert.Null(second.NextCursor);
    }

    /// <summary>
    /// A domain that left the account is not listed, so it is not imported, but it still counts toward the page, so
    /// the cursor does not stop early.
    /// </summary>
    [Fact]
    public async Task ListDomainsAsync_DomainThatLeftTheAccount_IsNotListedButTheCursorContinues()
    {
        var harness = new GoDaddyHarness();
        HoldMany(harness, 100);
        harness.Server.DomainOf("d001.com").Status = "TRANSFERRED_OUT";

        var page = PageOf(await List(harness));

        Assert.Equal(99, page.Domains.Count);
        Assert.DoesNotContain(page.Domains, domain => domain.Domain.Name == "d001.com");
        Assert.Equal("d100.com", page.NextCursor);
    }

    /// <summary>A cursor that is not a domain name is refused and nothing is sent.</summary>
    [Fact]
    public async Task ListDomainsAsync_CursorThatIsNotADomainName_IsRefusedAndNothingIsSent()
    {
        var harness = new GoDaddyHarness();

        var result = await List(harness, "not a domain");

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>An account whose key pair is unusable is refused for access and nothing is sent.</summary>
    [Fact]
    public async Task ListDomainsAsync_NoKeyPair_IsRefusedForAccess()
    {
        var harness = new GoDaddyHarness();
        var context = new RegistrarDomainListContext(harness.Connection() with { AccountName = null }, null);

        var result = await harness.Plugin.ListDomainsAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A refusal of GoDaddy becomes the reason of the contract.</summary>
    [Fact]
    public async Task ListDomainsAsync_AccessRefused_IsRefusedForAccess()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.Forbidden,
            "{\"code\":\"ACCESS_DENIED\"}");

        var result = await List(harness);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>A row whose name is not a domain name is not GoDaddy's answer, so the call throws.</summary>
    [Fact]
    public async Task ListDomainsAsync_RowWithoutAUsableName_Throws()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.OK,
            "[{\"domain\":\"bad name\",\"status\":\"ACTIVE\"}]");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(() => List(harness));
    }

    /// <summary>A row whose name is an internationalized one in punycode is a domain name and is listed as it is.</summary>
    [Fact]
    public async Task ListDomainsAsync_PunycodeRow_IsListedAsItIs()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.OK,
            "[{\"domain\":\"xn--bcher-kva.example\",\"status\":\"ACTIVE\"}]");

        var page = PageOf(await List(harness));

        Assert.Equal("xn--bcher-kva.example", Assert.Single(page.Domains).Domain.Name);
    }

    /// <summary>A row whose name is an internationalized one in Unicode is listed in its punycode form.</summary>
    [Fact]
    public async Task ListDomainsAsync_UnicodeRow_IsListedInPunycode()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.OK,
            "[{\"domain\":\"b\u00fccher.example\",\"status\":\"ACTIVE\"}]");

        var page = PageOf(await List(harness));

        Assert.Equal("xn--bcher-kva.example", Assert.Single(page.Domains).Domain.Name);
    }

    /// <summary>A row with no domain name at all is not GoDaddy's answer, so the call throws and lists none.</summary>
    [Fact]
    public async Task ListDomainsAsync_RowWithNoNameAtAll_Throws()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.OK,
            "[{\"domain\":\"alpha.com\",\"status\":\"ACTIVE\"},{\"status\":\"ACTIVE\"}]");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(() => List(harness));
    }

    /// <summary>The list changes nothing, so a repeat sends nothing that changes.</summary>
    [Fact]
    public async Task ListDomainsAsync_Repeated_ChangesNothing()
    {
        var harness = new GoDaddyHarness();
        harness.Hold("alpha.com");

        await List(harness);
        await List(harness);

        Assert.Empty(harness.Server.Changes);
    }
}
