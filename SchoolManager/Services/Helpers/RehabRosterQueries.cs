using SchoolManager.Models;

namespace SchoolManager.Services.Helpers;

public static class RehabRosterQueries
{
    public static IQueryable<RehabRosterScore> ProjectedScores(
        IQueryable<StudentActivityScore> scores,
        Guid schoolId,
        Guid academicYearId,
        IReadOnlyCollection<Guid> studentIds)
    {
        return scores.Where(s => studentIds.Contains(s.StudentId)
                && s.AcademicYearId == academicYearId
                && s.Student.SchoolId == schoolId
                && s.Activity.SubjectId != null
                && (s.Activity.SchoolId == schoolId
                    || (s.Activity.SchoolId == null
                        && s.Activity.Group != null
                        && s.Activity.Group.SchoolId == schoolId)))
            .Select(s => new RehabRosterScore(
                s.StudentId,
                s.ActivityId,
                s.Score,
                s.Activity.Name,
                s.Activity.Type,
                s.Activity.Trimester,
                s.Activity.SubjectId,
                s.Activity.Subject != null ? s.Activity.Subject.Name : null,
                s.Activity.GroupId,
                s.Activity.Group != null ? s.Activity.Group.Name : null));
    }
}
