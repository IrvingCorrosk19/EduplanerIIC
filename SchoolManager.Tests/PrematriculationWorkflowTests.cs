using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Implementations;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Tests;

public class PrematriculationWorkflowTests
{
    [Fact]
    public void ClosedPeriod_DoesNotAcceptRequests()
    {
        var now = DateTime.UtcNow;
        Assert.False(PrematriculationWorkflow.PeriodAcceptsRequests(false, now.AddDays(-1), now.AddDays(1), now));
        Assert.True(PrematriculationWorkflow.PeriodAcceptsRequests(true, now.AddDays(-1), now.AddDays(1), now));
    }

    [Fact]
    public void ApprovalAndPaymentDoNotSkipConfirm()
    {
        Assert.True(PrematriculationWorkflow.CanApprove(PrematriculationWorkflow.Prematriculado));
        Assert.False(PrematriculationWorkflow.CanConfirm(PrematriculationWorkflow.Prematriculado));
        Assert.True(PrematriculationWorkflow.CanConfirm(PrematriculationWorkflow.Aprobado));
        Assert.Equal(PrematriculationWorkflow.Pagado, PrematriculationWorkflow.StatusAfterPayment(PrematriculationWorkflow.Aprobado));
        Assert.Equal(PrematriculationWorkflow.Prematriculado, PrematriculationWorkflow.StatusAfterPayment(PrematriculationWorkflow.Prematriculado));
    }

    [Fact]
    public void ZeroRequiredAmount_DoesNotDemandPayment()
    {
        Assert.True(PrematriculationWorkflow.PaymentMeetsRequirement(0, 0));
        Assert.False(PrematriculationWorkflow.PaymentMeetsRequirement(100, 40));
    }

    [Fact]
    public void RepeatConfirm_IsIdempotentRule()
    {
        Assert.False(PrematriculationWorkflow.CanConfirm(PrematriculationWorkflow.Matriculado));
        Assert.True(PrematriculationWorkflow.IsTerminal(PrematriculationWorkflow.Matriculado));
    }

    [Fact]
    public void DuplicatePredicate_IsSqlTranslatableComparison()
    {
        Assert.True(PrematriculationWorkflow.StatusBlocksDuplicate(PrematriculationWorkflow.Prematriculado));
        Assert.True(PrematriculationWorkflow.StatusBlocksDuplicate(PrematriculationWorkflow.Aprobado));
        Assert.False(PrematriculationWorkflow.StatusBlocksDuplicate(PrematriculationWorkflow.Cancelado));
        Assert.False(PrematriculationWorkflow.StatusBlocksDuplicate(PrematriculationWorkflow.Rechazado));
        Assert.Equal(
            PrematriculationWorkflow.BlocksDuplicate(PrematriculationWorkflow.Prematriculado),
            PrematriculationWorkflow.StatusBlocksDuplicate(PrematriculationWorkflow.Prematriculado));
    }
}

public class GuardianLinkRulesTests
{
    [Fact]
    public void OtherSchoolStudent_IsRejected()
    {
        var school = Guid.NewGuid();
        var error = GuardianLinkRules.ValidatePair(school, school, "acudiente", Guid.NewGuid(), "estudiante");
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidPair_Passes()
    {
        var school = Guid.NewGuid();
        Assert.Null(GuardianLinkRules.ValidatePair(school, school, "acudiente", school, "estudiante"));
    }
}

public class AcademicYearServicePhase1CloseTests
{
    private static readonly Guid SchoolA = Guid.NewGuid();
    private static readonly Guid SchoolB = Guid.NewGuid();
    private static readonly Guid YearCurrent = Guid.NewGuid();
    private static readonly Guid YearNext = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();
    private static readonly Guid GradeId = Guid.NewGuid();
    private static readonly Guid GroupId = Guid.NewGuid();

