namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// The keys of the settings declared in <c>plugin.json</c>, written once. The host builds the connection of every call
/// from them; the plugin reads them itself only for the status check, which has no connection to take them from.
/// </summary>
internal static class GoDaddyConfigKeys
{
    /// <summary>The API key of the key pair. It arrives in the connection as the account name.</summary>
    public const string ApiKey = "api_username";

    /// <summary>The API secret of the key pair. It arrives in the connection as the API key. Secret.</summary>
    public const string ApiSecret = "api_key";

    /// <summary>The address recorded with the agreements as the one that accepted them.</summary>
    public const string ConsentAddress = "client_ip";

    /// <summary>The switch that sends every call to the OTE test environment.</summary>
    public const string TestMode = "test_mode";

    /// <summary>The test mode switch while the admin has not saved one, as <c>plugin.json</c> declares it.</summary>
    public const bool TestModeDefault = false;
}
