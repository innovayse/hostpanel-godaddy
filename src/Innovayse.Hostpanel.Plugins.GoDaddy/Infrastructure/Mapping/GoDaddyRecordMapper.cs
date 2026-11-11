using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

/// <summary>
/// The one mapping between a DNS record of the host and a record of GoDaddy. The type words are matched by exact name
/// with a switch, never parsed into an enum, because a parser also accepts numbers and comma lists.
/// </summary>
internal static class GoDaddyRecordMapper
{
    /// <summary>The word of an address record.</summary>
    private const string A = "A";

    /// <summary>The word of an IPv6 address record.</summary>
    private const string Aaaa = "AAAA";

    /// <summary>The word of an alias record.</summary>
    private const string Cname = "CNAME";

    /// <summary>The word of a mail exchanger record.</summary>
    private const string Mx = "MX";

    /// <summary>The word of a text record.</summary>
    private const string Txt = "TXT";

    /// <summary>The word of a nameserver record.</summary>
    private const string Ns = "NS";

    /// <summary>Gets the word GoDaddy uses for a record type.</summary>
    /// <param name="type">The record type.</param>
    /// <returns>The word, or null for a type the plugin cannot write.</returns>
    public static string? WordOf(RegistrarDnsRecordType type)
    {
        return type switch
        {
            RegistrarDnsRecordType.A => A,
            RegistrarDnsRecordType.Aaaa => Aaaa,
            RegistrarDnsRecordType.Cname => Cname,
            RegistrarDnsRecordType.Mx => Mx,
            RegistrarDnsRecordType.Txt => Txt,
            RegistrarDnsRecordType.Ns => Ns,
            _ => null,
        };
    }

    /// <summary>Reads a record GoDaddy holds.</summary>
    /// <param name="wire">The record as GoDaddy describes it.</param>
    /// <returns>
    /// The record, or null when its type is one the contract has no member for (such as a service or an authority
    /// record) or it lacks a name or a value.
    /// </returns>
    public static RegistrarDnsRecord? FromWire(GoDaddyRecordWire wire)
    {
        var type = wire.Type switch
        {
            A => RegistrarDnsRecordType.A,
            Aaaa => RegistrarDnsRecordType.Aaaa,
            Cname => RegistrarDnsRecordType.Cname,
            Mx => RegistrarDnsRecordType.Mx,
            Txt => RegistrarDnsRecordType.Txt,
            Ns => RegistrarDnsRecordType.Ns,
            _ => (RegistrarDnsRecordType?)null,
        };
        if (type is not { } known || wire.Name is null || wire.Data is null)
        {
            return null;
        }

        var priority = known == RegistrarDnsRecordType.Mx ? wire.Priority : null;
        return new RegistrarDnsRecord(null, known, wire.Name, wire.Data, wire.Ttl ?? 0, priority);
    }

    /// <summary>Writes a record to add to a zone.</summary>
    /// <param name="record">A record of a type the plugin can write.</param>
    /// <returns>The wire record.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The type of the record cannot be written.</exception>
    public static GoDaddyRecordWire ToWire(RegistrarDnsRecord record)
    {
        return new GoDaddyRecordWire(
            WordOrThrow(record),
            record.Host,
            record.Value,
            TtlOf(record),
            PriorityOf(record));
    }

    /// <summary>Writes a record of a set that is replaced as a whole.</summary>
    /// <param name="record">A record of a type the plugin can write.</param>
    /// <returns>The wire record without the type and the name, which the address carries.</returns>
    public static GoDaddyRecordItemWire ToItem(RegistrarDnsRecord record)
    {
        return new GoDaddyRecordItemWire(record.Value, TtlOf(record), PriorityOf(record));
    }

    /// <summary>Gets the type word of a record that is about to be written.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The word.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The type of the record cannot be written.</exception>
    public static string WordOrThrow(RegistrarDnsRecord record)
    {
        return WordOf(record.Type)
            ?? throw new ArgumentOutOfRangeException(nameof(record), record.Type, "The plugin cannot write this type.");
    }

    /// <summary>Gets the time to live to send.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The time to live, or null to let GoDaddy choose when none was asked for.</returns>
    private static int? TtlOf(RegistrarDnsRecord record)
    {
        return record.Ttl > 0 ? record.Ttl : null;
    }

    /// <summary>Gets the priority to send.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The priority of a mail exchanger, null for every other type.</returns>
    private static int? PriorityOf(RegistrarDnsRecord record)
    {
        return record.Type == RegistrarDnsRecordType.Mx ? record.Priority : null;
    }
}
