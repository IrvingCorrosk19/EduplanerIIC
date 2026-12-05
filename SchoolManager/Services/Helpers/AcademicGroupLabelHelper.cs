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
}
