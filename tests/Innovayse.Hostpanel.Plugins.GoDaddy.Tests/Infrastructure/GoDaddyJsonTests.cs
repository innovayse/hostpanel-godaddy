using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>
/// The one JSON setup reads exactly the documented spelling: camelCase names matched case sensitively and numbers that
/// must be numbers, not text.
/// </summary>
public sealed class GoDaddyJsonTests
{
    /// <summary>The names of the wire records are written in camelCase and null members are left out.</summary>
    [Fact]
    public void Write_Record_UsesCamelCaseAndLeavesNullsOut()
    {
        var text = GoDaddyJson.Write(new GoDaddyRecordWire("A", "www", null, 600, null));

        Assert.Equal("{\"type\":\"A\",\"name\":\"www\",\"ttl\":600}", text);
    }

    /// <summary>A name in another case is not the documented name, so it is not read.</summary>
    [Fact]
    public void TryRead_NameInAnotherCase_IsNotRead()
    {
        var wire = GoDaddyJson.TryRead<GoDaddyOrderWire>("{\"OrderId\":5}");

        Assert.NotNull(wire);
        Assert.Null(wire.OrderId);
    }

    /// <summary>A number sent as text is not a number, so the answer is not read as the documented shape.</summary>
    [Fact]
    public void TryRead_NumberAsText_IsNotRead()
    {
        Assert.Null(GoDaddyJson.TryRead<GoDaddyOrderWire>("{\"orderId\":\"5\"}"));
    }

    /// <summary>A list is read element by element, and a JSON null in it throws a typed error.</summary>
    [Fact]
    public void ReadList_NullElement_ThrowsATypedError()
    {
        var thrown = Assert.Throws<GoDaddyUnexpectedReplyException>(
            () => GoDaddyJson.ReadList<GoDaddyAgreementWire>(GoDaddyOperations.GetAgreements, "[null]"));

        Assert.Contains(GoDaddyOperations.GetAgreements, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A list is read whole when every element is an object.</summary>
    [Fact]
    public void ReadList_Objects_AreAllRead()
    {
        var list = GoDaddyJson.ReadList<GoDaddyAgreementWire>(
            GoDaddyOperations.GetAgreements,
            "[{\"agreementKey\":\"DNRA\"},{\"agreementKey\":\"DNPA\"}]");

        Assert.Equal(new[] { "DNRA", "DNPA" }, list.Select(agreement => agreement.AgreementKey));
    }
}
