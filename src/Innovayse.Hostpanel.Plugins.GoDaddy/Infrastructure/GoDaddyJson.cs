using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;

/// <summary>
/// The one JSON setup of the plugin. GoDaddy's names are camelCase and the wire records name their members in
/// PascalCase, so the web defaults map one to the other; a member that is null is not written.
/// </summary>
internal static class GoDaddyJson
{
    /// <summary>The serializer options, shared by every read and write.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Writes a value as the body of a call.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="value">The value. It can carry personal data.</param>
    /// <returns>The JSON text.</returns>
    public static string Write<T>(T value)
    {
        return JsonSerializer.Serialize(value, Options);
    }

    /// <summary>Reads a body that may or may not be JSON of the expected shape.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="body">The body as text.</param>
    /// <returns>The value, or null when the body is not JSON of that shape or is the JSON null.</returns>
    public static T? TryRead<T>(string body)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Reads the body of an answer that GoDaddy must give in the documented shape.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body as text.</param>
    /// <returns>The value.</returns>
    /// <exception cref="GoDaddyUnexpectedReplyException">The body is not JSON of that shape.</exception>
    public static T Read<T>(string operation, string body)
        where T : class
    {
        return TryRead<T>(body)
            ?? throw new GoDaddyUnexpectedReplyException(operation, "the answer is not JSON of the documented shape");
    }
}
