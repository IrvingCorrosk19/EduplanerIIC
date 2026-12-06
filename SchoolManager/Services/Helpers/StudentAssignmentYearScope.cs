using SchoolManager.Models;

namespace SchoolManager.Services.Helpers;

public static class StudentAssignmentYearScope
{
    /// <summary>
    /// Lista operativa de un año: asignación activa de ese año.
    /// Las filas sin año (legado) solo se incluyen cuando se consulta el año operativo actual.
    /// </summary>
    public static IQueryable<StudentAssignment> ActiveInYear(
        this IQueryable<StudentAssignment> source,
        Guid? academicYearId,
        bool includeLegacyNullYear = true)
    {
        source = source.Where(sa => sa.IsActive);
        if (!academicYearId.HasValue)
            return source;

        if (includeLegacyNullYear)
            return source.Where(sa => sa.AcademicYearId == academicYearId || sa.AcademicYearId == null);

        return source.Where(sa => sa.AcademicYearId == academicYearId);
    }
}
