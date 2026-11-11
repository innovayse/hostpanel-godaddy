namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

/// <summary>The body of a change to the settings of a domain, in GoDaddy's JSON; a null member is not sent.</summary>
/// <param name="Locked">The registrar lock.</param>
/// <param name="NameServers">The complete list of nameservers.</param>
/// <param name="RenewAuto">The automatic renewal.</param>
internal sealed record GoDaddyDomainChangeWire(bool? Locked, IReadOnlyList<string>? NameServers, bool? RenewAuto);