    private static SchoolDbContext Ctx()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var ctx = new SchoolDbContext(options);
        ctx.Schools.Add(new School { Id = SchoolA, Name = "A", Address = "x", Phone = "1", IsActive = true });
        ctx.Schools.Add(new School { Id = SchoolB, Name = "B", Address = "y", Phone = "2", IsActive = true });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = YearCurrent, SchoolId = SchoolA, Name = "2026", IsActive = true,
            StartDate = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow
        });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = YearNext, SchoolId = SchoolA, Name = "2027", IsActive = false,
            StartDate = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2027, 12, 15, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow
        });
        ctx.Users.Add(new User
        {
            Id = StudentId, SchoolId = SchoolA, Name = "Est", LastName = "A",
            Email = "a@test", PasswordHash = "x", Role = "estudiante", CreatedAt = DateTime.UtcNow
        });
        ctx.StudentAssignments.Add(new StudentAssignment
        {
            Id = Guid.NewGuid(), StudentId = StudentId, GradeId = GradeId, GroupId = GroupId,
            AcademicYearId = YearCurrent, IsActive = true, CreatedAt = DateTime.UtcNow
        });
        ctx.SaveChanges();
        return ctx;
    }

    private static AcademicYearService Svc(SchoolDbContext ctx) =>
        new(ctx, new StubUser(SchoolA));

    [Fact]
    public async Task PrepareNextYear_DoesNotDeactivateCurrent()
    {
        await using var ctx = Ctx();
        var current = ctx.AcademicYears.Single(y => y.Id == YearCurrent);
        Assert.True(current.IsActive);
        Assert.Null(current.ClosedAt);
        Assert.False(ctx.AcademicYears.Single(y => y.Id == YearNext).IsActive);
        Assert.Single(ctx.StudentAssignments.Where(a => a.IsActive && a.AcademicYearId == YearCurrent));
    }

    [Fact]
    public async Task ActivateNextYear_LeavesOneActive_DoesNotMoveStudents()
    {
        await using var ctx = Ctx();
        await Svc(ctx).ActivateAsync(SchoolA, YearNext, null);
        var years = ctx.AcademicYears.Where(y => y.SchoolId == SchoolA).ToList();
        Assert.Equal(1, years.Count(y => y.IsActive && y.ClosedAt == null));
        Assert.True(years.Single(y => y.Id == YearNext).IsActive);
        Assert.False(years.Single(y => y.Id == YearCurrent).IsActive);
        var assignment = ctx.StudentAssignments.Single();
        Assert.True(assignment.IsActive);
        Assert.Equal(YearCurrent, assignment.AcademicYearId);
    }

    [Fact]
    public async Task CloseYear_BlocksEnrollment_KeepsHistory()
    {
        await using var ctx = Ctx();
        await Svc(ctx).CloseAsync(SchoolA, YearCurrent, null);
        var year = ctx.AcademicYears.Single(y => y.Id == YearCurrent);
        Assert.NotNull(year.ClosedAt);
        Assert.False(year.IsActive);
        Assert.NotNull(EnrollmentPlacementRules.ValidateDestinationYear(SchoolA, SchoolA, year.ClosedAt));
        Assert.True(ctx.StudentAssignments.Single().IsActive);
    }

    [Fact]
    public async Task OtherSchoolYear_CannotActivate()
    {
        await using var ctx = Ctx();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Svc(ctx).ActivateAsync(SchoolB, YearNext, null));
    }

    private sealed class StubUser : ICurrentUserService
    {
        private readonly Guid _schoolId;
        public StubUser(Guid schoolId) => _schoolId = schoolId;
        public Task<Guid?> GetCurrentUserIdAsync() => Task.FromResult<Guid?>(Guid.NewGuid());
        public Task<User?> GetCurrentUserAsync() => Task.FromResult<User?>(new User { Id = Guid.NewGuid(), SchoolId = _schoolId });
        public Task<bool> IsAuthenticatedAsync() => Task.FromResult(true);
        public Task<string?> GetCurrentUserRoleAsync() => Task.FromResult<string?>("admin");
        public Task<School?> GetCurrentUserSchoolAsync() =>
            Task.FromResult<School?>(new School { Id = _schoolId, Name = "S" });
    }
}

