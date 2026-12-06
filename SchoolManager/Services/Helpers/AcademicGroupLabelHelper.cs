namespace SchoolManager.Services.Helpers;

/// <summary>
/// Etiqueta de grupo distinguible por grado y jornada (p. ej. "7° A - Matutina").
/// </summary>
public static class AcademicGroupLabelHelper
{
    public static string Format(string? gradeName, string? groupName, string? shiftName)
    {
        var grade = (gradeName ?? "").Trim();
        var group = (groupName ?? "").Trim();
        var shift = (shiftName ?? "").Trim();

        var left = string.IsNullOrEmpty(grade)
            ? group
            : string.IsNullOrEmpty(group) ? grade : $"{grade} {group}";

        if (string.IsNullOrEmpty(shift))
            return string.IsNullOrEmpty(left) ? "Grupo" : left;

        return string.IsNullOrEmpty(left) ? shift : $"{left} · {shift}";
    }

    /// <summary>
    /// Clave inequívoca para filtrar (grado + grupo + jornada). Distingue
    /// «7° A · Matutina» de «7° A · Vespertina» aunque el nombre del grupo sea el mismo.
    /// </summary>
    public static string FilterKey(Guid? gradeId, Guid? groupId, Guid? shiftId)
    {
        if (groupId is null || groupId == Guid.Empty)
            return "Sin asignar";

        var grade = (gradeId ?? Guid.Empty).ToString("N");
        var group = groupId.Value.ToString("N");
        var shift = (shiftId ?? Guid.Empty).ToString("N");
        return $"{grade}|{group}|{shift}";
    }
}
