using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// Reads the status word of a domain. The words are matched by exact name, or by a documented terminal prefix, never
/// parsed into an enum, because a parser would also accept numbers and comma lists. The full list of 225 words is the
/// <c>statuses</c> filter of <c>GET /v1/domains</c> in the published Domains v1 OpenAPI file. One is the active word.
/// A word that starts with <c>FAILED_</c>, <c>CANCELLED_</c> or <c>UPDATED_OWNERSHIP_</c>, and the words
/// <c>CANCELLED</c>, <c>CONFISCATED</c>, <c>EXPIRED_REASSIGNED</c>, <c>REVERTED</c>, <c>TRANSFERRED_OUT</c> and
/// <c>UPDATED_OWNERSHIP</c>, end the life of an order or take the domain out of the account, so they are failed; a new
/// <c>FAILED_</c> word is terminal without a release. All the others (pending work, waiting for the owner, held,
/// locked, parked, suspended and so on, including the <c>PENDING_FAILED_</c> words, which are steps of work still
/// under way) can still change, so they are pending. A word the file does not list is pending too: waiting is the one
/// answer that never reports an order as done or as failed on a guess, and the host stops polling when its own limit
/// is reached.
/// </summary>
internal static class GoDaddyStatusWords
{
    /// <summary>The status word of a registered, active domain.</summary>
    public const string Active = "ACTIVE";

    /// <summary>
    /// The prefixes of the words that end an order or take the domain away: a failed registration, setup, redemption
    /// or transfer, a cancellation, or an ownership that moved to another account.
    /// </summary>
    private static readonly string[] FailedPrefixes = ["FAILED_", "CANCELLED_", "UPDATED_OWNERSHIP_"];

    /// <summary>
    /// The words that end an order or take the domain away and have no longer word beside them: a cancellation, a
    /// domain that was confiscated, reassigned after expiry, reverted, transferred out, or whose ownership moved.
    /// </summary>
    private static readonly HashSet<string> FailedWords = new(StringComparer.Ordinal)
    {
        "CANCELLED",
        "CONFISCATED",
        "EXPIRED_REASSIGNED",
        "REVERTED",
        "TRANSFERRED_OUT",
        "UPDATED_OWNERSHIP",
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

        return IsTerminal(word) ? GoDaddyDomainStatus.Failed : GoDaddyDomainStatus.Pending;
    }

    /// <summary>Tells whether a word ends an order or takes the domain away.</summary>
    /// <param name="word">The word, compared by ordinal characters.</param>
    /// <returns>True for a word of the failed table or one that starts with a failed prefix.</returns>
    private static bool IsTerminal(string word)
    {
        return FailedWords.Contains(word)
            || FailedPrefixes.Any(prefix => word.StartsWith(prefix, StringComparison.Ordinal));
    }
}
