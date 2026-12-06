using System.Security.Cryptography;
using System.Text;

namespace SchoolManager.Services.Helpers;

public static class EnrollmentAcademicRules
{
    public const decimal MinPassingGrade = 3.0m;
    public const int MaxFailedSubjectsToPromote = 3;

    public static readonly string[] GradeSequence =
    [
        "7°", "8°", "9°", "10°", "11°", "12°"
    ];

    public static bool Promotes(int failedSubjects) =>
        failedSubjects <= MaxFailedSubjectsToPromote;

    public static string OutcomeLabel(int failedSubjects) =>
        Promotes(failedSubjects) ? "Promoción" : "Repitencia";

    public static string? NextGradeName(string? current)
    {
        if (string.IsNullOrWhiteSpace(current))
            return null;
        var name = current.Trim();
        var index = Array.FindIndex(GradeSequence, g =>
            string.Equals(g, name, StringComparison.OrdinalIgnoreCase));
        if (index < 0 || index >= GradeSequence.Length - 1)
            return null;
        return GradeSequence[index + 1];
    }

    public static bool IsLastGrade(string? current)
    {
        if (string.IsNullOrWhiteSpace(current))
            return false;
        return string.Equals(current.Trim(), GradeSequence[^1], StringComparison.OrdinalIgnoreCase);
    }

    public static string PreviewToken(
        Guid originYearId,
        Guid destYearId,
        Guid promoteGroupId,
        Guid repeatGroupId,
        IEnumerable<Guid> studentIds)
    {
        var ids = string.Join(",", studentIds.OrderBy(x => x).Select(x => x.ToString("N")));
        var raw = $"{originYearId:N}|{destYearId:N}|{promoteGroupId:N}|{repeatGroupId:N}|{ids}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash);
    }

    public static bool GroupMatchesGrade(string? groupGrade, string? destGradeName)
    {
        if (string.IsNullOrWhiteSpace(groupGrade) || string.IsNullOrWhiteSpace(destGradeName))
            return false;
        return string.Equals(groupGrade.Trim(), destGradeName.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
