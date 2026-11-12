using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// What an operation reads from GoDaddy before it changes anything: the checked account, the checked domain name and
/// what the account holds for it, or the failure that stopped the read. The failure and the value are taken from the
/// <see cref="GoDaddyReply{T}"/> it wraps, so that shape is written once.
/// </summary>
/// <typeparam name="T">What was read.</typeparam>
internal sealed class GoDaddyLoaded<T>
    where T : class
{
    /// <summary>The checked account, or null when the read failed.</summary>
    private readonly GoDaddyConnection? _connection;

    /// <summary>The checked domain name, or null when the read failed.</summary>
    private readonly GoDaddyDomainName? _name;

    /// <summary>What GoDaddy answered, or why the read was refused.</summary>
    private readonly GoDaddyReply<T> _reply;

    /// <summary>Initializes a new instance of the <see cref="GoDaddyLoaded{T}"/> class.</summary>
    /// <param name="connection">The checked account, or null.</param>
    /// <param name="name">The checked domain name, or null.</param>
    /// <param name="reply">What GoDaddy answered, or why the read was refused.</param>
    private GoDaddyLoaded(GoDaddyConnection? connection, GoDaddyDomainName? name, GoDaddyReply<T> reply)
    {
        _connection = connection;
        _name = name;
        _reply = reply;
    }

    /// <summary>Gets why the read failed, or null when it worked.</summary>
    public GoDaddyFailure? Failure => _reply.Failure;

    /// <summary>Gets the checked account. Ask only after <see cref="Failure"/> turned out to be null.</summary>
    /// <exception cref="InvalidOperationException">The read failed.</exception>
    public GoDaddyConnection Connection => _connection ?? throw NothingLoaded();

    /// <summary>Gets the checked domain name. Ask only after <see cref="Failure"/> turned out to be null.</summary>
    /// <exception cref="InvalidOperationException">The read failed.</exception>
    public GoDaddyDomainName Name => _name ?? throw NothingLoaded();

    /// <summary>Gets what was read. Ask only after <see cref="Failure"/> turned out to be null.</summary>
    /// <exception cref="InvalidOperationException">The read failed.</exception>
    public T Value => _reply.Value;

    /// <summary>Builds the result of a read that worked.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="name">The checked domain name.</param>
    /// <param name="value">What was read.</param>
    /// <returns>The result.</returns>
    public static GoDaddyLoaded<T> Found(GoDaddyConnection connection, GoDaddyDomainName name, T value)
    {
        return new GoDaddyLoaded<T>(connection, name, GoDaddyReply<T>.Answered(value));
    }

    /// <summary>Builds the result of a read that failed.</summary>
    /// <param name="failure">Why it failed.</param>
    /// <returns>The result.</returns>
    public static GoDaddyLoaded<T> Failed(GoDaddyFailure failure)
    {
        return new GoDaddyLoaded<T>(null, null, GoDaddyReply<T>.Refused(failure));
    }

    /// <summary>Builds the exception for a member asked of a result that holds nothing.</summary>
    /// <returns>The exception.</returns>
    private static InvalidOperationException NothingLoaded()
    {
        return new InvalidOperationException("The read failed, so there is nothing loaded.");
    }
}
