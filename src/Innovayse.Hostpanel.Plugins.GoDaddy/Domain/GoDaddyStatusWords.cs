using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// Reads the status word of a domain. The words are matched by exact name against fixed tables, never parsed into an
/// enum, because a parser would also accept numbers and comma lists. The documented list of status words for a domain
/// has 225 entries. One is the active word. Twenty-two end the life of an order or take the domain out of the account,
/// so they are the failed table. All the others (pending work, waiting for the owner, held, locked, parked, suspended
/// and so on) can still change, so they are pending. A word the documentation does not list is pending too: waiting is
/// the one answer that never reports an order as done or as failed on a guess, and the host stops polling when its own
/// limit is reached.
/// </summary>
internal static class GoDaddyStatusWords
{
    /// <summary>The status word of a registered, active domain.</summary>
    public const string Active = "ACTIVE";

    /// <summary>
    /// The words that end an order or take the domain away: a failed registration, setup, redemption or transfer, a
    /// cancellation, a domain that was reverted, confiscated, reassigned after expiry, transferred out, or whose
    /// ownership moved to another account.
    /// </summary>
    private static readonly HashSet<string> FailedWords = new(StringComparer.Ordinal)
    {
        "FAILED_BACKORDER_CAPTURE",
        "FAILED_DROP_IMMEDIATE_THEN_ADD",
        "FAILED_PRE_REGISTRATION",
        "FAILED_REDEMPTION",
        "FAILED_REDEMPTION_REPORT",
        "FAILED_REGISTRATION",
        "FAILED_REGISTRATION_FIREHOSE",
        "FAILED_RESTORATION_REDEMPTION_MOCK",
        "FAILED_SETUP",
        "FAILED_TRANSFER_IN",
        "FAILED_TRANSFER_IN_BAD_STATUS",
        "FAILED_TRANSFER_IN_REGISTRY",
        "CANCELLED",
        "CANCELLED_HELD",
        "CANCELLED_REDEEMABLE",
        "CANCELLED_TRANSFER",
        "CONFISCATED",
        "EXPIRED_REASSIGNED",
        "REVERTED",
        "TRANSFERRED_OUT",
        "UPDATED_OWNERSHIP",
        "UPDATED_OWNERSHIP_HELD",
    };

    /// <summary>Reads a status word.</summary>
    /// <param name="word">The word GoDaddy sent, or null when it sent none.</param>
    /// <returns>
    /// Active for the active word, Failed for a word of the failed table, Pending for anything else, including a word
    /// that is not documented.
    /// </returns>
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
