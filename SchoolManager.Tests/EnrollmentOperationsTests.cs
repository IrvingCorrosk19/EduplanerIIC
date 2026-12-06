using Microsoft.EntityFrameworkCore;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Implementations;

namespace SchoolManager.Tests;

public class EnrollmentOperationsTests
{
    private static readonly Guid SchoolA = Guid.NewGuid();
    private static readonly Guid SchoolB = Guid.NewGuid();
    private static readonly Guid Year2026 = Guid.NewGuid();
    private static readonly Guid Year2027 = Guid.NewGuid();
    private static readonly Guid Grade7 = Guid.NewGuid();
    private static readonly Guid Grade8 = Guid.NewGuid();
    private static readonly Guid Group7A = Guid.NewGuid();
    private static readonly Guid Group8A = Guid.NewGuid();
    private static readonly Guid PromoteStudent = Guid.NewGuid();
    private static readonly Guid RepeatStudent = Guid.NewGuid();
    private static readonly Guid WithdrawnStudent = Guid.NewGuid();
    private static readonly Guid AlreadyDestStudent = Guid.NewGuid();
    private static readonly Guid PeerStudent = Guid.NewGuid();
    private static readonly Guid OtherSchoolStudent = Guid.NewGuid();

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
            Id = Year2026, SchoolId = SchoolA, Name = "2026", IsActive = true,
            StartDate = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow
        });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = Year2027, SchoolId = SchoolA, Name = "2027", IsActive = false,
            StartDate = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2027, 12, 15, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow
        });
        ctx.GradeLevels.Add(new GradeLevel { Id = Grade7, SchoolId = SchoolA, Name = "7°" });
        ctx.GradeLevels.Add(new GradeLevel { Id = Grade8, SchoolId = SchoolA, Name = "8°" });
        ctx.Groups.Add(new Group { Id = Group7A, SchoolId = SchoolA, Name = "A", Grade = "7°" });
        ctx.Groups.Add(new Group { Id = Group8A, SchoolId = SchoolA, Name = "A", Grade = "8°" });
        AddStudent(ctx, PromoteStudent, SchoolA, "Promo");
        AddStudent(ctx, RepeatStudent, SchoolA, "Repite");
        AddStudent(ctx, WithdrawnStudent, SchoolA, "Retiro");
        AddStudent(ctx, AlreadyDestStudent, SchoolA, "YaDest");
        AddStudent(ctx, PeerStudent, SchoolA, "Companero");
        AddStudent(ctx, OtherSchoolStudent, SchoolB, "OtroColegio");
        Assign(ctx, PromoteStudent, Grade7, Group7A, Year2026, true);
        Assign(ctx, RepeatStudent, Grade7, Group7A, Year2026, true);
        Assign(ctx, WithdrawnStudent, Grade7, Group7A, Year2026, false);
        Assign(ctx, AlreadyDestStudent, Grade7, Group7A, Year2026, true);
        Assign(ctx, AlreadyDestStudent, Grade8, Group8A, Year2027, true);
        Assign(ctx, PeerStudent, Grade7, Group7A, Year2026, true);
        Assign(ctx, OtherSchoolStudent, Grade7, Group7A, Year2026, true);
        for (var i = 0; i < 4; i++)
        {
            var subjectId = Guid.NewGuid();
            var activityId = Guid.NewGuid();
            ctx.Activities.Add(new Activity
            {
                Id = activityId,
                SchoolId = SchoolA,
                SubjectId = subjectId,
                Name = "Act " + i,
                Type = "tarea",
                CreatedAt = DateTime.UtcNow
            });
            ctx.StudentActivityScores.Add(new StudentActivityScore
            {
                Id = Guid.NewGuid(),
                SchoolId = SchoolA,
                StudentId = RepeatStudent,
                ActivityId = activityId,
                Score = 1.0m,
                CreatedAt = DateTime.UtcNow,
                AcademicYearId = Year2026
            });
        }
        ctx.SaveChanges();
        return ctx;
    }

    private static void AddStudent(SchoolDbContext ctx, Guid id, Guid school, string name)
    {
        ctx.Users.Add(new User
        {
            Id = id, SchoolId = school, Name = name, LastName = "QA",
            Email = name.ToLowerInvariant() + "@qa.test", PasswordHash = "x",
            Role = "estudiante", DocumentId = id.ToString("N")[..8], CreatedAt = DateTime.UtcNow
        });
    }

    private static void Assign(SchoolDbContext ctx, Guid student, Guid grade, Guid group, Guid year, bool active)
    {
        ctx.StudentAssignments.Add(new StudentAssignment
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            GradeId = grade,
            GroupId = group,
            AcademicYearId = year,
            IsActive = active,
            CreatedAt = DateTime.UtcNow,
            EndDate = active ? null : DateTime.UtcNow.Date
        });
    }

    [Fact]
    public async Task Withdraw_DeactivatesOnce_AndKeepsPeers()
    {
        await using var ctx = Ctx();
        var svc = new EnrollmentPlacementService(ctx);
        var first = await svc.WithdrawAsync(new EnrollmentWithdrawRequest
        {
            SchoolId = SchoolA,
            StudentId = PromoteStudent,
            AcademicYearId = Year2026,
            Reason = "Traslado sintético",
            EffectiveOn = DateTime.UtcNow.Date,
            OperatorUserId = Guid.NewGuid()
        });
        Assert.True(first.Success);
        Assert.False(ctx.StudentAssignments.Single(a => a.StudentId == PromoteStudent && a.AcademicYearId == Year2026).IsActive);
        Assert.Single(ctx.EnrollmentEvents.Where(e => e.StudentId == PromoteStudent && e.EventType == "Withdraw"));

        var retry = await svc.WithdrawAsync(new EnrollmentWithdrawRequest
        {
            SchoolId = SchoolA,
            StudentId = PromoteStudent,
            AcademicYearId = Year2026,
            Reason = "Reintento",
            EffectiveOn = DateTime.UtcNow.Date
        });
        Assert.False(retry.Success);
        Assert.True(retry.DuplicateRejected);
        Assert.Single(ctx.EnrollmentEvents.Where(e => e.StudentId == PromoteStudent));
        Assert.True(ctx.StudentAssignments.Single(a => a.StudentId == PeerStudent && a.AcademicYearId == Year2026).IsActive);
        Assert.True(ctx.StudentAssignments.Single(a => a.StudentId == OtherSchoolStudent).IsActive);
    }

    [Fact]
    public async Task BulkPreview_MixedLot_DocumentsEachRow()
    {
        await using var ctx = Ctx();
        var svc = new EnrollmentPlacementService(ctx);
        var preview = await svc.PreviewBulkAsync(new EnrollmentBulkPreviewRequest
        {
            SchoolId = SchoolA,
            OriginYearId = Year2026,
            DestYearId = Year2027,
            PromoteGroupId = Group8A,
            RepeatGroupId = Group7A,
            StudentIds =
            [
                PromoteStudent, RepeatStudent, WithdrawnStudent, AlreadyDestStudent, PeerStudent
            ]
        });

        Assert.Equal(5, preview.Selected);
        var byId = preview.Rows.ToDictionary(r => r.StudentId);
        Assert.True(byId[PromoteStudent].Eligible);
        Assert.Equal("Promoción", byId[PromoteStudent].Outcome);
        Assert.Equal("8°", byId[PromoteStudent].DestGradeName);
        Assert.True(byId[RepeatStudent].Eligible);
        Assert.Equal("Repitencia", byId[RepeatStudent].Outcome);
        Assert.Equal("7°", byId[RepeatStudent].DestGradeName);
        Assert.False(byId[WithdrawnStudent].Eligible);
        Assert.Contains("retirado", byId[WithdrawnStudent].Reason, StringComparison.OrdinalIgnoreCase);
        Assert.False(byId[AlreadyDestStudent].Eligible);
        Assert.Contains("ya matriculado", byId[AlreadyDestStudent].Reason, StringComparison.OrdinalIgnoreCase);
        Assert.True(byId[PeerStudent].Eligible);
    }

    [Fact]
    public async Task BulkPreview_InvalidDestinationGroup_ExcludesPromote()
    {
        await using var ctx = Ctx();
        var svc = new EnrollmentPlacementService(ctx);
        var preview = await svc.PreviewBulkAsync(new EnrollmentBulkPreviewRequest
        {
            SchoolId = SchoolA,
            OriginYearId = Year2026,
            DestYearId = Year2027,
            PromoteGroupId = Group7A,
            RepeatGroupId = Group7A,
            StudentIds = [PromoteStudent]
        });
        var row = Assert.Single(preview.Rows);
        Assert.False(row.Eligible);
        Assert.Contains("inválid", row.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BulkConfirm_RejectsStalePreview_ThenAppliesEligible()
    {
        await using var ctx = Ctx();
        var svc = new EnrollmentPlacementService(ctx);
        var request = new EnrollmentBulkPreviewRequest
        {
            SchoolId = SchoolA,
            OriginYearId = Year2026,
            DestYearId = Year2027,
            PromoteGroupId = Group8A,
            RepeatGroupId = Group7A,
            StudentIds = [PromoteStudent, WithdrawnStudent]
        };
        var stale = await svc.ConfirmBulkAsync(request, "token-viejo", Guid.NewGuid());
        Assert.True(stale.StalePreview);
        Assert.False(stale.Success);
        Assert.Empty(ctx.StudentAssignments.Where(a => a.StudentId == PromoteStudent && a.AcademicYearId == Year2027));

        var preview = await svc.PreviewBulkAsync(request);
        var confirm = await svc.ConfirmBulkAsync(request, preview.PreviewToken, Guid.NewGuid());
        Assert.Equal(1, confirm.Applied);
        Assert.Equal(1, confirm.Skipped);
        Assert.True(ctx.StudentAssignments.Any(a => a.StudentId == PromoteStudent && a.AcademicYearId == Year2027 && a.IsActive));
        Assert.True(ctx.StudentAssignments.Single(a => a.StudentId == PromoteStudent && a.AcademicYearId == Year2026).IsActive);

        var retry = await svc.ConfirmBulkAsync(request, preview.PreviewToken, Guid.NewGuid());
        Assert.Equal(0, retry.Applied);
        Assert.Equal(1, ctx.StudentAssignments.Count(a => a.StudentId == PromoteStudent && a.AcademicYearId == Year2027 && a.IsActive));
    }
}
