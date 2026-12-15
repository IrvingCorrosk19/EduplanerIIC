using Microsoft.EntityFrameworkCore;
using SchoolManager.Models;

namespace SchoolManager.Services.Helpers;

/// <summary>
/// Conteo de materias reprobadas de la renovación. La media es el promedio de Score
/// (una nota nula cuenta como cero), sin el truncamiento del libro de notas.
/// </summary>
public static class EnrollmentFailedSubjectQuery
{
    public static IQueryable<SubjectAverageRow> Averages(
        IQueryable<StudentActivityScore> scores,
        Guid schoolId,
        Guid academicYearId,
        IReadOnlyCollection<Guid> studentIds)
    {
        return scores
            .Where(s => studentIds.Contains(s.StudentId)
                && s.Student.SchoolId == schoolId
                && s.AcademicYearId == academicYearId
                && s.AcademicYear != null
                && s.AcademicYear.SchoolId == schoolId
                && s.Activity.SubjectId != null
                && (s.Activity.SchoolId == schoolId
                    || (s.Activity.SchoolId == null
                        && s.Activity.Group != null
                        && s.Activity.Group.SchoolId == schoolId)))
            .GroupBy(s => new { s.StudentId, SubjectId = s.Activity.SubjectId!.Value })
            .Select(g => new SubjectAverageRow
            {
                StudentId = g.Key.StudentId,
                SubjectId = g.Key.SubjectId,
                Average = g.Average(s => s.Score ?? 0m)
            });
    }

    public static async Task<Dictionary<Guid, int>> CountFailedAsync(
        IQueryable<StudentActivityScore> scores,
        Guid schoolId,
        Guid academicYearId,
        IReadOnlyCollection<Guid> studentIds)
    {
        var failedRows = await Averages(scores, schoolId, academicYearId, studentIds)
            .Where(row => row.Average < EnrollmentAcademicRules.MinPassingGrade)
            .GroupBy(row => row.StudentId)
            .Select(g => new StudentFailedCount
            {
                StudentId = g.Key,
                Failed = g.Count()
            })
            .ToListAsync();

        var result = studentIds.Where(id => id != Guid.Empty).Distinct().ToDictionary(id => id, _ => 0);
        foreach (var row in failedRows)
        {
            if (result.ContainsKey(row.StudentId))
                result[row.StudentId] = row.Failed;
        }
        return result;
    }
}

public sealed class SubjectAverageRow
{
    public Guid StudentId { get; set; }
    public Guid SubjectId { get; set; }
    public decimal Average { get; set; }
}

public sealed class StudentFailedCount
{
    public Guid StudentId { get; set; }
    public int Failed { get; set; }
}
