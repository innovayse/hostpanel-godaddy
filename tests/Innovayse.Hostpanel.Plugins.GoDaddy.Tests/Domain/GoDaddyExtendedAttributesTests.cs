using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>The attributes of a registry, which the plugin cannot send to GoDaddy.</summary>
public sealed class GoDaddyExtendedAttributesTests
{
    /// <summary>No attributes is the common case, and nothing stands in the way.</summary>
    [Fact]
    public void CannotBeSent_NoAttributes_IsFalse()
    {
        Assert.False(GoDaddyExtendedAttributes.CannotBeSent(new Dictionary<string, string>()));
    }

    /// <summary>One attribute is enough to refuse, because it would otherwise be dropped without a word.</summary>
    [Fact]
    public void CannotBeSent_OneAttribute_IsTrue()
    {
        var attributes = new Dictionary<string, string> { ["companyNumber"] = "12345678" };

        Assert.True(GoDaddyExtendedAttributes.CannotBeSent(attributes));
    }
}
