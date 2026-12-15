using Microsoft.EntityFrameworkCore;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;

namespace SchoolManager.Tests;

public class EnrollmentFailedSubjectQueryTests
{
    [Fact]
    public async Task Count_KeepsThreshold_NullsAsZero_AndStudentsWithoutScores()
    {
        await using var ctx = await Seed();
        var school = ctx.Schools.Single(s => s.Name == "Colegio A").Id;
        var year = ctx.AcademicYears.Single(y => y.Name == "2026-A").Id;
        var passing = ctx.Users.Single(u => u.Name == "EnElUmbral").Id;
        var below = ctx.Users.Single(u => u.Name == "JustoDebajo").Id;
        var nulls = ctx.Users.Single(u => u.Name == "NotaNula").Id;
        var none = ctx.Users.Single(u => u.Name == "SinNotas").Id;
        var raw = ctx.Users.Single(u => u.Name == "SinTruncar").Id;

        var counts = await EnrollmentFailedSubjectQuery.CountFailedAsync(
            ctx.StudentActivityScores, school, year, [passing, below, nulls, none, raw]);

        Assert.Equal(0, counts[passing]);
        Assert.Equal(1, counts[below]);
        Assert.Equal(1, counts[nulls]);
        Assert.Equal(0, counts[none]);
        Assert.Equal(0, counts[raw]);
    }

    [Fact]
    public async Task Count_IgnoresForeignAndOtherYear_AndKeepsHistoricalNullSchool()
    {
        await using var ctx = await Seed();
        var schoolA = ctx.Schools.Single(s => s.Name == "Colegio A").Id;
        var yearA = ctx.AcademicYears.Single(y => y.Name == "2026-A").Id;
        var student = ctx.Users.Single(u => u.Name == "Historico").Id;

        var counts = await EnrollmentFailedSubjectQuery.CountFailedAsync(
            ctx.StudentActivityScores, schoolA, yearA, [student]);

        Assert.Equal(1, counts[student]);
    }

    [Fact]
    public void Projection_MatchesCalculator_ForRecovery_Missing_AndTruncation()
    {
        var subject = Guid.NewGuid();
        var student = Guid.NewGuid();
        var appreciation = Activity(subject, "1T", "notas de apreciación", "A");
        var daily = Activity(subject, "1T", "ejercicios diarios", "D");
        var exam = Activity(subject, "1T", "examen final", "E");
        var recovery = Activity(subject, "1T", "recuperación", "R");
        var second = Activity(subject, "2T", "examen final", "E2");
        var missing = Activity(subject, "3T", "examen final", "E3");
        var entities = new[]
        {
            Score(student, appreciation, 4.19m),
            Score(student, daily, 4.0m),
            Score(student, exam, 1.0m),
            Score(student, recovery, 5.0m),
            Score(student, second, 3.05m),
            Score(student, missing, null)
        };
        var projected = entities.Select(s => new RehabRosterScore(
            s.StudentId, s.ActivityId, s.Score, s.Activity.Name, s.Activity.Type, s.Activity.Trimester,
            s.Activity.SubjectId, s.Activity.Subject!.Name));

        var fromEntities = RehabRosterMath.BuildSubjects(entities);
        var fromProjection = RehabRosterMath.BuildFromProjection(projected);

        Assert.Equal(fromEntities, fromProjection);
        Assert.Null(fromEntities.Single().Annual);

        var recoveredSubject = Guid.NewGuid();
        var recoveredStudent = Guid.NewGuid();
        var recovered = new[]
        {
            Score(recoveredStudent, Activity(recoveredSubject, "1T", "notas de apreciación", "A"), 4.0m),
            Score(recoveredStudent, Activity(recoveredSubject, "1T", "ejercicios diarios", "D"), 4.0m),
            Score(recoveredStudent, Activity(recoveredSubject, "1T", "examen final", "E"), 1.0m),
            Score(recoveredStudent, Activity(recoveredSubject, "1T", "recuperación", "R"), 5.0m)
        };
        var recoveredProjection = RehabRosterMath.BuildFromProjection(recovered.Select(s => new RehabRosterScore(
            s.StudentId, s.ActivityId, s.Score, s.Activity.Name, s.Activity.Type, s.Activity.Trimester,
            s.Activity.SubjectId, s.Activity.Subject!.Name)));
        Assert.Equal(RehabRosterMath.BuildSubjects(recovered), recoveredProjection);
        Assert.Equal(4.3m, recoveredProjection.Single().Annual);
    }

