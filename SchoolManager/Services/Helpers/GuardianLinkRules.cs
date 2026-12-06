namespace SchoolManager.Services.Helpers;

public static class GuardianLinkRules
{
    public static bool IsGuardianRole(string? role)
    {
        var r = (role ?? "").Trim().ToLowerInvariant();
        return r is "acudiente" or "parent";
    }

    public static bool IsStudentRole(string? role)
    {
        var r = (role ?? "").Trim().ToLowerInvariant();
        return r is "estudiante" or "student";
    }

    public static bool IsStaffRole(string? role)
    {
        var r = (role ?? "").Trim().ToLowerInvariant();
        return r is "admin" or "superadmin" or "secretaria";
    }

    public static string? ValidatePair(
        Guid schoolId,
        Guid? guardianSchoolId,
        string? guardianRole,
        Guid? studentSchoolId,
        string? studentRole)
    {
        if (!IsGuardianRole(guardianRole))
            return "El acudiente debe tener el rol acudiente.";
        if (!IsStudentRole(studentRole))
            return "El estudiante no es válido.";
        if (guardianSchoolId != schoolId)
            return "El acudiente no pertenece al colegio.";
        if (studentSchoolId != schoolId)
            return "El estudiante no pertenece al colegio.";
        return null;
    }
}
