using System.Net;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

/// <summary>
/// Reads the parts of an error answer the plugin may act on. The message text is never read, and a code of an
/// unexpected shape is dropped, so nothing that echoes the caller can reach a decision or a log line.
/// </summary>
internal static class GoDaddyErrorReader
{
    /// <summary>The longest error code the plugin accepts, in characters.</summary>
    private const int MaxCodeLength = 64;

    /// <summary>The most field paths the plugin reads from one error.</summary>
    private const int MaxPaths = 20;

    /// <summary>The longest field path the plugin accepts, in characters.</summary>
    private const int MaxPathLength = 200;

    /// <summary>Reads an error answer.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body as text; it may be anything when the answer is not GoDaddy's.</param>
    /// <returns>The status, the code when it is shaped like one, and the field paths.</returns>
    public static GoDaddyError Read(HttpStatusCode status, string body)
    {
        var wire = GoDaddyJson.TryRead<GoDaddyErrorWire>(body);
        var code = wire?.Code is { } text && IsCode(text) ? text : null;
        var paths = (wire?.Fields ?? [])
            .OfType<GoDaddyErrorFieldWire>()
            .Select(field => field.Path)
            .OfType<string>()
            .Where(path => path.Length is >= GoDaddyLimits.MinLength and <= MaxPathLength)
            .Take(MaxPaths)
            .ToList();
        return new GoDaddyError(status, code, paths);
    }

    /// <summary>Tells whether a text is shaped like one of GoDaddy's error codes.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True for 1 to 64 upper case letters, digits and underscores, starting with a letter.</returns>
    private static bool IsCode(string text)
    {
        return text.Length is >= GoDaddyLimits.MinLength and <= MaxCodeLength
            && char.IsAsciiLetterUpper(text[0])
            && text.All(IsCodeCharacter);
    }

    /// <summary>Tells whether a character can be in an error code after its first letter.</summary>
    /// <param name="character">The character.</param>
    /// <returns>True for an upper case letter, a digit or an underscore.</returns>
    private static bool IsCodeCharacter(char character)
    {
        return char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character) || character == '_';
    }
}
