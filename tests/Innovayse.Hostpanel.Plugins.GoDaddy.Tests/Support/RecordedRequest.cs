namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

/// <summary>One request a fake GoDaddy received, as the plugin sent it.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="PathAndQuery">The escaped path and query.</param>
/// <param name="Authorization">The authorization header as sent, scheme and parameter, or an empty text.</param>
/// <param name="Body">The body as text, or an empty text when there was none.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Host,
    string PathAndQuery,
    string Authorization,
    string Body);
