namespace SchoolManager.Services.Helpers;

public enum EnrollmentOperation
{
    NewIntake,
    Renewal,
    ChangePlacement
}

public sealed class EnrollmentActiveAssignment
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public Guid? AcademicYearId { get; init; }
    public Guid GradeId { get; init; }
    public Guid GroupId { get; init; }
    public Guid? ShiftId { get; init; }
    public bool IsActive { get; init; }
}

public static class EnrollmentPlacementRules
{
    public static string? ValidateDestinationYear(
        Guid yearSchoolId,
        Guid operatorSchoolId,
        DateTime? closedAt)
    {
        if (yearSchoolId != operatorSchoolId)
            return "El año lectivo no pertenece al colegio del operador.";
        if (closedAt.HasValue)
            return "No se puede matricular en un año lectivo cerrado.";
        return null;
    }

    public static string? ValidateCatalogScope(
        Guid? gradeSchoolId,
        Guid? groupSchoolId,
        Guid? shiftSchoolId,
        Guid operatorSchoolId,
        Guid gradeId,
        Guid groupId)
    {
        if (gradeId == Guid.Empty || groupId == Guid.Empty)
            return "Debe indicar grado y grupo con identificadores reales.";
        if (gradeSchoolId.HasValue && gradeSchoolId.Value != operatorSchoolId)
            return "El grado no pertenece al colegio.";
        if (groupSchoolId.HasValue && groupSchoolId.Value != operatorSchoolId)
            return "El grupo no pertenece al colegio.";
        if (shiftSchoolId.HasValue && shiftSchoolId.Value != operatorSchoolId)
            return "La jornada no pertenece al colegio.";
        return null;
    }

    public static string? ValidateStudentScope(Guid? studentSchoolId, Guid operatorSchoolId, string? role)
    {
        if (studentSchoolId != operatorSchoolId)
            return "El estudiante no pertenece al colegio del operador.";
        var r = (role ?? string.Empty).Trim().ToLowerInvariant();
        if (r is not ("estudiante" or "student" or "alumno"))
            return "El usuario seleccionado no es un estudiante.";
        return null;
    }

    public static IReadOnlyList<EnrollmentActiveAssignment> ActiveInYear(
        IEnumerable<EnrollmentActiveAssignment> assignments,
        Guid studentId,
        Guid yearId)
    {
        return assignments
            .Where(a => a.StudentId == studentId && a.IsActive && a.AcademicYearId == yearId)
            .ToList();
    }

    public static string? ValidateOperation(
        EnrollmentOperation operation,
        IReadOnlyList<EnrollmentActiveAssignment> studentAssignments,
        Guid studentId,
        Guid destYearId,
        Guid gradeId,
        Guid groupId,
        Guid? shiftId)
    {
        var inDest = ActiveInYear(studentAssignments, studentId, destYearId);
        var inOtherYears = studentAssignments
            .Where(a => a.StudentId == studentId && a.IsActive && a.AcademicYearId != destYearId)
            .ToList();

        switch (operation)
        {
            case EnrollmentOperation.NewIntake:
                if (inDest.Count > 0)
                    return "El estudiante ya tiene matrícula activa en ese año lectivo.";
                break;
            case EnrollmentOperation.Renewal:
                if (inDest.Count > 0)
                    return "El estudiante ya está matriculado en el año de destino.";
                if (inOtherYears.Count == 0)
                    return "La renovación requiere una matrícula previa en otro año lectivo.";
                break;
            case EnrollmentOperation.ChangePlacement:
                if (inDest.Count == 0)
                    return "No hay matrícula activa en ese año para cambiar de grupo o jornada.";
                if (inDest.Any(a => a.GradeId == gradeId && a.GroupId == groupId && a.ShiftId == shiftId))
                    return "El estudiante ya está en ese grado, grupo y jornada para el año seleccionado.";
                break;
            default:
                return "Operación de matrícula no reconocida.";
        }

        return null;
    }

    public static IReadOnlyList<Guid> AssignmentsToCloseForChange(
        IReadOnlyList<EnrollmentActiveAssignment> studentAssignments,
        Guid studentId,
        Guid destYearId)
    {
        return ActiveInYear(studentAssignments, studentId, destYearId)
            .Select(a => a.Id)
            .ToList();
    }

    public static IReadOnlyList<Guid> OriginAssignmentsToPreserve(
        IReadOnlyList<EnrollmentActiveAssignment> studentAssignments,
        Guid studentId,
        Guid destYearId)
    {
        return studentAssignments
            .Where(a => a.StudentId == studentId && a.AcademicYearId != destYearId)
            .Select(a => a.Id)
            .ToList();
    }
}
