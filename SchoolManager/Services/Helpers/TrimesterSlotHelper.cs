using SchoolManager.Models;

namespace SchoolManager.Services.Helpers;

/// <summary>
/// Identifica el slot académico 0/1/2 a partir del nombre o del <c>Order</c> del trimestre.
/// Acepta I/II/III, 1T/2T/3T y alias equivalentes. No renombra datos.
/// </summary>
public static class TrimesterSlotHelper
{
    public static int? SlotFromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var t = name.Trim().ToUpperInvariant();
        if (t is "1T" or "T1" or "I" or "1" or "PRIMERO" or "1RO" or "1ER")
            return 0;
        if (t is "2T" or "T2" or "II" or "2" or "SEGUNDO" or "2DO")
            return 1;
        if (t is "3T" or "T3" or "III" or "3" or "TERCERO" or "3RO" or "3ER")
            return 2;

        if (!t.Contains("TRIMESTRE", StringComparison.OrdinalIgnoreCase))
            return null;

        if (t.Contains("III", StringComparison.Ordinal) || t.Contains("TERCER", StringComparison.OrdinalIgnoreCase))
            return 2;
        if (t.Contains("II", StringComparison.Ordinal) || t.Contains("SEGUNDO", StringComparison.OrdinalIgnoreCase))
            return 1;
        if (t.Contains('I') || t.Contains("PRIMER", StringComparison.OrdinalIgnoreCase))
            return 0;

        return null;
    }

    public static int? SlotFromOrder(int order) =>
        order is >= 1 and <= 3 ? order - 1 : null;

    public static bool SameSlot(string? a, string? b) =>
        SlotFromName(a) is int sa && SlotFromName(b) is int sb && sa == sb;

    public static Trimester? Resolve(IEnumerable<Trimester> trimesters, string? requestedName)
    {
        var list = trimesters as IList<Trimester> ?? trimesters.ToList();
        if (list.Count == 0)
            return null;

        var exact = list.FirstOrDefault(t =>
            string.Equals(t.Name, requestedName, StringComparison.OrdinalIgnoreCase));
        if (exact != null)
            return exact;

        var slot = SlotFromName(requestedName);
        if (slot == null)
            return null;

        return list.FirstOrDefault(t =>
            SlotFromOrder(t.Order) == slot || SlotFromName(t.Name) == slot);
    }

    public static decimal? LookupBySlot(
        IReadOnlyDictionary<(Guid StudentId, string Trimestre), decimal?> notas,
        Guid studentId,
        int slot)
    {
        foreach (var kv in notas)
        {
            if (kv.Key.StudentId == studentId && SlotFromName(kv.Key.Trimestre) == slot)
                return kv.Value;
        }

        return null;
    }
}
