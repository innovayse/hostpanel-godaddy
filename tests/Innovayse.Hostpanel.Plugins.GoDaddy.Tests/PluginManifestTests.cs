using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>The locales the manifest must translate every text into.</summary>
    private static readonly string[] Locales = ["en", "ru", "hy"];

    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest as it is written in the repository.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        var text = RepositoryFiles.ReadText(RepositoryFiles.ProjectFolder + "/plugin.json");
        return JsonSerializer.Deserialize<PluginManifest>(text, Options)
            ?? throw new InvalidOperationException("The manifest is empty.");
    }

    /// <summary>
    /// Lists the texts a manifest points at: every label and every description or placeholder that is a key.
    /// </summary>
    /// <param name="manifest">The manifest.</param>
    /// <returns>The keys the locales must define.</returns>
    private static List<string> ReferencedKeys(PluginManifest manifest)
    {
        return manifest.GetSettings()
            .SelectMany(setting => new[] { setting.Label, setting.Description })
            .OfType<string>()
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// The manifest declares version 2, a registrar plugin owned by Innovayse, and the id the plugin names.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2RegistrarPluginOwnedByInnovayse()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Registrar, manifest.Type);
        Assert.Equal(GoDaddyRegistrarPlugin.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest promises the operations, the list of the domains and the suggestions, and nothing else, and the
    /// class implements exactly that.
    /// </summary>
    [Fact]
    public void Manifest_PromisesOnlyWhatThePluginImplements()
    {
        var manifest = Load();
        var plugin = typeof(GoDaddyRegistrarPlugin);

        Assert.Equal(
            new[]
            {
                PluginCapabilities.RegistrarOperations,
                PluginCapabilities.RegistrarDomainList,
                PluginCapabilities.RegistrarSuggestions,
            },
            manifest.Capabilities.ToArray());
        Assert.True(typeof(IRegistrarOperationsPlugin).IsAssignableFrom(plugin));
        Assert.True(typeof(IRegistrarDomainListPlugin).IsAssignableFrom(plugin));
        Assert.True(typeof(IRegistrarSuggestionsPlugin).IsAssignableFrom(plugin));
        Assert.False(typeof(IRegistrarEmailForwardingPlugin).IsAssignableFrom(plugin));
        Assert.False(typeof(IRegistrarDnsManagementPlugin).IsAssignableFrom(plugin));
        Assert.False(typeof(IRegistrarWhoisPlugin).IsAssignableFrom(plugin));
        Assert.False(typeof(IRegistrarChildNameserversPlugin).IsAssignableFrom(plugin));
        Assert.False(typeof(IRegistrarDnssecPlugin).IsAssignableFrom(plugin));
        Assert.False(typeof(IRegistrarRestorePlugin).IsAssignableFrom(plugin));
        Assert.False(typeof(IRegistrarBalancePlugin).IsAssignableFrom(plugin));
    }

    /// <summary>
    /// The plugin uses members that arrived with the SDK 3.11.0 contract (the agreement, the role contacts, the list
    /// and the suggestions) and is built on SDK 3.19.0, so it asks for host 0.12.0, the first release that ships it.
    /// </summary>
    [Fact]
    public void Manifest_AsksForAHostThatKnowsTheNewMembers()
    {
        Assert.Equal("0.12.0", Load().MinHostVersion);
        Assert.Equal("3.19.0", Load().SdkPackageVersion);
    }

    /// <summary>The entry point names the plugin class.</summary>
    [Fact]
    public void Manifest_EntryPointIsThePluginClass()
    {
        var type = typeof(GoDaddyRegistrarPlugin).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(GoDaddyRegistrarPlugin), type);
    }

    /// <summary>
    /// The plugin has the one public constructor the host activates, with the services the host always hands over.
    /// </summary>
    [Fact]
    public void Plugin_HasOnePublicConstructorThatTakesTheHostServices()
    {
        var constructor = Assert.Single(typeof(GoDaddyRegistrarPlugin).GetConstructors());

        var parameters = constructor.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
        Assert.Equal(
            new[] { typeof(IConfiguration), typeof(ILogger<GoDaddyRegistrarPlugin>), typeof(IPanelTransport) },
            parameters);
    }

    /// <summary>
    /// The settings are the ones the host maps to the connection: the key pair as secrets, the address and the mode.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheSettingsTheHostMapsToTheConnection()
    {
        var settings = Load().GetSettings().ToDictionary(setting => setting.Key);

        Assert.Equal(
            new[]
            {
                GoDaddyConfigKeys.ApiKey,
                GoDaddyConfigKeys.ApiSecret,
                GoDaddyConfigKeys.ConsentAddress,
                GoDaddyConfigKeys.TestMode,
            },
            settings.Keys);
        Assert.Equal(PluginSettingType.Secret, settings["api_username"].Type);
        Assert.Equal(PluginSettingType.Secret, settings["api_key"].Type);
        Assert.Equal(PluginSettingType.Text, settings["client_ip"].Type);
        Assert.Equal(PluginSettingType.Boolean, settings["test_mode"].Type);
        Assert.True(settings["api_username"].Required);
        Assert.True(settings["api_key"].Required);
        Assert.True(settings["client_ip"].Required);
        Assert.False(settings["test_mode"].Required);
        Assert.Equal(GoDaddyConfigKeys.TestModeDefault.ToString().ToLowerInvariant(), settings["test_mode"].Default);
    }

    /// <summary>
    /// The help of the API key tells the admin, in every language, that GoDaddy opens the Domains API only to accounts
    /// with enough domains, so a refusal for that reason is not mistaken for a wrong key.
    /// </summary>
    [Fact]
    public void Manifest_ApiKeyHelpNamesTheAccountSizeLimit()
    {
        var locales = Load().Locales;

        Assert.Contains("enough domains", locales["en"]["setting.apiKey.help"], StringComparison.Ordinal);
        Assert.Contains("достаточным числом доменов", locales["ru"]["setting.apiKey.help"], StringComparison.Ordinal);
        Assert.Contains("բավարար թվով դոմեններ", locales["hy"]["setting.apiKey.help"], StringComparison.Ordinal);
    }

    /// <summary>
    /// The settings declare which member of the connection each one fills, so the host builds the connection from
    /// them whatever they are called. The address the registrar has allow-listed is the client address.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheConnectionRoleOfEverySetting()
    {
        var roles = Load().GetSettings().ToDictionary(setting => setting.Key, setting => setting.ConnectionRole);

        Assert.Equal(RegistrarConnectionRole.AccountName, roles["api_username"]);
        Assert.Equal(RegistrarConnectionRole.ApiKey, roles["api_key"]);
        Assert.Equal(RegistrarConnectionRole.ClientIp, roles["client_ip"]);
        Assert.Equal(RegistrarConnectionRole.TestMode, roles["test_mode"]);
        Assert.Equal(4, roles.Count);
    }

    /// <summary>Every label and help text the manifest points at is written in English, Russian and Armenian.</summary>
    [Fact]
    public void Manifest_EveryReferencedTextIsDefinedInEveryLocale()
    {
        var manifest = Load();
        var keys = ReferencedKeys(manifest);

        Assert.NotEmpty(keys);
        foreach (var locale in Locales)
        {
            var texts = manifest.Locales[locale];
            Assert.All(
                keys,
                key => Assert.False(string.IsNullOrWhiteSpace(texts.GetValueOrDefault(key)), locale + ": " + key));
        }
    }

    /// <summary>A locale holds no text the manifest does not point at, so no translation is left behind.</summary>
    [Fact]
    public void Manifest_NoLocaleHoldsATextNothingPointsAt()
    {
        var manifest = Load();
        var keys = ReferencedKeys(manifest).Order(StringComparer.Ordinal).ToList();

        foreach (var locale in Locales)
        {
            Assert.Equal(keys, manifest.Locales[locale].Keys.Order(StringComparer.Ordinal).ToList());
        }
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(GoDaddyRegistrarPlugin).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The assembly has no version.");

        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>The plugin is built against the SDK the pin names, and the pin is one exact version.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstThePinnedSdk()
    {
        var reference = typeof(GoDaddyRegistrarPlugin).Assembly
            .GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");
        var packages = RepositoryFiles.ReadText("Directory.Packages.props");

        Assert.Equal(3, reference.Version?.Major);
        var pin = "<PackageVersion Include=\"Hostpanel.Sdk\" Version=\"[3.19.0]\" />";
        Assert.Contains(pin, packages, StringComparison.Ordinal);
    }
}
