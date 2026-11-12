using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>An error body, in GoDaddy's JSON. The message is not read: it can echo what the caller sent.</summary>
/// <param name="Code">The error code.</param>
/// <param name="Fields">The fields the error names; an element can be the JSON null and is then left out.</param>
internal sealed record GoDaddyErrorWire(string? Code, IReadOnlyList<GoDaddyErrorFieldWire?>? Fields)
{
    /// <summary>Prints the record without its fields.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Code = ").Append(Code);
        return true;
    }
}