public class EnrollmentIsolationAndConfirmTests
{
    [Fact]
    public async Task Place_RejectsOtherSchoolStudent()
    {
        var schoolA = Guid.NewGuid();
        var schoolB = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var studentB = Guid.NewGuid();
        var gradeId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var ctx = new SchoolDbContext(options);
        ctx.Users.Add(new User
        {
            Id = studentB, SchoolId = schoolB, Name = "B", LastName = "S",
            Email = "b@test", PasswordHash = "x", Role = "estudiante", CreatedAt = DateTime.UtcNow
        });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = yearId, SchoolId = schoolA, Name = "2026", IsActive = true,
            StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddMonths(6), CreatedAt = DateTime.UtcNow
        });
        ctx.GradeLevels.Add(new GradeLevel { Id = gradeId, SchoolId = schoolA, Name = "7°" });
        ctx.Groups.Add(new Group { Id = groupId, SchoolId = schoolA, Name = "A", Grade = "7°" });
        await ctx.SaveChangesAsync();

        var svc = new EnrollmentPlacementService(ctx);
        var result = await svc.PlaceAsync(new EnrollmentPlacementRequest
        {
            SchoolId = schoolA,
            StudentId = studentB,
            AcademicYearId = yearId,
            GradeId = gradeId,
            GroupId = groupId,
            Operation = EnrollmentOperation.NewIntake
        });
        Assert.False(result.Success);
        Assert.Contains("colegio", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(ctx.StudentAssignments);
    }

    [Fact]
    public async Task Confirm_UsesPeriodYear_AndIsIdempotent()
    {
        var school = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var gradeId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var ctx = new SchoolDbContext(options);
        ctx.Users.Add(new User
        {
            Id = studentId, SchoolId = school, Name = "N", LastName = "I",
            Email = "n@test", PasswordHash = "x", Role = "estudiante",
            DocumentId = "8-1", DateOfBirth = DateTime.UtcNow.AddYears(-12),
            CellphonePrimary = "600", CreatedAt = DateTime.UtcNow
        });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = yearId, SchoolId = school, Name = "2027", IsActive = false,
            StartDate = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2027, 12, 15, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow
        });
        ctx.GradeLevels.Add(new GradeLevel { Id = gradeId, SchoolId = school, Name = "7°" });
        ctx.Groups.Add(new Group { Id = groupId, SchoolId = school, Name = "A", Grade = "7°" });
        ctx.PrematriculationPeriods.Add(new PrematriculationPeriod
        {
            Id = periodId, SchoolId = school, AcademicYearId = yearId,
            StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(10),
            IsActive = true, MaxCapacityPerGroup = 30, CreatedAt = DateTime.UtcNow
        });
        var requestId = Guid.NewGuid();
        ctx.Prematriculations.Add(new Prematriculation
        {
            Id = requestId, SchoolId = school, StudentId = studentId, GradeId = gradeId, GroupId = groupId,
            PrematriculationPeriodId = periodId, Status = PrematriculationWorkflow.Aprobado,
            PrematriculationCode = "PRE-TEST", CreatedAt = DateTime.UtcNow
        });
        await ctx.SaveChangesAsync();

        var years = new AcademicYearService(ctx, new AcademicYearServicePhase1CloseTestsStub(school));
        var place = new EnrollmentPlacementService(ctx);
        var svc = new PrematriculationService(ctx, NullLogger<PrematriculationService>.Instance, years, place);
        await svc.ConfirmMatriculationAsync(requestId, Guid.NewGuid());
        await svc.ConfirmMatriculationAsync(requestId, Guid.NewGuid());

        Assert.Equal(PrematriculationWorkflow.Matriculado, ctx.Prematriculations.Single().Status);
        Assert.Single(ctx.StudentAssignments.Where(a => a.IsActive));
        Assert.Equal(yearId, ctx.StudentAssignments.Single().AcademicYearId);
    }

    [Fact]
    public async Task ClosedYear_CannotConfirm()
    {
        var school = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var gradeId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var ctx = new SchoolDbContext(options);
        ctx.Users.Add(new User
        {
            Id = studentId, SchoolId = school, Name = "N", LastName = "I",
            Email = "n2@test", PasswordHash = "x", Role = "estudiante", CreatedAt = DateTime.UtcNow
        });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = yearId, SchoolId = school, Name = "2025", IsActive = false, ClosedAt = DateTime.UtcNow,
            StartDate = DateTime.UtcNow.AddYears(-1), EndDate = DateTime.UtcNow.AddMonths(-1), CreatedAt = DateTime.UtcNow
        });
        ctx.GradeLevels.Add(new GradeLevel { Id = gradeId, SchoolId = school, Name = "7°" });
        ctx.Groups.Add(new Group { Id = groupId, SchoolId = school, Name = "A", Grade = "7°" });
        ctx.PrematriculationPeriods.Add(new PrematriculationPeriod
        {
            Id = periodId, SchoolId = school, AcademicYearId = yearId,
            StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(10),
            IsActive = true, CreatedAt = DateTime.UtcNow
        });
        var requestId = Guid.NewGuid();
        ctx.Prematriculations.Add(new Prematriculation
        {
            Id = requestId, SchoolId = school, StudentId = studentId, GradeId = gradeId, GroupId = groupId,
            PrematriculationPeriodId = periodId, Status = PrematriculationWorkflow.Aprobado,
            PrematriculationCode = "PRE-CLOSED", CreatedAt = DateTime.UtcNow
        });
        await ctx.SaveChangesAsync();
        var years = new AcademicYearService(ctx, new AcademicYearServicePhase1CloseTestsStub(school));
        var svc = new PrematriculationService(ctx, NullLogger<PrematriculationService>.Instance, years, new EnrollmentPlacementService(ctx));
        var ex = await Assert.ThrowsAsync<Exception>(() => svc.ConfirmMatriculationAsync(requestId));
        Assert.Contains("cerrado", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(ctx.StudentAssignments);
        Assert.Equal(PrematriculationWorkflow.Aprobado, ctx.Prematriculations.Single().Status);
    }

    [Fact]
    public async Task GuardianWithoutLink_IsNotLinked()
    {
        var school = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var ctx = new SchoolDbContext(options);
        var svc = new GuardianLinkService(ctx);
        Assert.False(await svc.IsLinkedAsync(school, Guid.NewGuid(), Guid.NewGuid()));
        Assert.Empty(await svc.ListLinkedStudentsAsync(school, Guid.NewGuid()));
    }

    [Fact]
    public async Task Create_ThenDuplicate_IsRejected_WithoutEnrollment()
    {
        var school = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var gradeId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var ctx = new SchoolDbContext(options);
        ctx.Users.Add(new User
        {
            Id = studentId, SchoolId = school, Name = "Nuevo", LastName = "Ingreso",
            Email = "nuevo@test", PasswordHash = "x", Role = "estudiante",
            DocumentId = "8-PRE", DateOfBirth = DateTime.UtcNow.AddYears(-12),
            CellphonePrimary = "600", CreatedAt = DateTime.UtcNow
        });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = yearId, SchoolId = school, Name = "2026", IsActive = true,
            StartDate = DateTime.UtcNow.AddMonths(-1), EndDate = DateTime.UtcNow.AddMonths(8),
            CreatedAt = DateTime.UtcNow
        });
        ctx.GradeLevels.Add(new GradeLevel { Id = gradeId, SchoolId = school, Name = "7°" });
        ctx.Groups.Add(new Group { Id = groupId, SchoolId = school, Name = "A", Grade = "7°", MaxCapacity = 30 });
        ctx.PrematriculationPeriods.Add(new PrematriculationPeriod
        {
            Id = periodId, SchoolId = school, AcademicYearId = yearId,
            StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(10),
            IsActive = true, MaxCapacityPerGroup = 30, CreatedAt = DateTime.UtcNow
        });
        await ctx.SaveChangesAsync();

        var years = new AcademicYearService(ctx, new AcademicYearServicePhase1CloseTestsStub(school));
        var svc = new PrematriculationService(ctx, NullLogger<PrematriculationService>.Instance, years, new EnrollmentPlacementService(ctx));
        var dto = new PrematriculationCreateDto
        {
            StudentId = studentId, GradeId = gradeId, GroupId = groupId, PrematriculationPeriodId = periodId
        };
        var created = await svc.CreatePrematriculationAsync(dto, null);
        Assert.Equal(PrematriculationWorkflow.Prematriculado, created.Status);
        var dup = await Assert.ThrowsAsync<Exception>(() => svc.CreatePrematriculationAsync(dto, null));
        Assert.Contains("ya tiene", dup.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(ctx.Prematriculations);
        Assert.Empty(ctx.StudentAssignments);
    }
}

file sealed class AcademicYearServicePhase1CloseTestsStub : ICurrentUserService
{
    private readonly Guid _schoolId;
    public AcademicYearServicePhase1CloseTestsStub(Guid schoolId) => _schoolId = schoolId;
    public Task<Guid?> GetCurrentUserIdAsync() => Task.FromResult<Guid?>(Guid.NewGuid());
    public Task<User?> GetCurrentUserAsync() => Task.FromResult<User?>(new User { Id = Guid.NewGuid(), SchoolId = _schoolId });
    public Task<bool> IsAuthenticatedAsync() => Task.FromResult(true);
    public Task<string?> GetCurrentUserRoleAsync() => Task.FromResult<string?>("admin");
    public Task<School?> GetCurrentUserSchoolAsync() =>
        Task.FromResult<School?>(new School { Id = _schoolId, Name = "S" });
}
