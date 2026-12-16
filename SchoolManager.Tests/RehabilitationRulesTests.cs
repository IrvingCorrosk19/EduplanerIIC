using SchoolManager.Services.Helpers;

namespace SchoolManager.Tests;

public class RehabilitationRulesTests
{
    private static RehabPolicy Policy(
        string counts = "1,2,3",
        string partial = RehabilitationRules.PartialPromote,
        int maxPending = 1,
        int attempts = 2,
        string official = RehabilitationRules.OfficialRehab,
        decimal? cap = null,
        bool allGrades = true,
        string? grades = null,
        string outOfRange = RehabilitationRules.OutRepeat,
        decimal passing = 3.0m,
        string? windows = null,
        string? missing = null,
        string annual = RehabilitationRules.AnnualSynthetic) => new()
    {
        IsActive = true,
        EligibleCounts = counts,
        PartialMode = partial,
        MaxPendingToPromote = maxPending,
        AttemptsPerSubject = attempts,
        OfficialMode = official,
        PublishedCap = cap,
        AllGrades = allGrades,
        GradeNames = grades,
        CarryPending = true,
        OutOfRangeOutcome = outOfRange,
        PassingGrade = passing,
        AttemptWindows = windows,
        MissingRecordOutcome = missing,
        AnnualBasis = annual
    };

    private static List<RehabSubjectInput> Failed(int count) =>
        Enumerable.Range(1, count).Select(i => new RehabSubjectInput("M" + i, 2.0m))
            .Append(new RehabSubjectInput("Aprobada", 4.0m)).ToList();

    [Theory]
    [InlineData(0, RehabilitationRules.Regular)]
    [InlineData(1, RehabilitationRules.Pending)]
    [InlineData(2, RehabilitationRules.Pending)]
    [InlineData(3, RehabilitationRules.Pending)]
    [InlineData(4, RehabilitationRules.Repeat)]
    public void Counts_FollowTheActivePolicy(int failed, string expected)
    {
        var opening = RehabilitationRules.Open(Policy(), "7°", "Matutina", Failed(failed).Take(failed).ToList(), false);
        Assert.Equal(expected, opening.Outcome);
    }

    [Fact]
    public void ZeroFailed_StaysOnTheRegularFlow()
    {
        var opening = RehabilitationRules.Open(Policy(), "7°", "Matutina", [new("A", 3.0m)], false);
        Assert.Equal(RehabilitationRules.Regular, opening.Outcome);
    }

    [Fact]
    public void SameThreeSubjects_DifferByPolicy()
    {
        var subjects = new List<RehabSubjectProgress>
        {
            Progress("A", 2.0m, 4.0m),
            Progress("B", 2.0m, 4.0m),
            Progress("C", 2.0m, 2.5m)
        };
        var promote = RehabilitationRules.Close(Policy(partial: RehabilitationRules.PartialPromote, maxPending: 1), subjects, false);
        var repeat = RehabilitationRules.Close(Policy(partial: RehabilitationRules.PartialRepeat, maxPending: 0), subjects, false);
        Assert.Equal(RehabilitationRules.PromotedPending, promote.Outcome);
        Assert.Equal(RehabilitationRules.Repeat, repeat.Outcome);
        Assert.True(promote.Subjects.Single(s => s.Name == "C").Carried);
    }

    [Fact]
    public void AllThreePassed_Promotes()
    {
        var subjects = new List<RehabSubjectProgress>
        {
            Progress("A", 2.0m, 3.0m),
            Progress("B", 2.0m, 3.5m),
            Progress("C", 2.0m, 5.0m)
        };
        var closed = RehabilitationRules.Close(Policy(), subjects, false);
        Assert.Equal(RehabilitationRules.Promoted, closed.Outcome);
    }

