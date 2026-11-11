using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

/// <summary>
/// The rules about DNS records in one place: which records the plugin can write, when two records are the same, and how
/// a set of records changes. GoDaddy edits a zone one set at a time, the set being every record of one type and name,
/// and has no id for a single record, so a record is found by its type, name and value.
/// </summary>
internal static class GoDaddyDnsRecords
{
    /// <summary>The highest priority of an MX record.</summary>
    private const int MaxPriority = 65535;

    /// <summary>
    /// Tells whether the plugin can write records of a type. A service record needs a port and a weight, which the
    /// contract has no member for.
    /// </summary>
    /// <param name="type">The record type.</param>
    /// <returns>True for A, AAAA, CNAME, MX, TXT and NS.</returns>
    public static bool IsSupported(RegistrarDnsRecordType type)
    {
        return type is RegistrarDnsRecordType.A
            or RegistrarDnsRecordType.Aaaa
            or RegistrarDnsRecordType.Cname
            or RegistrarDnsRecordType.Mx
            or RegistrarDnsRecordType.Txt
            or RegistrarDnsRecordType.Ns;
    }

    /// <summary>Tells whether a record is one the plugin can send.</summary>
    /// <param name="record">The record.</param>
    /// <returns>
    /// True for a supported type, a valid name, a value, a TTL of zero or more and, for MX, a priority.
    /// </returns>
    public static bool IsAcceptable(RegistrarDnsRecord record)
    {
        return IsSupported(record.Type)
            && GoDaddyHostName.IsRecordName(record.Host)
            && !string.IsNullOrWhiteSpace(record.Value)
            && record.Ttl >= 0
            && (record.Type != RegistrarDnsRecordType.Mx || record.Priority is >= 0 and <= MaxPriority);
    }

    /// <summary>Tells whether two records belong to the same set: the same type and the same name.</summary>
    /// <param name="first">The first record.</param>
    /// <param name="second">The second record.</param>
    /// <returns>True when type and name agree; the name ignores case.</returns>
    public static bool InSameSet(RegistrarDnsRecord first, RegistrarDnsRecord second)
    {
        return first.Type == second.Type && string.Equals(first.Host, second.Host, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells whether two records are the same record: the same set and the same value.</summary>
    /// <param name="first">The first record.</param>
    /// <param name="second">The second record.</param>
    /// <returns>
    /// True when the set agrees and the value agrees. A text record is compared exactly; the other values ignore case
    /// and a trailing dot. A mail exchanger also needs the same priority.
    /// </returns>
    public static bool Same(RegistrarDnsRecord first, RegistrarDnsRecord second)
    {
        if (!InSameSet(first, second))
        {
            return false;
        }

        if (first.Type == RegistrarDnsRecordType.Mx && first.Priority != second.Priority)
        {
            return false;
        }

        return first.Type == RegistrarDnsRecordType.Txt
            ? string.Equals(first.Value, second.Value, StringComparison.Ordinal)
            : string.Equals(Plain(first.Value), Plain(second.Value), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells whether a record the registrar holds already has the content that was asked for.</summary>
    /// <param name="held">The record the registrar holds.</param>
    /// <param name="wanted">The record that was asked for. A TTL of zero means any TTL.</param>
    /// <returns>True when it is the same record and the TTL agrees or was not asked for.</returns>
    public static bool Satisfies(RegistrarDnsRecord held, RegistrarDnsRecord wanted)
    {
        return Same(held, wanted) && (wanted.Ttl == 0 || held.Ttl == wanted.Ttl);
    }

    /// <summary>Picks the records of one set.</summary>
    /// <param name="records">The records of the zone.</param>
    /// <param name="like">A record of the set.</param>
    /// <returns>The records with the same type and name, in their order.</returns>
    public static List<RegistrarDnsRecord> SetOf(IEnumerable<RegistrarDnsRecord> records, RegistrarDnsRecord like)
    {
        return records.Where(record => InSameSet(record, like)).ToList();
    }

    /// <summary>Builds the set that results from changing one record of it.</summary>
    /// <param name="set">The set as the registrar holds it.</param>
    /// <param name="current">The record to replace.</param>
    /// <param name="updated">The record to put in its place, of the same set.</param>
    /// <returns>
    /// The set with the current record replaced in its place. When the updated content is already in the set, the
    /// current record is only removed, so the set never holds the same record twice.
    /// </returns>
    public static List<RegistrarDnsRecord> Replace(
        IEnumerable<RegistrarDnsRecord> set,
        RegistrarDnsRecord current,
        RegistrarDnsRecord updated)
    {
        var members = set.ToList();
        var placed = members.Any(record => !Same(record, current) && Satisfies(record, updated));
        var result = new List<RegistrarDnsRecord>();
        foreach (var record in members)
        {
            if (!Same(record, current))
            {
                result.Add(record);
            }
            else if (!placed)
            {
                result.Add(updated);
                placed = true;
            }
        }

        return result;
    }

    /// <summary>Builds the set that results from removing one record of it.</summary>
    /// <param name="set">The set as the registrar holds it.</param>
    /// <param name="removed">The record to remove.</param>
    /// <returns>The remaining records, in their order.</returns>
    public static List<RegistrarDnsRecord> Without(IEnumerable<RegistrarDnsRecord> set, RegistrarDnsRecord removed)
    {
        return set.Where(record => !Same(record, removed)).ToList();
    }

    /// <summary>Puts a record value in the form two values are compared in.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The value without surrounding white space or a trailing dot.</returns>
    private static string Plain(string value)
    {
        return value.Trim().TrimEnd('.');
    }
}
