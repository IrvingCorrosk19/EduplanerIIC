namespace SchoolManager.Services.Helpers;

public static class AcademicYearRules
{
    public const string StatusActivo = "Activo";
    public const string StatusPlanificado = "Planificado";
    public const string StatusCerrado = "Cerrado";

    public static string NormalizeName(string? name) => (name ?? string.Empty).Trim();

    public static bool DatesAreValid(DateTime start, DateTime end) => end.Date > start.Date;

    public static bool IsClosed(DateTime? closedAt) => closedAt.HasValue;

    public static string StatusLabel(bool isActive, DateTime? closedAt)
    {
        if (closedAt.HasValue) return StatusCerrado;
        if (isActive) return StatusActivo;
        return StatusPlanificado;
    }

    public static bool NameConflicts(string candidate, Guid? excludeId, IEnumerable<(Guid Id, string Name)> existing)
    {
        var normalized = NormalizeName(candidate);
        if (string.IsNullOrEmpty(normalized))
            return true;

        foreach (var item in existing)
        {
            if (excludeId.HasValue && item.Id == excludeId.Value)
                continue;
            if (string.Equals(NormalizeName(item.Name), normalized, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool CanEnroll(bool isActive, DateTime? closedAt) => !closedAt.HasValue;
}
