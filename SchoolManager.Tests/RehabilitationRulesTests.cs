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
        decimal passing = 3.0m) => new()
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
        PassingGrade = passing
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
    public void MissingAttempt_DoesNotApproveTheSubject()
    {
        var subjects = new List<RehabSubjectProgress> { new() { Name = "A", Original = 2.0m, Attempts = [] } };
        var closed = RehabilitationRules.Close(Policy(partial: RehabilitationRules.PartialRepeat, attempts: 1), subjects, false);
        Assert.Equal(RehabilitationRules.Repeat, closed.Outcome);
        Assert.False(closed.Subjects[0].Passed);
        Assert.Equal(2.0m, closed.Subjects[0].Official);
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

    private static RehabSubjectProgress Progress(string name, decimal original, params decimal[] attempts) => new()
    {
        Name = name,
        Original = original,
        Attempts = attempts.Select(a => (decimal?)a).ToList()
    };
}