    [Fact]
    public void SecondChance_StaysOpen_UntilAttemptsAreExhausted()
    {
        var open = new List<RehabSubjectProgress> { Progress("A", 2.0m, 2.4m) };
        var retry = RehabilitationRules.Close(Policy(partial: RehabilitationRules.PartialRetry, attempts: 2), open, false);
        Assert.Equal(RehabilitationRules.AnotherAttempt, retry.Outcome);

        var exhausted = new List<RehabSubjectProgress> { Progress("A", 2.0m, 2.4m, 2.9m) };
        var closed = RehabilitationRules.Close(Policy(partial: RehabilitationRules.PartialRetry, attempts: 2), exhausted, false);
        Assert.Equal(RehabilitationRules.Repeat, closed.Outcome);
    }

    [Fact]
    public void MissingAttempt_WhileTheOpportunityIsOpen_StaysPending()
    {
        var subjects = new List<RehabSubjectProgress>
        {
            new() { Name = "Lengua", Original = 2.0m, Attempts = [] },
            new() { Name = "Matematica", Original = 2.5m, Attempts = [] }
        };
        var policy = Policy(attempts: 2, windows: "1|2026-12-01|2026-12-31;2|2026-12-01|2026-12-31");
        var closed = RehabilitationRules.Close(policy, subjects, false, new DateOnly(2026, 12, 15));
        Assert.False(closed.Completed);
        Assert.Equal(RehabilitationRules.Pending, closed.Outcome);
        Assert.Contains("Lengua (intento 1)", closed.Reason);
        Assert.Contains("Matematica (intento 1)", closed.Reason);
    }

    [Fact]
    public void OneOfThreeMissing_StaysPending()
    {
        var subjects = new List<RehabSubjectProgress>
        {
            Progress("Lengua", 2.0m, 4.0m),
            Progress("Matematica", 2.0m, 4.0m),
            new() { Name = "Ciencias", Original = 2.0m, Attempts = [] }
        };
        var policy = Policy(attempts: 2, windows: "1|2026-12-01|2026-12-31");
        var closed = RehabilitationRules.Close(policy, subjects, false, new DateOnly(2026, 12, 15));
        Assert.False(closed.Completed);
        Assert.Contains("Ciencias (intento 1)", closed.Reason);
    }

    [Fact]
    public void ExpiredOpportunity_UsesTheConfiguredAbsenceOutcome()
    {
        var subjects = new List<RehabSubjectProgress> { new() { Name = "Lengua", Original = 2.0m, Attempts = [] } };
        var closed = RehabilitationRules.Close(
            Policy(attempts: 1, windows: "1|2026-01-01|2026-01-15", missing: RehabilitationRules.OutRepeat),
            subjects,
            false,
            new DateOnly(2026, 12, 15));
        Assert.True(closed.Completed);
        Assert.Equal(RehabilitationRules.Repeat, closed.Outcome);
        Assert.False(closed.Subjects[0].Passed);

        var review = RehabilitationRules.Close(
            Policy(attempts: 1, windows: "1|2026-01-01|2026-01-15"),
            subjects,
            false,
            new DateOnly(2026, 12, 15));
        Assert.Equal(RehabilitationRules.Review, review.Outcome);
        Assert.Contains("No hay una salida configurada", review.Reason);
    }

    [Fact]
    public void UnapprovedAnnualRule_StaysInReview()
    {
        var opening = RehabilitationRules.Open(
            Policy(annual: RehabilitationRules.AnnualPending),
            "8°",
            "Matutina",
            [new("Lengua", 2.0m)],
            false);
        Assert.Equal(RehabilitationRules.Review, opening.Outcome);
        Assert.Empty(opening.FailedSubjects);
        Assert.Contains("no tiene una regla académica aprobada", opening.Reason);
    }

    [Fact]
    public void IncompleteAnnual_IsAcademicReview()
    {
        var opening = RehabilitationRules.Open(Policy(), "9°", "Matutina", [new("A", null)], false);
        Assert.Equal(RehabilitationRules.Review, opening.Outcome);
    }

    [Fact]
    public void IncompleteAnnual_OutsideThePolicy_StaysOutOfScope()
    {
        var opening = RehabilitationRules.Open(
            Policy(allGrades: false, grades: "9°,12°"),
            "7°",
            "Matutina",
            [new("A", null)],
            false);
        Assert.Equal(RehabilitationRules.OutOfScope, opening.Outcome);
    }

