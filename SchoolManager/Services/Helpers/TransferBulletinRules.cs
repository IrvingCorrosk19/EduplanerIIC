namespace SchoolManager.Services.Helpers;

/// <summary>
/// Boletín de un estudiante trasladado. Cada trimestre usa el grupo donde quedó cerrado.
/// Si el traslado ocurre dentro del trimestre, Dirección valida una sola nota. No se promedian los parciales.
/// </summary>
public static class TransferBulletinRules
{
    public readonly record struct Slot(string Trimester, string Group, decimal? Final);
    public readonly record struct Validation(string Trimester, decimal Official);

    public static TransferBulletin Resolve(string subject, IReadOnlyList<Slot> slots, IReadOnlyList<Validation> validations)
    {
        var officials = new List<decimal>();
        var blocks = new List<string>();
        foreach (var trimester in slots.GroupBy(s => s.Trimester, StringComparer.OrdinalIgnoreCase))
        {
            var groups = trimester.Select(s => s.Group).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (groups.Count <= 1)
            {
                var final = trimester.Select(s => s.Final).FirstOrDefault(v => v.HasValue);
                if (final is decimal value)
                    officials.Add(value);
                else
                    blocks.Add($"{subject} {trimester.Key}: {groups.FirstOrDefault() ?? "sin grupo"} sin nota. No hay nota trimestral oficial respaldada.");
                continue;
            }

            var match = validations.FirstOrDefault(v => string.Equals(v.Trimester, trimester.Key, StringComparison.OrdinalIgnoreCase));
            if (validations.Any(v => string.Equals(v.Trimester, trimester.Key, StringComparison.OrdinalIgnoreCase)))
                officials.Add(match.Official);
            else
            {
                var origin = trimester.First(s => string.Equals(s.Group, groups[0], StringComparison.OrdinalIgnoreCase));
                var destination = trimester.First(s => string.Equals(s.Group, groups[1], StringComparison.OrdinalIgnoreCase));
                blocks.Add($"{subject} {trimester.Key}: origen {groups[0]} ({Format(origin.Final)}) y destino {groups[1]} ({Format(destination.Final)})");
            }
        }

        if (blocks.Count == 0)
            return new TransferBulletin(false, null, officials);
        return new TransferBulletin(true, RehabilitationRules.BulletinBlockedReason + " " + string.Join("; ", blocks) + ".", officials);
    }

    private static string Format(decimal? grade) => grade?.ToString("0.0") ?? "sin nota";
}

public sealed record TransferBulletin(bool Blocked, string? Reason, IReadOnlyList<decimal> Officials);
