using SchoolManager.Models;

namespace SchoolManager.Services.Helpers;

/// <summary>
/// Arma las materias de rehabilitación con el calculador del libro de notas.
/// La proyección solo trae las columnas que ese calculador y el nombre de la materia usan.
/// </summary>
public static class RehabRosterMath
{
    public static List<RehabSubjectInput> BuildSubjects(IEnumerable<StudentActivityScore> scores)
    {
        var list = scores.Where(s => s.Activity?.SubjectId != null).ToList();
        var result = new List<RehabSubjectInput>();
        foreach (var subject in list.GroupBy(s => s.Activity!.SubjectId!.Value))
        {
            var name = subject.First().Activity?.Name ?? "Materia";
            var subjectName = subject.Select(s => s.Activity?.Subject?.Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            if (!string.IsNullOrWhiteSpace(subjectName))
                name = subjectName;
            var byTrimester = subject.GroupBy(s => s.Activity!.Trimester ?? "");
            var finals = new List<decimal>();
            var incomplete = false;
            foreach (var trimester in byTrimester)
            {
                var activities = trimester.Select(s => s.Activity!).DistinctBy(a => a.Id).ToList();
                var dict = trimester.GroupBy(s => s.ActivityId).ToDictionary(g => g.Key, g => g.First().Score);
                if (activities.Count > 0 && dict.Values.All(v => v is null))
                {
                    incomplete = true;
                    break;
                }
                var final = GradebookFinalGradeCalculator.CalcularNotaFinal(activities, dict);
                if (final is null)
                    incomplete = true;
                else
                    finals.Add(final.Value);
            }
            result.Add(new RehabSubjectInput(name!, incomplete ? null : RehabilitationRules.AnnualFromTrimesters(finals)));
        }
        return result;
    }

    public static StudentActivityScore ToScore(RehabRosterScore row) => new()
    {
        StudentId = row.StudentId,
        ActivityId = row.ActivityId,
        Score = row.Score,
        Activity = new Activity
        {
            Id = row.ActivityId,
            Name = row.ActivityName ?? "",
            Type = row.ActivityType ?? "",
            Trimester = row.Trimester,
            SubjectId = row.SubjectId,
            Subject = row.SubjectName == null ? null : new Subject { Name = row.SubjectName }
        }
    };

    public static List<RehabSubjectInput> BuildFromProjection(IEnumerable<RehabRosterScore> rows) =>
        BuildSubjects(rows.Select(ToScore));
}

public sealed record RehabRosterScore(
    Guid StudentId,
    Guid ActivityId,
    decimal? Score,
    string? ActivityName,
    string? ActivityType,
    string? Trimester,
    Guid? SubjectId,
    string? SubjectName);
