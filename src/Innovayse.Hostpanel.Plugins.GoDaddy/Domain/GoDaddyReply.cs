using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>The answer to a call that changes something and answers nothing else.</summary>
internal sealed class GoDaddyReply
{
    /// <summary>The reply of a change GoDaddy accepted.</summary>
    public static readonly GoDaddyReply Accepted = new(null);

    /// <summary>Initializes a new instance of the <see cref="GoDaddyReply"/> class.</summary>
    /// <param name="failure">Why GoDaddy refused, or null when it accepted.</param>
    private GoDaddyReply(GoDaddyFailure? failure)
    {
        Failure = failure;
    }

    /// <summary>Gets why GoDaddy refused, or null when it accepted.</summary>
    public GoDaddyFailure? Failure { get; }

    /// <summary>Builds the reply of a change GoDaddy refused.</summary>
    /// <param name="failure">Why it refused.</param>
    /// <returns>The reply.</returns>
    public static GoDaddyReply Refused(GoDaddyFailure failure)
    {
        return new GoDaddyReply(failure);
    }
}
