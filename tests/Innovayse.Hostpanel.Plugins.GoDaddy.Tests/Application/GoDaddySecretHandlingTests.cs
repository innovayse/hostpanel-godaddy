using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>
/// The key pair, the authorization code and the personal data of a contact reach GoDaddy and nothing else: not an
/// address, not a log line, not an exception, not a printed record.
/// </summary>
public sealed class GoDaddySecretHandlingTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>The authorization code the tests send. Made up.</summary>
    private const string EppCode = "EPP-SECRET-8080";

    /// <summary>Personal data of the contact the tests send. Made up.</summary>
    private static readonly string[] PersonalData =
    [
        "jane.doe@example.test",
        "1 Example Street",
        "Example City",
        "+1.5550100",
        "Example Trading",
    ];

    /// <summary>
    /// Runs registrations, transfers and changes, successful and refused, with a chosen failure mode.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>A task that completes when every operation was run, whatever it answered.</returns>
    private static async Task RunBusyDayAsync(GoDaddyHarness harness)
    {
        var connection = harness.Connection();
        var domain = harness.DomainOf(Name);
        var contact = FakeContacts.Host();
        await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(connection, Name, 1, true, false, ["ns1.example.net"], contact),
            CancellationToken.None);
        await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(connection, "second.com", 1, false, false, [], contact),
            CancellationToken.None);
        await harness.Plugin.TransferAsync(
            new RegistrarTransferContext(connection, "moved.com", EppCode, false, contact),
            CancellationToken.None);
        await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(connection, domain, FakeContacts.Host("Max", "Mustermann", "max@example.test")),
            CancellationToken.None);
        await harness.Plugin.GetEppCodeAsync(new RegistrarDomainContext(connection, domain), CancellationToken.None);
    }

    /// <summary>
    /// No request carries the key, the secret or the code outside the authorization header and the body it belongs to.
    /// </summary>
    [Fact]
    public async Task Requests_KeyAndSecret_AreOnlyInTheAuthorizationHeader()
    {
        var harness = new GoDaddyHarness();

        await RunBusyDayAsync(harness);

        Assert.NotEmpty(harness.Server.Requests);
        Assert.All(harness.Server.Requests, request =>
        {
            Assert.DoesNotContain(GoDaddyHarness.Key, request.PathAndQuery + request.Body, StringComparison.Ordinal);
            Assert.DoesNotContain(GoDaddyHarness.Secret, request.PathAndQuery + request.Body, StringComparison.Ordinal);
            Assert.DoesNotContain(EppCode, request.PathAndQuery, StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// No log line, whatever the answers were, carries a key, a secret, a code or a detail of a contact.
    /// </summary>
    /// <param name="status">The HTTP status the fake gives to every change, or zero for the fake's own answers.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(422)]
    [InlineData(403)]
    [InlineData(409)]
    public async Task Logs_AfterABusyDay_CarryNoSecretAndNoPersonalData(int status)
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        if (status != 0)
        {
            var echo = string.Join(' ', PersonalData) + " " + EppCode + " " + GoDaddyHarness.Secret;
            harness.Server.Interceptor = request => request.Method == HttpMethod.Get
                ? null
                : ScriptedHandler.Reply(
                    (HttpStatusCode)status,
                    "{\"code\":\"INVALID_BODY\",\"message\":\"" + echo + "\"}");
        }

        await RunBusyDayAsync(harness);

        var forbidden = PersonalData
            .Concat([EppCode, GoDaddyHarness.Key, GoDaddyHarness.Secret, "Jane", "Doe"])
            .ToList();
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.All(
                forbidden,
                secret => Assert.DoesNotContain(secret, entry.Message, StringComparison.Ordinal)));
    }

    /// <summary>The message of an exception names the operation and the status and never the body.</summary>
    [Fact]
    public async Task Exceptions_AfterAServerError_CarryNoBody()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.InternalServerError,
            string.Join(' ', PersonalData) + " " + EppCode);

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => harness.Plugin.TransferAsync(
                new RegistrarTransferContext(harness.Connection(), "moved.com", EppCode, false, FakeContacts.Host()),
                CancellationToken.None));

        Assert.All(PersonalData, item => Assert.DoesNotContain(item, thrown.Message, StringComparison.Ordinal));
        Assert.DoesNotContain(EppCode, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(EppCode, thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The records the plugin builds print without a secret, a code, the address of the buyer or a detail of a contact.
    /// </summary>
    [Fact]
    public void ToString_RecordsThatHoldSecrets_HideSecretsAndPersonalData()
    {
        var contact = FakeContacts.Host();
        var consent = new GoDaddyConsent(GoDaddyHarness.Now, "203.0.113.10", ["DNRA"]);
        var witness = new GoDaddyConsentWitness(GoDaddyHarness.Now, "203.0.113.10");
        var domain = GoDaddyDomainName.TryParse(Name) ?? throw new InvalidOperationException("Not a domain name.");
        var transfer = new GoDaddyTransfer(domain, EppCode, 1, false, FakeContacts.Roles(contact), consent);
        var info = new GoDaddyDomainInfo(
            domain,
            GoDaddyDomainStatus.Active,
            null,
            false,
            false,
            true,
            [],
            EppCode,
            contact,
            contact,
            contact,
            contact);
        var wire = GoDaddyContactMapper.ToWire(contact);
        var call = new GoDaddyCall(
            GoDaddyOperations.TransferIn,
            HttpMethod.Post,
            "/v1/domains/example.com/transfer",
            EppCode + contact.Email);
        var reply = new GoDaddyHttpReply(HttpStatusCode.OK, contact.Email + EppCode);
        var consentWire = new GoDaddyConsentWire("t", "a", []);
        var transferWire = new GoDaddyTransferWire(EppCode, consentWire, wire, wire, wire, wire, 1, false, false);
        var domainWire = new GoDaddyDomainWire("ACTIVE", null, null, null, null, null, EppCode, wire, wire, wire, wire);

        foreach (var printed in new object[]
        {
            transfer, info, wire, call, reply, transferWire, domainWire, consent, witness,
        })
        {
            RegistrarContract.AssertHidesSecrets(
                printed,
                [EppCode, .. PersonalData, "Jane", "Doe", "203.0.113.10"]);
        }
    }

    /// <summary>The printed form of every result of the plugin hides the secrets the host fed in.</summary>
    [Fact]
    public async Task Results_OfARegistrationAndAContactRead_HideTheSecretsWhenPrinted()
    {
        var harness = new GoDaddyHarness();
        var contact = FakeContacts.Host();
        var registered = await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(harness.Connection(), Name, 1, false, false, [], contact),
            CancellationToken.None);
        var read = await harness.Plugin.GetContactAsync(harness.ContextOf(Name), CancellationToken.None);

        RegistrarContract.AssertHidesSecrets(registered, GoDaddyHarness.Key, GoDaddyHarness.Secret);
        RegistrarContract.AssertHidesSecrets(read, [.. PersonalData, GoDaddyHarness.Key, GoDaddyHarness.Secret]);
        Assert.Equal(PanelOperationOutcome.Succeeded, registered.Outcome);
    }
}
