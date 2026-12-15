using Microsoft.EntityFrameworkCore;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Implementations;

namespace SchoolManager.Tests;

public class RehabilitationDecisionBatchTests
{
    [Fact]
    public async Task DecideMany_KeepsCaseVersion_AndMatchesSingleDecide()
    {
        await using var ctx = await Seed();
        var school = ctx.Schools.Single().Id;
        var year = ctx.AcademicYears.Single().Id;
        var promoted = ctx.Users.Single(u => u.Name == "Cerrado").Id;
        var review = ctx.Users.Single(u => u.Name == "Futa").Id;
        var openStudent = ctx.Users.Single(u => u.Name == "SinExpediente").Id;
        var service = new RehabilitationService(ctx);

        var many = await service.DecideManyAsync(school, year, [promoted, review, openStudent]);
        var singlePromoted = await service.DecideAsync(school, year, promoted);
        var singleReview = await service.DecideAsync(school, year, review);

        Assert.Equal(singlePromoted, many[promoted]);
        Assert.Equal(singleReview, many[review]);
        Assert.True(many[promoted].Applies);
        Assert.True(many[promoted].Promotes);
        Assert.False(many[promoted].Block);
        Assert.True(many[review].Block);
        Assert.False(many[review].Promotes);
        Assert.Equal("Cierre en promoción.", many[promoted].Message);
        Assert.Equal(4, ctx.RehabilitationCases.Single(c => c.StudentId == promoted).PolicyVersion);
        Assert.Equal(RehabilitationRules.Promoted, ctx.RehabilitationCases.Single(c => c.StudentId == promoted).Status);
        Assert.Equal(RehabilitationRules.Review, ctx.RehabilitationCases.Single(c => c.StudentId == review).Status);
        Assert.True(many[openStudent].Block);
        Assert.Equal(9, ctx.RehabilitationPolicies.Single().Version);
    }

    private static async Task<SchoolDbContext> Seed()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var ctx = new SchoolDbContext(options);
        var school = Guid.NewGuid();
        var year = Guid.NewGuid();
        var grade = Guid.NewGuid();
        var group = Guid.NewGuid();
        var policy = Guid.NewGuid();
        ctx.Schools.Add(new School { Id = school, Name = "A", Address = "a", Phone = "1", IsActive = true });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = year, SchoolId = school, Name = "2026", IsActive = true,
            StartDate = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow
        });
        ctx.GradeLevels.Add(new GradeLevel { Id = grade, SchoolId = school, Name = "7°" });
        ctx.Groups.Add(new Group { Id = group, SchoolId = school, Name = "A", Grade = "7°", Shift = "Matutina" });
        ctx.RehabilitationPolicies.Add(new RehabilitationPolicy
        {
            Id = policy, SchoolId = school, AcademicYearId = year, Version = 9,
            Status = RehabilitationRulesStatus.Active, EligibleCounts = "1,2,3",
            PassingGrade = 3.0m, AllGrades = true, AllShifts = true, AttemptsPerSubject = 1,
            PartialMode = RehabilitationRules.PartialRepeat, CreatedAt = DateTime.UtcNow
        });
        var promoted = User(school, "Cerrado");
        var review = User(school, "Futa");
        var open = User(school, "SinExpediente");
        ctx.Users.AddRange(promoted, review, open);
        foreach (var student in new[] { promoted, review, open })
        {
            ctx.StudentAssignments.Add(new StudentAssignment
            {
                Id = Guid.NewGuid(), StudentId = student.Id, GradeId = grade, GroupId = group,
                AcademicYearId = year, IsActive = true, CreatedAt = DateTime.UtcNow
            });
        }
        var subject = Guid.NewGuid();
        var activity = Guid.NewGuid();
        ctx.Subjects.Add(new Subject { Id = subject, SchoolId = school, Name = "Ciencias" });
        ctx.Activities.Add(new Activity
        {
            Id = activity, SchoolId = school, GroupId = group, SubjectId = subject,
            Name = "Examen", Type = "examen final", Trimester = "1T", CreatedAt = DateTime.UtcNow
        });
        ctx.StudentActivityScores.Add(new StudentActivityScore
        {
            Id = Guid.NewGuid(), SchoolId = null, StudentId = open.Id, ActivityId = activity,
            AcademicYearId = year, Score = 1.0m, CreatedAt = DateTime.UtcNow
        });
        var promotedCase = Case(school, year, promoted.Id, policy, 4, RehabilitationRules.Promoted, "Cierre en promoción.");
        var reviewCase = Case(school, year, review.Id, policy, 2, RehabilitationRules.Review, "Revisión académica.");
        ctx.RehabilitationCases.AddRange(promotedCase, reviewCase);
        await ctx.SaveChangesAsync();
        return ctx;
    }

    private static RehabilitationCase Case(Guid school, Guid year, Guid student, Guid policy, int version, string status, string reason) => new()
    {
        Id = Guid.NewGuid(),
        SchoolId = school,
        AcademicYearId = year,
        StudentId = student,
        PolicyId = policy,
        PolicyVersion = version,
        Status = status,
        Reason = reason,
        StateVersion = 6,
        CreatedAt = DateTime.UtcNow
    };

    private static User User(Guid school, string name) => new()
    {
        Id = Guid.NewGuid(), SchoolId = school, Name = name, LastName = "QA",
        Email = name.ToLowerInvariant() + "@qa.test", PasswordHash = "x", Role = "estudiante",
        DocumentId = Guid.NewGuid().ToString("N")[..8], CreatedAt = DateTime.UtcNow
    };
}
