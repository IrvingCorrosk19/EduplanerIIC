using SchoolManager.Services.Helpers;

namespace SchoolManager.Tests;

public class EnrollmentPlacementRulesTests
{
    private static readonly Guid School = Guid.NewGuid();
    private static readonly Guid OtherSchool = Guid.NewGuid();
    private static readonly Guid Student = Guid.NewGuid();
    private static readonly Guid Year2026 = Guid.NewGuid();
    private static readonly Guid Year2027 = Guid.NewGuid();
    private static readonly Guid Grade = Guid.NewGuid();
    private static readonly Guid GroupA = Guid.NewGuid();
    private static readonly Guid GroupB = Guid.NewGuid();
    private static readonly Guid ShiftM = Guid.NewGuid();
    private static readonly Guid ShiftT = Guid.NewGuid();

    private static EnrollmentActiveAssignment Active(Guid year, Guid group, Guid? shift = null) => new()
    {
        Id = Guid.NewGuid(),
        StudentId = Student,
        AcademicYearId = year,
        GradeId = Grade,
        GroupId = group,
        ShiftId = shift ?? ShiftM,
        IsActive = true
    };

    [Fact]
    public void ClosedYear_CannotEnroll()
    {
        var error = EnrollmentPlacementRules.ValidateDestinationYear(School, School, DateTime.UtcNow);
        Assert.NotNull(error);
        Assert.Contains("cerrado", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OtherSchoolYear_IsRejected()
    {
        var error = EnrollmentPlacementRules.ValidateDestinationYear(OtherSchool, School, null);
        Assert.NotNull(error);
    }

    [Fact]
    public void NewIntake_RejectedIfAlreadyEnrolledInYear()
    {
        var error = EnrollmentPlacementRules.ValidateOperation(
            EnrollmentOperation.NewIntake,
            [Active(Year2026, GroupA)],
            Student, Year2026, Grade, GroupB, ShiftM);
        Assert.NotNull(error);
    }

    [Fact]
    public void Renewal_KeepsOriginYearOutOfCloseList()
    {
        var assignments = new[] { Active(Year2026, GroupA) };
        var error = EnrollmentPlacementRules.ValidateOperation(
            EnrollmentOperation.Renewal, assignments, Student, Year2027, Grade, GroupA, ShiftM);
        Assert.Null(error);
        Assert.Empty(EnrollmentPlacementRules.AssignmentsToCloseForChange(assignments, Student, Year2027));
        var preserved = EnrollmentPlacementRules.OriginAssignmentsToPreserve(assignments, Student, Year2027);
        Assert.Single(preserved);
    }

    [Fact]
    public void Renewal_WithoutPriorYear_Fails()
    {
        var error = EnrollmentPlacementRules.ValidateOperation(
            EnrollmentOperation.Renewal, [], Student, Year2027, Grade, GroupA, ShiftM);
        Assert.NotNull(error);
    }

    [Fact]
    public void ChangePlacement_ClosesOnlyDestinationYear()
    {
        var y26 = Active(Year2026, GroupA);
        var y27 = Active(Year2027, GroupA);
        var all = new[] { y26, y27 };
        var close = EnrollmentPlacementRules.AssignmentsToCloseForChange(all, Student, Year2027);
        Assert.Single(close);
        Assert.Equal(y27.Id, close[0]);
        Assert.Contains(y26.Id, EnrollmentPlacementRules.OriginAssignmentsToPreserve(all, Student, Year2027));
    }

    [Fact]
    public void GroupFromOtherSchool_IsRejected()
    {
        var error = EnrollmentPlacementRules.ValidateCatalogScope(
            School, OtherSchool, School, School, Grade, GroupA);
        Assert.NotNull(error);
    }

    [Fact]
    public void DuplicateSamePlacement_IsRejected()
    {
        var error = EnrollmentPlacementRules.ValidateOperation(
            EnrollmentOperation.ChangePlacement,
            [Active(Year2026, GroupA, ShiftM)],
            Student, Year2026, Grade, GroupA, ShiftM);
        Assert.NotNull(error);
    }
}

public class EnrollmentAcademicRulesTests
{
    [Fact]
    public void Promotes_WhenFailedSubjectsAtMostThree()
    {
        Assert.True(EnrollmentAcademicRules.Promotes(0));
        Assert.True(EnrollmentAcademicRules.Promotes(3));
        Assert.False(EnrollmentAcademicRules.Promotes(4));
        Assert.Equal("Promoción", EnrollmentAcademicRules.OutcomeLabel(2));
        Assert.Equal("Repitencia", EnrollmentAcademicRules.OutcomeLabel(5));
    }

    [Fact]
    public void NextGrade_FollowsCatalogOrder()
    {
        Assert.Equal("8°", EnrollmentAcademicRules.NextGradeName("7°"));
        Assert.Equal("12°", EnrollmentAcademicRules.NextGradeName("11°"));
        Assert.Null(EnrollmentAcademicRules.NextGradeName("12°"));
        Assert.True(EnrollmentAcademicRules.IsLastGrade("12°"));
    }

    [Fact]
    public void PreviewToken_ChangesWhenDestinationChanges()
    {
        var origin = Guid.NewGuid();
        var dest = Guid.NewGuid();
        var promote = Guid.NewGuid();
        var repeat = Guid.NewGuid();
        var students = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var a = EnrollmentAcademicRules.PreviewToken(origin, dest, promote, repeat, students);
        var b = EnrollmentAcademicRules.PreviewToken(origin, dest, Guid.NewGuid(), repeat, students);
        Assert.NotEqual(a, b);
        Assert.Equal(a, EnrollmentAcademicRules.PreviewToken(origin, dest, promote, repeat, students.Reverse()));
    }

    [Fact]
    public void GroupMustMatchDestinationGrade()
    {
        Assert.True(EnrollmentAcademicRules.GroupMatchesGrade("8°", "8°"));
        Assert.False(EnrollmentAcademicRules.GroupMatchesGrade("7°", "8°"));
    }
}

public class AcademicYearRulesTests
{
    [Fact]
    public void EndMustBeAfterStart()
    {
        Assert.False(AcademicYearRules.DatesAreValid(new DateTime(2027, 12, 1), new DateTime(2027, 3, 1)));
        Assert.True(AcademicYearRules.DatesAreValid(new DateTime(2027, 3, 1), new DateTime(2027, 12, 15)));
    }

    [Fact]
    public void DuplicateName_IsDetected()
    {
        var existing = new[] { (Guid.NewGuid(), "2026"), (Guid.NewGuid(), "2027") };
        Assert.True(AcademicYearRules.NameConflicts("2026", null, existing));
        Assert.False(AcademicYearRules.NameConflicts("2028", null, existing));
    }

    [Fact]
    public void StatusLabels()
    {
        Assert.Equal("Activo", AcademicYearRules.StatusLabel(true, null));
        Assert.Equal("Planificado", AcademicYearRules.StatusLabel(false, null));
        Assert.Equal("Cerrado", AcademicYearRules.StatusLabel(false, DateTime.UtcNow));
    }

    [Fact]
    public void PlannedYear_CanEnroll_ClosedCannot()
    {
        Assert.True(AcademicYearRules.CanEnroll(false, null));
        Assert.False(AcademicYearRules.CanEnroll(false, DateTime.UtcNow));
    }
}