    [Fact]
    public void Projection_CompletesAnnual_WhenEveryTrimesterHasAScore()
    {
        var subject = Guid.NewGuid();
        var student = Guid.NewGuid();
        var first = Activity(subject, "1T", "examen final", "E1");
        var second = Activity(subject, "2T", "examen final", "E2");
        var third = Activity(subject, "3T", "examen final", "E3");
        var entities = new[]
        {
            Score(student, first, 4.19m),
            Score(student, second, 3.0m),
            Score(student, third, 5.0m)
        };

        var built = RehabRosterMath.BuildFromProjection(entities.Select(s => new RehabRosterScore(
            s.StudentId, s.ActivityId, s.Score, s.Activity.Name, s.Activity.Type, s.Activity.Trimester,
            s.Activity.SubjectId, "Matemática")));

        var direct = RehabRosterMath.BuildSubjects(entities);
        Assert.Equal(direct.Single().Annual, built.Single().Annual);
        Assert.Equal("Matemática", built.Single().Name);
        Assert.Equal(4.0m, built.Single().Annual);
    }

    private static Activity Activity(Guid subject, string trimester, string type, string name) => new()
    {
        Id = Guid.NewGuid(),
        SubjectId = subject,
        Trimester = trimester,
        Type = type,
        Name = name,
        Subject = new Subject { Id = subject, Name = "Ciencias" }
    };

    private static StudentActivityScore Score(Guid student, Activity activity, decimal? score) => new()
    {
        Id = Guid.NewGuid(),
        StudentId = student,
        ActivityId = activity.Id,
        Score = score,
        Activity = activity
    };

    private static async Task<SchoolDbContext> Seed()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var ctx = new SchoolDbContext(options);
        var schoolA = Guid.NewGuid();
        var schoolB = Guid.NewGuid();
        var yearA = Guid.NewGuid();
        var yearA2 = Guid.NewGuid();
        var yearB = Guid.NewGuid();
        var groupA = Guid.NewGuid();
        var groupB = Guid.NewGuid();
        ctx.Schools.AddRange(
            new School { Id = schoolA, Name = "Colegio A", Address = "a", Phone = "1", IsActive = true },
            new School { Id = schoolB, Name = "Colegio B", Address = "b", Phone = "2", IsActive = true });
        ctx.AcademicYears.AddRange(
            Year(yearA, schoolA, "2026-A"),
            Year(yearA2, schoolA, "2025-A"),
            Year(yearB, schoolB, "2026-B"));
        ctx.Groups.AddRange(
            new Group { Id = groupA, SchoolId = schoolA, Name = "A", Grade = "7°" },
            new Group { Id = groupB, SchoolId = schoolB, Name = "B", Grade = "7°" });

        var passing = Student(schoolA, "EnElUmbral");
        var below = Student(schoolA, "JustoDebajo");
        var nulls = Student(schoolA, "NotaNula");
        var none = Student(schoolA, "SinNotas");
        var raw = Student(schoolA, "SinTruncar");
        var historical = Student(schoolA, "Historico");
        ctx.Users.AddRange(passing, below, nulls, none, raw, historical);

        var subjectPass = Guid.NewGuid();
        var subjectBelow = Guid.NewGuid();
        var subjectNull = Guid.NewGuid();
        var subjectRaw = Guid.NewGuid();
        var subjectOwn = Guid.NewGuid();
        var subjectForeign = Guid.NewGuid();
        var subjectOldYear = Guid.NewGuid();

        AddScore(ctx, passing, schoolA, yearA, groupA, subjectPass, 3.0m, 3.0m);
        AddScore(ctx, below, schoolA, yearA, groupA, subjectBelow, 2.9m, 3.0m);
        AddNullAndValue(ctx, nulls, schoolA, yearA, groupA, subjectNull, 5.9m);
        AddScore(ctx, raw, schoolA, yearA, groupA, subjectRaw, 3.04m);

