using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>The only two hosts the plugin talks to, one for each environment.</summary>
internal static class GoDaddyEndpoints
{
    /// <summary>The host of the live API.</summary>
    public const string ProductionHost = "api.godaddy.com";

    /// <summary>The host of the OTE test API.</summary>
    public const string OteHost = "api.ote-godaddy.com";

    /// <summary>Gets the host an environment talks to.</summary>
    /// <param name="environment">The environment.</param>
    /// <returns>The host name, without a scheme.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="environment"/> is not a defined value.</exception>
    public static string HostOf(GoDaddyEnvironment environment)
    {
        return environment switch
        {
            GoDaddyEnvironment.Production => ProductionHost,
            GoDaddyEnvironment.Ote => OteHost,
            _ => throw new ArgumentOutOfRangeException(nameof(environment), environment, "Not a GoDaddy environment."),
        };
    }
}
