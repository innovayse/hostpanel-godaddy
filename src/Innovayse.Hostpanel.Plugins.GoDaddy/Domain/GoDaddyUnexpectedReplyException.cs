namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// The answer is not what GoDaddy's API documents: too long, not JSON, or a confirmation without the member that proves
/// the work was done. What happened is not known, so the plugin throws and the host retries. The message names the
/// operation and a fixed reason, never the response body, which can carry personal data.
/// </summary>
internal sealed class GoDaddyUnexpectedReplyException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="GoDaddyUnexpectedReplyException"/> class.</summary>
    /// <param name="operation">The name of the operation, one of the documented operation constants.</param>
    /// <param name="reason">A fixed phrase of the plugin that says what was wrong.</param>
    public GoDaddyUnexpectedReplyException(string operation, string reason)
        : base($"GoDaddy's answer to {operation} is not what the API documents: {reason}.")
    {
        Operation = operation;
    }

    /// <summary>Gets the name of the operation whose answer was not understood.</summary>
    public string Operation { get; }
}