    [Fact]
    public void GradeOutsideThePolicy_IsOutOfScope()
    {
        var opening = RehabilitationRules.Open(Policy(allGrades: false, grades: "9°,12°"), "7°", "Matutina", Failed(2), false);
        Assert.Equal(RehabilitationRules.OutOfScope, opening.Outcome);
    }

    [Fact]
    public void Boundary_JustBelowFails_AndMinimumPasses()
    {
        Assert.False(RehabilitationRules.Passes(2.99m, 3.0m));
        Assert.True(RehabilitationRules.Passes(3.0m, 3.0m));
        Assert.Equal(2.9m, RehabilitationRules.TruncateOneDecimal(2.99m));
    }

    [Fact]
    public void OfficialModes_KeepTheOriginalAndApplyTheCap()
    {
        var both = Policy(official: RehabilitationRules.OfficialShowBoth);
        var rehab = Policy(official: RehabilitationRules.OfficialRehab);
        var capped = Policy(official: RehabilitationRules.OfficialCapped, cap: 3.0m);
        Assert.Equal(2.0m, RehabilitationRules.Official(both, 2.0m, 4.5m, true));
        Assert.Equal(4.5m, RehabilitationRules.Official(rehab, 2.0m, 4.5m, true));
        Assert.Equal(3.0m, RehabilitationRules.Official(capped, 2.0m, 4.5m, true));
        Assert.Equal(2.0m, RehabilitationRules.Official(capped, 2.0m, 2.5m, false));
    }

    [Fact]
    public void DraftPolicy_DoesNotClassify()
    {
        var draft = Policy();
        draft = new RehabPolicy
        {
            IsActive = false,
            EligibleCounts = draft.EligibleCounts,
            PassingGrade = 3
        };
        var opening = RehabilitationRules.Open(draft, "7°", "Matutina", Failed(3), false);
        Assert.Equal(RehabilitationRules.Regular, opening.Outcome);
    }

    [Fact]
    public void Transfer_DoesNotInventAnOfficialGrade()
    {
        var closed = RehabilitationRules.Close(Policy(), [Progress("A", 2.0m, 4.0m)], true);
        Assert.Equal(RehabilitationRules.Promoted, closed.Outcome);
        Assert.Null(closed.Subjects[0].Official);
        Assert.Contains("boletín oficial", closed.Reason);
    }

    [Fact]
    public void AnnualAverage_Truncates()
    {
        Assert.Equal(3.0m, RehabilitationRules.AnnualFromTrimesters([3.05m, 3.0m]));
        Assert.Null(RehabilitationRules.AnnualFromTrimesters([]));
    }

    [Fact]
    public void OfficialYear_UsesThreeTrimesters_AndNamesTheMissingOne()
    {
        var policy = RehabilitationRules.PremediaMedia2026();
        var complete = RehabilitationRules.Open(policy, "9°", "Matutina", [new("Matemática", 3.0m)], false);
        Assert.Equal(RehabilitationRules.Regular, complete.Outcome);

        var low = RehabilitationRules.Open(policy, "9°", "Matutina", [new("Matemática", 2.9m)], false);
        Assert.Equal(RehabilitationRules.Pending, low.Outcome);

        var gap = RehabilitationRules.Open(policy, "9°", "Matutina", [new("Matemática", null, "II")], false);
        Assert.Equal(RehabilitationRules.Review, gap.Outcome);
        Assert.Contains("II", gap.Reason);

        string? missing;
        Assert.Equal(3.3m, RehabilitationRules.AnnualFromThreeOfficial(3.34m, 3.34m, 3.34m, out missing));
        Assert.Equal(3.0m, RehabilitationRules.AnnualFromThreeOfficial(3.05m, 3.05m, 3.05m, out missing));
        Assert.Null(missing);
        Assert.Null(RehabilitationRules.AnnualFromThreeOfficial(3.9m, null, 4.1m, out missing));
        Assert.Equal("II", missing);
    }