        var ownActivity = AddActivity(ctx, schoolA, groupA, subjectOwn, "Propia");
        ctx.StudentActivityScores.Add(new StudentActivityScore
        {
            Id = Guid.NewGuid(),
            SchoolId = null,
            StudentId = historical.Id,
            ActivityId = ownActivity,
            AcademicYearId = yearA,
            Score = 1.0m,
            CreatedAt = DateTime.UtcNow
        });
        var foreign = AddActivity(ctx, schoolB, groupB, subjectForeign, "Ajena");
        ctx.StudentActivityScores.Add(new StudentActivityScore
        {
            Id = Guid.NewGuid(),
            SchoolId = null,
            StudentId = historical.Id,
            ActivityId = foreign,
            AcademicYearId = yearA,
            Score = 1.0m,
            CreatedAt = DateTime.UtcNow
        });
        var oldYear = AddActivity(ctx, schoolA, groupA, subjectOldYear, "OtroAnio");
        ctx.StudentActivityScores.Add(new StudentActivityScore
        {
            Id = Guid.NewGuid(),
            SchoolId = null,
            StudentId = historical.Id,
            ActivityId = oldYear,
            AcademicYearId = yearA2,
            Score = 1.0m,
            CreatedAt = DateTime.UtcNow
        });

        await ctx.SaveChangesAsync();
        return ctx;
    }

    private static void AddScore(SchoolDbContext ctx, User student, Guid school, Guid year, Guid group, Guid subject, params decimal[] scores)
    {
        foreach (var score in scores)
        {
            var activity = AddActivity(ctx, school, group, subject, "Act");
            ctx.StudentActivityScores.Add(new StudentActivityScore
            {
                Id = Guid.NewGuid(),
                SchoolId = school,
                StudentId = student.Id,
                ActivityId = activity,
                AcademicYearId = year,
                Score = score,
                CreatedAt = DateTime.UtcNow
            });
        }
    }

    private static void AddNullAndValue(SchoolDbContext ctx, User student, Guid school, Guid year, Guid group, Guid subject, decimal other)
    {
        var empty = AddActivity(ctx, school, group, subject, "Vacia");
        var filled = AddActivity(ctx, school, group, subject, "Llena");
        ctx.StudentActivityScores.AddRange(
            new StudentActivityScore
            {
                Id = Guid.NewGuid(), SchoolId = null, StudentId = student.Id, ActivityId = empty,
                AcademicYearId = year, Score = null, CreatedAt = DateTime.UtcNow
            },
            new StudentActivityScore
            {
                Id = Guid.NewGuid(), SchoolId = school, StudentId = student.Id, ActivityId = filled,
                AcademicYearId = year, Score = other, CreatedAt = DateTime.UtcNow
            });
    }

    private static Guid AddActivity(SchoolDbContext ctx, Guid? school, Guid group, Guid subject, string name)
    {
        var id = Guid.NewGuid();
        ctx.Activities.Add(new Activity
        {
            Id = id,
            SchoolId = school,
            GroupId = group,
            SubjectId = subject,
            Name = name,
            Type = "examen final",
            Trimester = "1T",
            CreatedAt = DateTime.UtcNow
        });
        if (!ctx.Subjects.Local.Any(s => s.Id == subject))
            ctx.Subjects.Add(new Subject { Id = subject, Name = name, SchoolId = school });
        return id;
    }

    private static AcademicYear Year(Guid id, Guid school, string name) => new()
    {
        Id = id,
        SchoolId = school,
        Name = name,
        IsActive = true,
        StartDate = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
        EndDate = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc),
        CreatedAt = DateTime.UtcNow
    };

    private static User Student(Guid school, string name) => new()
    {
        Id = Guid.NewGuid(),
        SchoolId = school,
        Name = name,
        LastName = "QA",
        Email = name.ToLowerInvariant() + "@qa.test",
        PasswordHash = "x",
        Role = "estudiante",
        DocumentId = Guid.NewGuid().ToString("N")[..8],
        CreatedAt = DateTime.UtcNow
    };
}
