using SchoolManager.Models;

namespace SchoolManager.Helpers;

/// <summary>
/// Colegios que la sesión puede ver. Superadmin conserva todos los colegios.
/// El resto queda en el colegio de su usuario. «Todas» significa ese conjunto, no el catálogo completo.
/// </summary>
public static class SchoolTenantScope
{
    public static bool IsSuperAdmin(string? role) =>
        string.Equals(role?.Trim(), "superadmin", StringComparison.OrdinalIgnoreCase);

    public static bool CanAccessSchool(User? actor, Guid? targetSchoolId)
    {
        if (actor == null || !targetSchoolId.HasValue)
            return false;
        if (IsSuperAdmin(actor.Role))
            return true;
        return actor.SchoolId.HasValue && actor.SchoolId.Value == targetSchoolId.Value;
    }

    public static bool AllowsSchoolFilter(User? actor, string? requestedSchoolId)
    {
        if (string.IsNullOrWhiteSpace(requestedSchoolId))
            return actor != null;
        if (!Guid.TryParse(requestedSchoolId, out var requested))
            return false;
        return CanAccessSchool(actor, requested);
    }

    public static IQueryable<User> RestrictUsers(IQueryable<User> query, User? actor)
    {
        if (actor == null)
            return query.Where(_ => false);
        if (IsSuperAdmin(actor.Role))
            return query;
        if (!actor.SchoolId.HasValue)
            return query.Where(_ => false);
        var schoolId = actor.SchoolId.Value;
        return query.Where(u => u.SchoolId == schoolId);
    }

    public static IQueryable<School> RestrictSchools(IQueryable<School> query, User? actor)
    {
        if (actor == null)
            return query.Where(_ => false);
        if (IsSuperAdmin(actor.Role))
            return query;
        if (!actor.SchoolId.HasValue)
            return query.Where(_ => false);
        var schoolId = actor.SchoolId.Value;
        return query.Where(s => s.Id == schoolId);
    }
}