    [Fact]
    public void FourObligations_BlockPromotion_AndEachDebtCountsOnce()
    {
        var policy = RehabilitationRules.PremediaMedia2026();
        var subjects = new List<RehabSubjectInput>
        {
            new("Lengua", 2.0m),
            new("Matemática", 2.0m),
            new("Ciencias", 2.0m),
            new("Sociales", 2.0m, null, "8° 2025", true),
            new("Sociales", 2.0m, null, "8° 2025", true)
        };
        var opening = RehabilitationRules.Open(policy, "9°", "Matutina", subjects, false);
        Assert.Equal(RehabilitationRules.PromotionBlocked, opening.Outcome);
        Assert.Equal(4, opening.FailedCount);
        Assert.Contains("no se decide automáticamente", opening.Reason);
    }

    [Fact]
    public void PartialRecovery_StaysPendingToCourse_AndFullRecoveryPromotes()
    {
        var policy = RehabilitationRules.PremediaMedia2026();
        var partial = RehabilitationRules.Close(policy, [Progress("Lengua", 2.0m, 4.0m), Progress("Matemática", 2.0m, 2.5m)], false);
        Assert.Equal(RehabilitationRules.CoursePending, partial.Outcome);
        Assert.Contains("Pendiente de cursar", partial.Reason);

        var full = RehabilitationRules.Close(policy, [Progress("Lengua", 2.0m, 3.0m)], false);
        Assert.Equal(RehabilitationRules.Promoted, full.Outcome);
        Assert.Equal(2.0m, full.Subjects[0].Original);
        Assert.Equal(3.0m, full.Subjects[0].CountedAttempt);
    }

    [Fact]
    public void TwoPolicies_KeepIndependentVersions()
    {
        var media = RehabilitationRules.PremediaMedia2026();
        var other = Policy(counts: "1", outOfRange: RehabilitationRules.OutRepeat, annual: RehabilitationRules.AnnualSynthetic);
        Assert.Equal(RehabilitationRules.PromotionBlocked, RehabilitationRules.Open(media, "8°", "Matutina", Failed(4), false).Outcome);
        Assert.Equal(RehabilitationRules.Repeat, RehabilitationRules.Open(other, "8°", "Matutina", Failed(4), false).Outcome);
    }

    [Fact]
    public void TransferInsideTheTrimester_StaysBlocked_UntilDirectionValidatesOneGrade()
    {
        var blocked = TransferBulletinRules.Resolve("Matemática",
            [new("II", "8-A", 3.2m), new("II", "8-B", 4.0m), new("I", "8-A", 4.0m), new("III", "8-B", 4.0m)],
            []);
        Assert.True(blocked.Blocked);
        Assert.Contains("II", blocked.Reason);
        Assert.Contains("8-A", blocked.Reason);
        Assert.DoesNotContain(blocked.Officials, value => value == 3.6m);

        var open = TransferBulletinRules.Resolve("Matemática",
            [new("II", "8-A", 3.2m), new("II", "8-B", 4.0m)],
            [new TransferBulletinRules.Validation("II", 3.5m)]);
        Assert.False(open.Blocked);
        Assert.Equal(3.5m, open.Officials.Single());

        var between = TransferBulletinRules.Resolve("Matemática",
            [new("I", "8-A", 4.0m), new("II", "8-A", 4.0m), new("III", "8-B", 3.5m)],
            []);
        Assert.False(between.Blocked);
        Assert.Equal([4.0m, 4.0m, 3.5m], between.Officials);

        var unsupported = TransferBulletinRules.Resolve("Matemática", [new("III", "B Salon", null)], []);
        Assert.True(unsupported.Blocked);
        Assert.Contains("III", unsupported.Reason);
        Assert.Contains("B Salon", unsupported.Reason);
        Assert.Contains("sin nota", unsupported.Reason);
    }

