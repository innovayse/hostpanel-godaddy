namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

/// <summary>A clock that shows the moment a test chose, so the stamp of a consent can be asserted.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    /// <summary>The moment the clock shows.</summary>
    private readonly DateTimeOffset _now;

    /// <summary>Initializes a new instance of the <see cref="ManualTimeProvider"/> class.</summary>
    /// <param name="now">The moment the clock shows.</param>
    public ManualTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }
}
