using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>The answer to a call that reads something.</summary>
/// <typeparam name="T">What the call reads.</typeparam>
internal sealed class GoDaddyReply<T>
    where T : class
{
    /// <summary>What the call read, or null when GoDaddy refused.</summary>
    private readonly T? _value;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyReply{T}"/> class.</summary>
    /// <param name="value">What the call read, or null when it was refused.</param>
    /// <param name="failure">Why GoDaddy refused, or null when it answered.</param>
    private GoDaddyReply(T? value, GoDaddyFailure? failure)
    {
        _value = value;
        Failure = failure;
    }

    /// <summary>Gets why GoDaddy refused, or null when it answered.</summary>
    public GoDaddyFailure? Failure { get; }

    /// <summary>Gets what the call read. Ask only after <see cref="Failure"/> turned out to be null.</summary>
    /// <exception cref="InvalidOperationException">The call was refused, so it read nothing.</exception>
    public T Value => _value ?? throw new InvalidOperationException("A refused call read nothing.");

    /// <summary>Builds the reply of a call GoDaddy answered.</summary>
    /// <param name="value">What it read.</param>
    /// <returns>The reply.</returns>
    public static GoDaddyReply<T> Answered(T value)
    {
        return new GoDaddyReply<T>(value, null);
    }

    /// <summary>Builds the reply of a call GoDaddy refused.</summary>
    /// <param name="failure">Why it refused.</param>
    /// <returns>The reply.</returns>
    public static GoDaddyReply<T> Refused(GoDaddyFailure failure)
    {
        return new GoDaddyReply<T>(null, failure);
    }
}