    [Fact]
    public void OneToThreeFailures_StayRecoverable_OnThe2026Policy()
    {
        var policy = RehabilitationRules.PremediaMedia2026();
        Assert.Equal(RehabilitationRules.Pending, RehabilitationRules.Open(policy, "9°", "Matutina", Failed(1), false).Outcome);
        Assert.Equal(RehabilitationRules.Pending, RehabilitationRules.Open(policy, "10°", "Matutina", Failed(2), false).Outcome);
        Assert.Equal(RehabilitationRules.Pending, RehabilitationRules.Open(policy, "12°", "Matutina", Failed(3), false).Outcome);
    }

    [Fact]
    public void OfficialRoster_DoesNotAverageAnInTrimesterTransfer()
    {
        var math = Guid.NewGuid();
        var origin = Guid.NewGuid();
        var destination = Guid.NewGuid();
        RehabRosterScore Row(string trimester, Guid group, string groupName, decimal score, string type = "examen final") =>
            new(Guid.NewGuid(), Guid.NewGuid(), score, "Examen", type, trimester, math, "Matemática", group, groupName);

        var between = RehabRosterMath.BuildOfficialSubjects(
            [Row("I", origin, "8-A", 4.0m), Row("II", origin, "8-A", 4.0m), Row("III", destination, "8-B", 3.5m)],
            ["I", "II", "III"],
            new Dictionary<string, decimal>());
        Assert.Equal(3.8m, between[0].Annual);
        Assert.Null(between[0].Gap);

        var insideRows = new[]
        {
            Row("I", origin, "8-A", 4.0m),
            Row("II", origin, "8-A", 3.2m),
            Row("II", destination, "8-B", 4.0m, "notas de apreciación"),
            Row("III", destination, "8-B", 4.0m)
        };
        var blocked = RehabRosterMath.BuildOfficialSubjects(insideRows, ["I", "II", "III"], new Dictionary<string, decimal>());
        Assert.Null(blocked[0].Annual);
        Assert.Contains("II", blocked[0].Gap);
        Assert.Contains("8-A", blocked[0].Gap);
        Assert.Contains("ponderaciones distintas", blocked[0].Gap);

        var validated = RehabRosterMath.BuildOfficialSubjects(
            insideRows,
            ["I", "II", "III"],
            new Dictionary<string, decimal> { [RehabRosterMath.ValidationKey("Matemática", "II")] = 5.0m });
        Assert.Equal(4.3m, validated[0].Annual);

        var missing = RehabRosterMath.BuildOfficialSubjects(
            [Row("I", origin, "8-A", 3.0m), Row("III", origin, "8-A", 3.0m)],
            ["I", "II", "III"],
            new Dictionary<string, decimal>());
        Assert.Null(missing[0].Annual);
        Assert.Contains("II", missing[0].Gap);

        var dirSyn = RehabRosterMath.BuildOfficialSubjects(
            [
                Row("I", origin, "A Salon", 4.0m, "notas de apreciación"),
                Row("II", origin, "A Salon", 3.2m, "notas de apreciación"),
                Row("II", destination, "B Salon", 4.8m),
                Row("III", destination, "B Salon", 5.0m)
            ],
            ["I", "II", "III"],
            new Dictionary<string, decimal> { [RehabRosterMath.ValidationKey("Matemática", "II")] = 3.2m });
        Assert.Equal(4.0m, dirSyn[0].Annual);
        Assert.Null(dirSyn[0].Gap);
        var policy = RehabilitationRules.PremediaMedia2026();
        var closed = RehabilitationRules.Open(policy, "8°", "Mañana", dirSyn, true);
        Assert.Equal(RehabilitationRules.Regular, closed.Outcome);

        var stillMissing = RehabilitationRules.Open(policy, "8°", "Mañana", missing, false);
        Assert.Equal(RehabilitationRules.Review, stillMissing.Outcome);
        Assert.Contains("II", stillMissing.Reason);
        Assert.Contains("No se calcula la nota anual", stillMissing.Reason);
    }

    private static RehabSubjectProgress Progress(string name, decimal original, params decimal[] attempts) => new()
    {
        Name = name,
        Original = original,
        Attempts = attempts.Select(a => (decimal?)a).ToList()
    };
}
