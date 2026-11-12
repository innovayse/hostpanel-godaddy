using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>Every failure of GoDaddy has its reason in the contract, and a value that is no failure has none.</summary>
public sealed class GoDaddyOutcomesTests
{
    /// <summary>The reason of the contract each failure becomes.</summary>
    private static readonly Dictionary<GoDaddyFailure, RegistrarRefusalReason> Expected = new()
    {
        [GoDaddyFailure.DomainUnavailable] = RegistrarRefusalReason.DomainUnavailable,
        [GoDaddyFailure.TldNotSupported] = RegistrarRefusalReason.TldNotSupported,
        [GoDaddyFailure.ContactInvalid] = RegistrarRefusalReason.ContactInvalid,
        [GoDaddyFailure.NameserverInvalid] = RegistrarRefusalReason.NameserverInvalid,
        [GoDaddyFailure.EppCodeInvalid] = RegistrarRefusalReason.EppCodeInvalid,
        [GoDaddyFailure.InsufficientFunds] = RegistrarRefusalReason.InsufficientFunds,
        [GoDaddyFailure.AccessDenied] = RegistrarRefusalReason.AccessDenied,
        [GoDaddyFailure.InvalidRequest] = RegistrarRefusalReason.Other,
        [GoDaddyFailure.NotFound] = RegistrarRefusalReason.Other,
        [GoDaddyFailure.StateConflict] = RegistrarRefusalReason.Other,
        [GoDaddyFailure.ConsentAddressMissing] = RegistrarRefusalReason.Other,
    };

    /// <summary>Each failure becomes the reason of the contract that names it, and none is left out.</summary>
    [Fact]
    public void ReasonOf_EveryFailure_IsTheReasonOfTheContract()
    {
        Assert.Equal(Enum.GetValues<GoDaddyFailure>().Length, Expected.Count);
        Assert.All(
            Expected,
            pair => Assert.Equal(pair.Value, GoDaddyOutcomes.ReasonOf(pair.Key, RegistrarRefusalReason.Other)));
    }

    /// <summary>A rejected body means what the operation that sent it says it means.</summary>
    [Fact]
    public void ReasonOf_InvalidRequest_IsWhatTheOperationSays()
    {
        Assert.Equal(
            RegistrarRefusalReason.DnsRecordInvalid,
            GoDaddyOutcomes.ReasonOf(GoDaddyFailure.InvalidRequest, RegistrarRefusalReason.DnsRecordInvalid));
    }

    /// <summary>A value that is not a failure is not mapped to a reason by a silent default: it throws.</summary>
    [Fact]
    public void ReasonOf_ValueThatIsNoFailure_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => GoDaddyOutcomes.ReasonOf((GoDaddyFailure)99, RegistrarRefusalReason.Other));
    }
}
