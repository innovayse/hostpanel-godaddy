using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Domain;

/// <summary>
/// Status words are read by exact name, every word the documentation lists has a deliberate reading, and nothing that
/// merely looks like a word is accepted.
/// </summary>
public sealed class GoDaddyStatusWordsTests
{
    /// <summary>
    /// The number of status words in the <c>statuses</c> filter of <c>GET /v1/domains</c> in the published Domains v1
    /// OpenAPI file.
    /// </summary>
    private const int DocumentedWords = 225;

    /// <summary>The tables of the test hold exactly the words the documentation lists.</summary>
    [Fact]
    public void DocumentedWords_AreAllPlacedInATable()
    {
        Assert.Equal(DocumentedWords, DocumentedStatusWords.DocumentedCount);
    }

    /// <summary>The active word is active.</summary>
    [Fact]
    public void Parse_ActiveWord_IsActive()
    {
        Assert.Equal(GoDaddyDomainStatus.Active, GoDaddyStatusWords.Parse("ACTIVE"));
    }

    /// <summary>
    /// Every documented word that ends an order or takes the domain out of the account is failed, so the host stops
    /// polling for it.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [MemberData(nameof(DocumentedStatusWords.Failed), MemberType = typeof(DocumentedStatusWords))]
    public void Parse_DocumentedTerminalWord_IsFailed(string word)
    {
        Assert.Equal(GoDaddyDomainStatus.Failed, GoDaddyStatusWords.Parse(word));
    }

    /// <summary>
    /// A word GoDaddy adds later that starts with a documented terminal prefix is failed without a release, so the host
    /// stops polling for it.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("FAILED_NEW_STEP")]
    [InlineData("CANCELLED_NEW_STEP")]
    [InlineData("UPDATED_OWNERSHIP_NEW_STEP")]
    public void Parse_NewWordWithATerminalPrefix_IsFailed(string word)
    {
        Assert.Equal(GoDaddyDomainStatus.Failed, GoDaddyStatusWords.Parse(word));
    }

    /// <summary>
    /// A word that only contains a terminal prefix, or lacks its separator, is still work under way or unknown, so it
    /// is pending.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("PENDING_FAILED_NEW_STEP")]
    [InlineData("AWAITING_FAILED_NEW_STEP")]
    [InlineData("FAILEDNEW")]
    [InlineData("CANCELLEDNEW")]
    [InlineData("failed_new_step")]
    public void Parse_WordThatOnlyContainsATerminalPrefix_IsPending(string word)
    {
        Assert.Equal(GoDaddyDomainStatus.Pending, GoDaddyStatusWords.Parse(word));
    }

    /// <summary>Every other documented word is a state that can still change, so it is pending.</summary>
    /// <param name="word">The word.</param>
    [Theory]
    [MemberData(nameof(DocumentedStatusWords.Pending), MemberType = typeof(DocumentedStatusWords))]
    public void Parse_DocumentedOpenWord_IsPending(string word)
    {
        Assert.Equal(GoDaddyDomainStatus.Pending, GoDaddyStatusWords.Parse(word));
    }

    /// <summary>
    /// A word the documentation does not list, and a missing word, are pending: waiting never reports an order as done
    /// or as failed on a guess.
    /// </summary>
    /// <param name="word">The word, or null.</param>
    [Theory]
    [InlineData("SOMETHING_NEW")]
    [InlineData("PENDING_REGISTRATION")]
    [InlineData("")]
    [InlineData(null)]
    public void Parse_WordThatIsNotDocumented_IsPending(string? word)
    {
        Assert.Equal(GoDaddyDomainStatus.Pending, GoDaddyStatusWords.Parse(word));
    }

    /// <summary>A number, a comma list or another case is never read as a word of a table.</summary>
    /// <param name="word">The text.</param>
    [Theory]
    [InlineData("active")]
    [InlineData("Active")]
    [InlineData("1")]
    [InlineData("ACTIVE,FAILED_SETUP")]
    [InlineData("ACTIVE ")]
    [InlineData("failed_setup")]
    [InlineData("CANCELLED ")]
    [InlineData("reverted")]
    public void Parse_TextThatOnlyResemblesAWord_IsPending(string word)
    {
        Assert.Equal(GoDaddyDomainStatus.Pending, GoDaddyStatusWords.Parse(word));
    }
}
