using System.Net;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

/// <summary>
/// What a refused call says in the parts the plugin may act on: the HTTP status, the structured error code and the
/// paths of the fields it names. GoDaddy's message text is not here on purpose, because it can echo what the caller
/// sent in the request.
/// </summary>
/// <param name="Status">The HTTP status of the answer.</param>
/// <param name="Code">The error code, or null when the answer carries none or one of an unexpected shape.</param>
/// <param name="FieldPaths">
/// The paths of the fields the error names, such as <c>contactRegistrant.nameFirst</c>.
/// </param>
internal sealed record GoDaddyError(HttpStatusCode Status, string? Code, IReadOnlyList<string> FieldPaths);
