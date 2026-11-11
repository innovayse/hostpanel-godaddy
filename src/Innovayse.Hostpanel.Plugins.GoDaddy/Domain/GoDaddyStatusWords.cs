using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// Reads the status word of a domain. The words are matched by exact name against a fixed table, never parsed into an
/// enum, because a parser would also accept numbers and comma lists. A word the table does not know means GoDaddy is
/// still working, so an order is never reported as done or failed on a guess.
/// </summary>
internal static class GoDaddyStatusWords
{
    /// <summary>The status word of a registered, active domain.</summary>
    public const string Active = "ACTIVE";

    /// <summary>The words that say an order failed or the domain was cancelled.</summary>
    private static readonly HashSet<string> FailedWords = new(StringComparer.Ordinal)
    {
        "FAILED_PRE_REGISTRATION",
        "FAILED_REGISTRATION",
        "FAILED_REGISTRATION_FIREHOSE",
        "FAILED_SETUP",
        "FAILED_TRANSFER_IN",
        "FAILED_TRANSFER_IN_BAD_STATUS",
        "FAILED_TRANSFER_IN_REGISTRY",
        "CANCELLED",
        "CANCELLED_HELD",
        "CANCELLED_REDEEMABLE",
        "CANCELLED_TRANSFER",
    };

    /// <summary>Reads a status word.</summary>
    /// <param name="word">The word GoDaddy sent, or null when it sent none.</param>
    /// <returns>Active for the active word, Failed for a word of the failed table, Pending for anything else.</returns>
    public static GoDaddyDomainStatus Parse(string? word)
    {
        if (word is null)
        {
            return GoDaddyDomainStatus.Pending;
        }

        if (string.Equals(word, Active, StringComparison.Ordinal))
        {
            return GoDaddyDomainStatus.Active;
        }

        return FailedWords.Contains(word) ? GoDaddyDomainStatus.Failed : GoDaddyDomainStatus.Pending;
    }
}
