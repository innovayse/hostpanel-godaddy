using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>Status words are read by exact name; nothing that merely looks like one is accepted.</summary>
public sealed class GoDaddyStatusWordsTests
{
    /// <summary>The active word is active.</summary>
    [Fact]
    public void Parse_ActiveWord_IsActive()
    {
        Assert.Equal(GoDaddyDomainStatus.Active, GoDaddyStatusWords.Parse("ACTIVE"));
    }

    /// <summary>The words of a failed order or a cancelled domain are failed.</summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("FAILED_REGISTRATION")]
    [InlineData("FAILED_TRANSFER_IN")]
    [InlineData("FAILED_SETUP")]
    [InlineData("CANCELLED")]
    [InlineData("CANCELLED_TRANSFER")]
    public void Parse_FailedWord_IsFailed(string word)
    {
        Assert.Equal(GoDaddyDomainStatus.Failed, GoDaddyStatusWords.Parse(word));
    }

    /// <summary>A word of the pending kind, a word nobody knows and a missing word are all pending.</summary>
    /// <param name="word">The word, or null.</param>
    [Theory]
    [InlineData("PENDING_REGISTRATION")]
    [InlineData("AWAITING_TRANSFER_IN_AUTH")]
    [InlineData("SOMETHING_NEW")]
    [InlineData(null)]
    public void Parse_PendingOrUnknownWord_IsPending(string? word)
    {
        Assert.Equal(GoDaddyDomainStatus.Pending, GoDaddyStatusWords.Parse(word));
    }

    /// <summary>A number, a comma list or another case is never read as a word of the table.</summary>
    /// <param name="word">The text.</param>
    [Theory]
    [InlineData("active")]
    [InlineData("Active")]
    [InlineData("1")]
    [InlineData("ACTIVE,FAILED_SETUP")]
    [InlineData("ACTIVE ")]
    [InlineData("failed_setup")]
    public void Parse_TextThatOnlyResemblesAWord_IsPending(string word)
    {
        Assert.Equal(GoDaddyDomainStatus.Pending, GoDaddyStatusWords.Parse(word));
    }
}
