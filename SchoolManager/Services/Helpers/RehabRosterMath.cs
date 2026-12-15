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

    /// <summary>
    /// Nota anual oficial: tres trimestres, cada uno del grupo donde quedó cerrado.
    /// Un traslado dentro del trimestre no promedia los dos grupos.
    /// </summary>
    public static List<RehabSubjectInput> BuildOfficialSubjects(
        IEnumerable<RehabRosterScore> rows,
        IReadOnlyList<string> officialTrimesters,
        IReadOnlyDictionary<string, decimal> validations)
    {
        var list = rows.Where(s => s.SubjectId != null).ToList();
        var result = new List<RehabSubjectInput>();
        foreach (var subject in list.GroupBy(s => s.SubjectId!.Value))
        {
            var name = SubjectName(subject);
            var present = subject.Select(s => s.Trimester ?? "").Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var trimesters = officialTrimesters.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (trimesters.Count == 0)
                trimesters = present;
            var finals = new List<decimal>();
            var gaps = new List<string>();
            foreach (var trimester in trimesters)
            {
                var inTri = subject.Where(s => string.Equals(s.Trimester, trimester, StringComparison.OrdinalIgnoreCase)).ToList();
                var groups = inTri
                    .Select(s => new { s.GroupId, Name = string.IsNullOrWhiteSpace(s.GroupName) ? "sin grupo" : s.GroupName! })
                    .GroupBy(s => s.GroupId ?? Guid.Empty)
                    .Select(g => g.First().Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (groups.Count > 1)
                {
                    var key = ValidationKey(name, trimester);
                    if (validations.TryGetValue(key, out var official))
                    {
                        finals.Add(official);
                        continue;
                    }
                    var weights = inTri.GroupBy(s => s.GroupId ?? Guid.Empty)
                        .Select(g => string.Join("+", g.Select(s => s.ActivityType ?? "").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t)))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count();
                    var weighting = weights > 1 ? ", ponderaciones distintas" : "";
                    gaps.Add($"{trimester} entre {groups[0]} y {groups[1]}{weighting}");
                    continue;
                }
                if (inTri.Count == 0)
                {
                    gaps.Add(trimester);
                    continue;
                }
                var final = FinalOf(inTri);
                if (final is null)
                    gaps.Add(trimester);
                else
                    finals.Add(final.Value);
            }
            if (gaps.Count > 0)
            {
                result.Add(new RehabSubjectInput(name, null, string.Join(", ", gaps)));
                continue;
            }
            if (finals.Count != 3)
            {
                result.Add(new RehabSubjectInput(name, null, "la base oficial exige tres trimestres"));
                continue;
            }
            var annual = RehabilitationRules.AnnualFromThreeOfficial(finals[0], finals[1], finals[2], out _);
            result.Add(new RehabSubjectInput(name, annual));
        }
        return result;
    }

    public static string ValidationKey(string subject, string trimester) =>
        subject.Trim().ToUpperInvariant() + "|" + trimester.Trim().ToUpperInvariant();

    public static List<TransferBulletinRules.Slot> BulletinSlots(IEnumerable<RehabRosterScore> rows)
    {
        var slots = new List<TransferBulletinRules.Slot>();
        foreach (var subject in rows.Where(s => s.SubjectId != null).GroupBy(s => s.SubjectId!.Value))
        {
            var name = SubjectName(subject);
            foreach (var trimester in subject.GroupBy(s => s.Trimester ?? "", StringComparer.OrdinalIgnoreCase))
            {
                foreach (var group in trimester.GroupBy(s => s.GroupId ?? Guid.Empty))
                {
                    var groupName = group.Select(s => s.GroupName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "sin grupo";
                    slots.Add(new TransferBulletinRules.Slot(trimester.Key, groupName, FinalOf(group)));
                }
            }
        }
        return slots;
    }

    private static string SubjectName(IEnumerable<RehabRosterScore> subject)
    {
        var named = subject.Select(s => s.SubjectName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
        return string.IsNullOrWhiteSpace(named) ? "Materia" : named!;
    }

    private static decimal? FinalOf(IEnumerable<RehabRosterScore> rows)
    {
        var scores = rows.Select(ToScore).Where(s => s.Activity?.SubjectId != null).ToList();
        if (scores.Count == 0)
            return null;
        var activities = scores.Select(s => s.Activity!).DistinctBy(a => a.Id).ToList();
        var dict = scores.GroupBy(s => s.ActivityId).ToDictionary(g => g.Key, g => g.First().Score);
        if (activities.Count > 0 && dict.Values.All(v => v is null))
            return null;
        return GradebookFinalGradeCalculator.CalcularNotaFinal(activities, dict);
    }
}

public sealed record RehabRosterScore(
    Guid StudentId,
    Guid ActivityId,
    decimal? Score,
    string? ActivityName,
    string? ActivityType,
    string? Trimester,
    Guid? SubjectId,
    string? SubjectName,
    Guid? GroupId = null,
    string? GroupName = null);
