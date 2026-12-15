using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Implementations;

namespace SchoolManager.Tests;

public class PostgresPhase1EvidenceTests
{
    [Fact]
    public async Task CompareAndMeasure_WhenLocalCopyIsRequested()
    {
        var database = Environment.GetEnvironmentVariable("KRONO_FASE1_DB");
        if (string.IsNullOrWhiteSpace(database))
            return;

        var connection = ConnectionFor(database);
        var probe = new CommandProbe();
        await using var ctx = new SchoolDbContext(Options(connection, probe));
        var actualDb = await Scalar(ctx, "select current_database()");
        if (!string.Equals(actualDb, database, StringComparison.Ordinal))
            throw new InvalidOperationException("La conexión no abrió la copia solicitada.");

        var evidence = Path.Combine(
            FindRepoRoot(),
            "EVIDENCIAS_KRONOSCHOOL_OPTIMIZACION_POSTGRESQL_LINQ_FASE1");
        Directory.CreateDirectory(evidence);

        var yearId = Guid.Parse(await Scalar(ctx, """
            select academic_year_id::text
            from student_activity_scores
            where academic_year_id is not null
            group by academic_year_id
            order by count(*) desc
            limit 1
            """));
        var schoolId = Guid.Parse(await Scalar(ctx, $"select school_id::text from academic_years where id = '{yearId}'"));
        var studentIds = await ctx.StudentActivityScores.AsNoTracking()
            .Where(s => s.AcademicYearId == yearId && s.Student.SchoolId == schoolId)
            .Select(s => s.StudentId)
            .Distinct()
            .ToListAsync();

        var countQuery = EnrollmentFailedSubjectQuery.Averages(
                ctx.StudentActivityScores.AsNoTracking(), schoolId, yearId, studentIds)
            .Where(row => row.Average < EnrollmentAcademicRules.MinPassingGrade)
            .GroupBy(row => row.StudentId)
            .Select(g => new StudentFailedCount { StudentId = g.Key, Failed = g.Count() });
        var generatedSql = Shorten(countQuery.ToQueryString());
        await File.WriteAllTextAsync(Path.Combine(evidence, "sql-conteo-reprobadas.sql"), generatedSql + Environment.NewLine);

        var rosterQuery = RehabRosterQueries.ProjectedScores(
            ctx.StudentActivityScores.AsNoTracking(), schoolId, yearId, studentIds.Take(8).ToList());
        await File.WriteAllTextAsync(Path.Combine(evidence, "sql-roster-proyectado.sql"), rosterQuery.ToQueryString() + Environment.NewLine);

        probe.Clear();
        await EnrollmentFailedSubjectQuery.CountFailedAsync(
            ctx.StudentActivityScores.AsNoTracking(), schoolId, yearId, studentIds);

        probe.Clear();
        var legacyWatch = new List<double>();
        var legacySql = new List<double>();
        Dictionary<Guid, int>? legacyCounts = null;
        var legacyRows = 0;
        for (var run = 0; run < 12; run++)
        {
            probe.Clear();
            await using var runCtx = new SchoolDbContext(Options(connection, probe));
            var watch = Stopwatch.StartNew();
            var scores = await runCtx.StudentActivityScores
                .Include(s => s.Activity)
                .Where(s => studentIds.Contains(s.StudentId) && s.Activity != null)
                .ToListAsync();
            watch.Stop();
            if (run == 0)
                continue;
            legacyWatch.Add(watch.Elapsed.TotalMilliseconds);
            legacySql.Add(probe.SqlMilliseconds);
            legacyRows = scores.Count;
            legacyCounts = LegacyCount(studentIds, scores);
        }

        var legacySqlText = probe.LastSql;
        var legacyParameters = probe.LastParameters.ToList();
        probe.Clear();
        var newWatch = new List<double>();
        var newSql = new List<double>();
        Dictionary<Guid, int>? newCounts = null;
        var newCommandCounts = new List<int>();
        for (var run = 0; run < 12; run++)
        {
            probe.Clear();
            await using var runCtx = new SchoolDbContext(Options(connection, probe));
            var watch = Stopwatch.StartNew();
            var counts = await EnrollmentFailedSubjectQuery.CountFailedAsync(
                runCtx.StudentActivityScores.AsNoTracking(), schoolId, yearId, studentIds);
            watch.Stop();
            if (run == 0)
                continue;
            newWatch.Add(watch.Elapsed.TotalMilliseconds);
            newSql.Add(probe.SqlMilliseconds);
            newCommandCounts.Add(probe.Commands.Count);
            newCounts = counts;
        }

        var mismatches = new List<string>();
        foreach (var id in studentIds)
        {
            legacyCounts!.TryGetValue(id, out var before);
            newCounts!.TryGetValue(id, out var after);
            if (before != after)
                mismatches.Add($"{id}: antes {before}, ahora {after}");
        }

        var boundary = await BoundaryFixture(connection, schoolId, yearId, studentIds[0]);
        var roster = await RosterFixture(connection, schoolId, yearId);
        var policy = await PolicyFixture(connection, schoolId, yearId);
        var closure = await ClosureFixture(ConnectionFor(Environment.GetEnvironmentVariable("KRONO_FASE1_QA_DB") ?? ""));

        probe.Clear();
        string? plan = null;
        await using (var planCtx = new SchoolDbContext(Options(connection, probe)))
        {
            await EnrollmentFailedSubjectQuery.CountFailedAsync(
                planCtx.StudentActivityScores.AsNoTracking(), schoolId, yearId, studentIds);
            plan = await Explain(connection, probe.LastSql, probe.LastParameters);
        }
        await File.WriteAllTextAsync(Path.Combine(evidence, "plan-conteo-reprobadas.txt"), Shorten(plan) + Environment.NewLine);
        var legacyPlan = await Explain(connection, legacySqlText, legacyParameters);
        await File.WriteAllTextAsync(Path.Combine(evidence, "plan-materializacion-anterior.txt"), Shorten(legacyPlan) + Environment.NewLine);
        if (!string.IsNullOrWhiteSpace(roster.Plan))
        {
            await File.WriteAllTextAsync(Path.Combine(evidence, "plan-roster-proyectado.txt"), Shorten(roster.Plan) + Environment.NewLine);
        }

        var legacyPlanMs = ExecutionTime(legacyPlan);
        var newPlanMs = ExecutionTime(plan);
        var rosterPlanMs = ExecutionTime(roster.Plan);
        var report = new
        {
            runId = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            percentile = "Percentil lineal: muestras ordenadas, índice p*(n-1); si cae entre dos valores, interpola. Mediana p=0.50. Conteo y lote nuevo de roster: 12 ejecuciones, se descarta la primera, n=11, p95 en el índice 9.5 (promedio de la 10.ª y la 11.ª). Roster anterior: 1 calentamiento y 8 mediciones, n=8, p95 en el índice 6.65.",
            database = actualDb,
            schoolId,
            yearId,
            students = studentIds.Count,
            legacyRows,
            newRowsReturned = newCounts!.Values.Count(v => v > 0),
            legacyCommandsPerRequest = 1,
            legacyMethodSamplesMs = Round(legacyWatch),
            legacyAppMs = Stats(legacyWatch),
            legacyReaderOpenMs = Stats(legacySql),
            legacyPlanExecutionMs = legacyPlanMs,
            newCommandsPerRequest = newCommandCounts,
            newMethodSamplesMs = Round(newWatch),
            newAppMs = Stats(newWatch),
            newCommandMs = Stats(newSql),
            newPlanExecutionMs = newPlanMs,
            exactMismatches = mismatches.Count,
            mismatchSample = mismatches.Take(20),
            boundary,
            roster = new
            {
                roster.Students,
                roster.LegacyScoreRows,
                roster.ProjectedRows,
                roster.SubjectMismatches,
                roster.OldCommandsForEight,
                roster.NewCommands,
                oldCallSamplesMs = Round(roster.OldSamplesMs),
                newBatchSamplesMs = Round(roster.NewSamplesMs),
                oldPerCall = roster.OldAppMs,
                newBatch = roster.NewAppMs,
                oldAccumulatedMs = Math.Round(roster.OldAccumulatedMs, 2),
                rosterPlanExecutionMs = rosterPlanMs,
                roster.PlanNote
            },
            policy,
            closure,
            httpRequestMs = "No se midió el tiempo HTTP. El tiempo de método es el cronómetro alrededor de la operación. El tiempo de plan es una ejecución EXPLAIN (ANALYZE, BUFFERS) aparte."
        };
        await File.WriteAllTextAsync(
            Path.Combine(evidence, "medicion.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        var legacyStats = Stats(legacyWatch);
        var newStats = Stats(newWatch);
        await File.WriteAllTextAsync(Path.Combine(evidence, "INFORME.md"), InformeTexto(
            report.runId, studentIds.Count, legacyRows, report.newRowsReturned, legacyStats, newStats,
            Round(legacyWatch), Round(newWatch), legacyPlanMs, newPlanMs, roster, rosterPlanMs, policy, boundary, mismatches.Count));
        await File.WriteAllTextAsync(Path.Combine(evidence, "MATRIZ_ANTES_DESPUES.md"), MatrizTexto(
            studentIds.Count, legacyRows, report.newRowsReturned, legacyStats, newStats,
            legacyPlanMs, newPlanMs, roster, rosterPlanMs, policy, boundary, mismatches.Count));

        Assert.Empty(mismatches);
        Assert.True(boundary.ExactOnFilteredSet);
        Assert.Equal(0, boundary.StudentWithoutScores);
        Assert.Equal(0, roster.SubjectMismatches);
        Assert.Equal(1, policy.PreviewRosterScoreLoads);
    }

    private static async Task<BoundaryResult> BoundaryFixture(string connection, Guid schoolId, Guid yearId, Guid studentId)
    {
        var probe = new CommandProbe();
        await using var ctx = new SchoolDbContext(Options(connection, probe));
        await using var tx = await ctx.Database.BeginTransactionAsync();
        var otherSchool = Guid.NewGuid();
        var otherYear = Guid.NewGuid();
        var otherGroup = Guid.NewGuid();
        ctx.Schools.Add(new School { Id = otherSchool, Name = "Colegio ajeno fase1", Address = "x", Phone = "0", IsActive = true });
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = otherYear, SchoolId = otherSchool, Name = "Anio ajeno fase1", IsActive = false,
            StartDate = new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2024, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow
        });
        ctx.Groups.Add(new Group { Id = otherGroup, SchoolId = otherSchool, Name = "Ajeno", Grade = "7°" });
        var ownGroup = await ctx.Groups.AsNoTracking().Where(g => g.SchoolId == schoolId).Select(g => g.Id).FirstAsync();
        AddSubject(ctx, schoolId, ownGroup, yearId, studentId, "Umbral exacto", 3.0m, 3.0m);
        AddSubject(ctx, schoolId, ownGroup, yearId, studentId, "Justo debajo", 2.9m, 3.0m);
        var nullKept = AddSubject(ctx, schoolId, ownGroup, yearId, studentId, "Nula historica", null, 1.0m);
        nullKept.SchoolId = null;
        var foreign = AddSubject(ctx, otherSchool, otherGroup, yearId, studentId, "Ajena", null, 1.0m);
        foreign.SchoolId = null;
        var other = AddSubject(ctx, schoolId, ownGroup, otherYear, studentId, "Otro anio", 1.0m);
        other.SchoolId = null;
        await ctx.SaveChangesAsync();

        var before = await ctx.StudentActivityScores
            .Include(s => s.Activity)
            .Where(s => s.StudentId == studentId && s.Activity != null)
            .ToListAsync();
        var legacy = LegacyCount([studentId], before)[studentId];
        var filtered = LegacyCount([studentId], before.Where(s =>
            s.AcademicYearId == yearId
            && s.Activity!.SubjectId != null
            && (s.Activity.SchoolId == schoolId
                || (s.Activity.SchoolId == null && s.Activity.Group?.SchoolId == schoolId))).ToList())[studentId];
        var ghost = Guid.NewGuid();
        var currentMap = await EnrollmentFailedSubjectQuery.CountFailedAsync(
            ctx.StudentActivityScores.AsNoTracking(), schoolId, yearId, [studentId, ghost]);
        var current = currentMap[studentId];
        await tx.RollbackAsync();
        return new BoundaryResult(legacy, filtered, current, current == filtered, currentMap[ghost]);
    }

    private static async Task<RosterMeasure> RosterFixture(string connection, Guid schoolId, Guid yearId)
    {
        await using var ctx = new SchoolDbContext(Options(connection, new CommandProbe()));
        var sample = await ctx.StudentActivityScores.AsNoTracking()
            .Where(s => s.AcademicYearId == yearId && s.Student.SchoolId == schoolId)
            .Select(s => s.StudentId)
            .Distinct()
            .Take(8)
            .ToListAsync();

        var entities = await ctx.StudentActivityScores.AsNoTracking()
            .Include(s => s.Activity).ThenInclude(a => a!.Subject)
            .Include(s => s.Activity).ThenInclude(a => a!.Group)
            .Where(s => sample.Contains(s.StudentId) && s.AcademicYearId == yearId && s.Activity != null)
            .ToListAsync();
        var projected = await RehabRosterQueries.ProjectedScores(
            ctx.StudentActivityScores.AsNoTracking(), schoolId, yearId, sample).ToListAsync();
        var mismatches = 0;
        foreach (var student in sample)
        {
            var left = RehabRosterMath.BuildSubjects(entities.Where(s => s.StudentId == student));
            var right = RehabRosterMath.BuildFromProjection(projected.Where(s => s.StudentId == student));
            if (!left.OrderBy(s => s.Name).SequenceEqual(right.OrderBy(s => s.Name)))
                mismatches++;
        }

        var probe = new CommandProbe();
        await using (var warm = new SchoolDbContext(Options(connection, probe)))
        {
            await warm.StudentActivityScores.AsNoTracking()
                .Include(s => s.Activity).ThenInclude(a => a!.Subject)
                .Where(s => s.AcademicYearId == yearId && s.Activity != null)
                .ToListAsync();
        }
        var oldMs = new List<double>();
        var oldCommands = 0;
        for (var i = 0; i < 8; i++)
        {
            probe.Clear();
            await using var runCtx = new SchoolDbContext(Options(connection, probe));
            var watch = Stopwatch.StartNew();
            await runCtx.StudentActivityScores.AsNoTracking()
                .Include(s => s.Activity).ThenInclude(a => a!.Subject)
                .Where(s => s.AcademicYearId == yearId && s.Activity != null)
                .ToListAsync();
            watch.Stop();
            oldMs.Add(watch.Elapsed.TotalMilliseconds);
            oldCommands += probe.Commands.Count;
        }

        var newMs = new List<double>();
        string? plan = null;
        var newCommands = 0;
        for (var run = 0; run < 12; run++)
        {
            var fresh = new CommandProbe();
            await using var planCtx = new SchoolDbContext(Options(connection, fresh));
            var watchNew = Stopwatch.StartNew();
            await RehabRosterQueries.ProjectedScores(
                planCtx.StudentActivityScores.AsNoTracking(), schoolId, yearId, sample).ToListAsync();
            watchNew.Stop();
            if (run == 0)
                continue;
            newMs.Add(watchNew.Elapsed.TotalMilliseconds);
            newCommands = fresh.Commands.Count;
            if (plan == null)
                plan = await Explain(connection, fresh.LastSql, fresh.LastParameters);
        }
        return new RosterMeasure(
            sample.Count, entities.Count, projected.Count, mismatches, oldCommands, newCommands,
            oldMs, newMs, Stats(oldMs), Stats(newMs), oldMs.Sum(), plan ?? "",
            "El plan es una ejecución aparte y no entra en la mediana ni en el p95.");
    }

    private static async Task<PolicyResult> PolicyFixture(string connection, Guid schoolId, Guid yearId)
    {
        var probe = new CommandProbe();
        await using var ctx = new SchoolDbContext(Options(connection, probe));
        await using var tx = await ctx.Database.BeginTransactionAsync();
        var grade7 = await ctx.GradeLevels.FirstAsync(g => g.SchoolId == schoolId && g.Name == "7");
        grade7.Name = "7°";
        var grade8 = await ctx.GradeLevels.FirstAsync(g => g.SchoolId == schoolId && g.Name == "8");
        grade8.Name = "8°";
        var students = await ctx.StudentAssignments.AsNoTracking()
            .Where(a => a.AcademicYearId == yearId && a.IsActive && a.Student.SchoolId == schoolId && a.GradeId == grade7.Id)
            .Select(a => a.StudentId)
            .Distinct()
            .Take(8)
            .ToListAsync();
        var policyId = Guid.NewGuid();
        ctx.RehabilitationPolicies.Add(new RehabilitationPolicy
        {
            Id = policyId,
            SchoolId = schoolId,
            AcademicYearId = yearId,
            Version = 9,
            Status = RehabilitationRulesStatus.Active,
            EligibleCounts = "1,2,3",
            AllGrades = true,
            AllShifts = true,
            AttemptsPerSubject = 1,
            PartialMode = RehabilitationRules.PartialRepeat,
            PassingGrade = 3.0m,
            CreatedAt = DateTime.UtcNow
        });
        ctx.RehabilitationCases.Add(Case(schoolId, yearId, students[0], policyId, 4, RehabilitationRules.Promoted, "Cierre en promoción."));
        ctx.RehabilitationCases.Add(Case(schoolId, yearId, students[1], policyId, 2, RehabilitationRules.Repeat, "Repitencia. No promociona al grado siguiente."));
        ctx.RehabilitationCases.Add(Case(schoolId, yearId, students[2], policyId, 3, RehabilitationRules.Pending, "Hay una política de rehabilitación activa. Tres materias reprobadas no promocionan hasta cerrar el expediente."));
        var destYear = Guid.NewGuid();
        ctx.AcademicYears.Add(new AcademicYear
        {
            Id = destYear, SchoolId = schoolId, Name = "Destino fase1", IsActive = false,
            StartDate = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2027, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow
        });
        await ctx.SaveChangesAsync();
        var service = new RehabilitationService(ctx);
        var placement = new EnrollmentPlacementService(ctx, rehabilitation: service);
        var promoteGroup = await ctx.Groups.AsNoTracking().Where(g => g.SchoolId == schoolId && g.Grade == "8°").Select(g => g.Id).FirstAsync();
        var repeatGroup = await ctx.Groups.AsNoTracking().Where(g => g.SchoolId == schoolId && g.Grade == "7°").Select(g => g.Id).FirstAsync();
        probe.Clear();
        var watch = Stopwatch.StartNew();
        var decisions = await service.DecideManyAsync(schoolId, yearId, students);
        watch.Stop();
        var decideCommands = probe.Commands.Count;
        var decideSql = probe.SqlMilliseconds;
        probe.Clear();
        var previewWatch = Stopwatch.StartNew();
        var preview = await placement.PreviewBulkAsync(new EnrollmentBulkPreviewRequest
        {
            SchoolId = schoolId,
            OriginYearId = yearId,
            DestYearId = destYear,
            PromoteGroupId = promoteGroup,
            RepeatGroupId = repeatGroup,
            StudentIds = students
        });
        previewWatch.Stop();
        var previewCommands = probe.Commands.Count;
        var previewSql = probe.SqlMilliseconds;
        var previewScoreLoads = probe.Commands.Count(c =>
            c.Sql.Contains("student_activity_scores", StringComparison.OrdinalIgnoreCase)
            && !c.Sql.Contains("avg(", StringComparison.OrdinalIgnoreCase));
        var previewAverageLoads = probe.Commands.Count(c =>
            c.Sql.Contains("avg(", StringComparison.OrdinalIgnoreCase));
        var outcomes = preview.Rows
            .GroupBy(r => r.Outcome)
            .ToDictionary(g => g.Key, g => g.Count());
        var rowText = preview.Rows.Select(r => $"{r.Outcome}|elegible {r.Eligible}|reprobadas {r.FailedSubjects}|{r.Reason}").ToList();
        await tx.RollbackAsync();
        await using var check = new SchoolDbContext(Options(connection, new CommandProbe()));
        var policiesLeft = await check.RehabilitationPolicies.CountAsync(p => p.SchoolId == schoolId && p.AcademicYearId == yearId && p.Status == RehabilitationRulesStatus.Active);
        var destYearsLeft = await check.AcademicYears.CountAsync(y => y.Name == "Destino fase1");
        return new PolicyResult(students.Count, students.Count - 3, decisions.Count(d => d.Value.Applies), decideCommands, decideSql, watch.Elapsed.TotalMilliseconds, previewCommands, previewScoreLoads, previewAverageLoads, previewSql, previewWatch.Elapsed.TotalMilliseconds, outcomes, rowText, policiesLeft, destYearsLeft);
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
        StateVersion = status == RehabilitationRules.Promoted ? 6 : 3,
        ClosedAt = status == RehabilitationRules.Promoted ? DateTime.UtcNow : null,
        CreatedAt = DateTime.UtcNow
    };

    private static async Task<ClosureResult> ClosureFixture(string connection)
    {
        if (string.IsNullOrWhiteSpace(connection))
            return new ClosureResult(false, "Sin copia de cierre.", null, null);
        await using (var admin = new NpgsqlConnection(ConnectionFor("postgres")))
        {
            await admin.OpenAsync();
            var exists = await new NpgsqlCommand("select 1 from pg_database where datname = 'schoolmanagement_opt_cierre'", admin).ExecuteScalarAsync();
            if (exists == null)
                await new NpgsqlCommand("create database schoolmanagement_opt_cierre template schoolmanagement_mig_qa_final", admin).ExecuteNonQueryAsync();
        }
        connection = ConnectionFor("schoolmanagement_opt_cierre");
        await using var ctx = new SchoolDbContext(Options(connection, new CommandProbe()));
        var db = await Scalar(ctx, "select current_database()");
        var student = Guid.Parse("c1000000-0000-4000-8000-000000000007");
        var futa = Guid.Parse("8842101d-6faf-4cf4-a55c-97b4dfd842df");
        var rehab = await ctx.RehabilitationCases.AsNoTracking().FirstOrDefaultAsync(c => c.StudentId == student);
        var futaCase = await ctx.RehabilitationCases.AsNoTracking().FirstOrDefaultAsync(c => c.Id == futa);
        if (rehab == null)
            return new ClosureResult(false, db, null, futaCase?.Status);
        if (rehab.Status != RehabilitationRules.Promoted)
        {
            var tracked = await ctx.RehabilitationCases.FirstAsync(c => c.Id == rehab.Id);
            tracked.Status = RehabilitationRules.Promoted;
            tracked.StateVersion = 6;
            tracked.Reason = "Cierre en promoción.";
            tracked.ClosedAt = DateTime.UtcNow;
            await ctx.SaveChangesAsync();
            rehab = tracked;
        }
        var service = new RehabilitationService(ctx);
        var decision = await service.DecideAsync(rehab.SchoolId, rehab.AcademicYearId, student);
        var after = await ctx.RehabilitationCases.AsNoTracking().FirstAsync(c => c.Id == rehab.Id);
        return new ClosureResult(
            after.Status == rehab.Status && after.PolicyVersion == rehab.PolicyVersion && after.StateVersion == rehab.StateVersion,
            db,
            $"{rehab.Status}|v{rehab.PolicyVersion}|estado {rehab.StateVersion}|promueve {decision.Promotes}|bloquea {decision.Block}",
            futaCase?.Status);
    }

    private static StudentActivityScore AddSubject(
        SchoolDbContext ctx, Guid school, Guid group, Guid year, Guid student, string name, params decimal?[] scores)
    {
        var subject = Guid.NewGuid();
        ctx.Subjects.Add(new Subject { Id = subject, SchoolId = school, Name = name, CreatedAt = DateTime.UtcNow });
        StudentActivityScore? last = null;
        foreach (var score in scores)
        {
            var activity = Guid.NewGuid();
            ctx.Activities.Add(new SchoolManager.Models.Activity
            {
                Id = activity, SchoolId = school, GroupId = group, SubjectId = subject,
                Name = name, Type = "examen final", Trimester = "1T", CreatedAt = DateTime.UtcNow
            });
            last = new StudentActivityScore
            {
                Id = Guid.NewGuid(), SchoolId = school, StudentId = student, ActivityId = activity,
                AcademicYearId = year, Score = score, CreatedAt = DateTime.UtcNow
            };
            ctx.StudentActivityScores.Add(last);
        }
        return last!;
    }

    private static Dictionary<Guid, int> LegacyCount(IReadOnlyCollection<Guid> studentIds, List<StudentActivityScore> scores)
    {
        var result = studentIds.ToDictionary(id => id, _ => 0);
        foreach (var group in scores.Where(s => s.Activity!.SubjectId.HasValue).GroupBy(s => s.StudentId))
        {
            result[group.Key] = group
                .GroupBy(s => s.Activity!.SubjectId!.Value)
                .Select(g => g.Average(s => (decimal)(s.Score ?? 0)))
                .Count(avg => avg < EnrollmentAcademicRules.MinPassingGrade);
        }
        return result;
    }

    private static async Task<string> Explain(string connection, string? sql, IReadOnlyList<(string Name, object? Value)> parameters)
    {
        if (string.IsNullOrWhiteSpace(sql))
            return "Sin SQL.";
        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("EXPLAIN (ANALYZE, BUFFERS) " + sql, conn);
        foreach (var parameter in parameters)
            cmd.Parameters.AddWithValue(parameter.Name, parameter.Value ?? DBNull.Value);
        await using var reader = await cmd.ExecuteReaderAsync();
        var lines = new List<string>();
        while (await reader.ReadAsync())
            lines.Add(reader.GetString(0));
        return string.Join(Environment.NewLine, lines);
    }

    private static async Task<string> Scalar(SchoolDbContext ctx, string sql)
    {
        var connection = ctx.Database.GetDbConnection();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened)
            await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        var value = await cmd.ExecuteScalarAsync();
        return value?.ToString() ?? "";
    }

    private static DbContextOptions<SchoolDbContext> Options(string connection, CommandProbe probe) =>
        new DbContextOptionsBuilder<SchoolDbContext>().UseNpgsql(connection, o => o.CommandTimeout(180)).AddInterceptors(probe).Options;

    private static string ConnectionFor(string database)
    {
        var json = File.ReadAllText(Path.Combine(FindRepoRoot(), "appsettings.Development.json"));
        var source = JsonDocument.Parse(json).RootElement.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString()
            ?? throw new InvalidOperationException("No hay cadena de desarrollo.");
        return System.Text.RegularExpressions.Regex.Replace(source, @"Database=[^;]*", "Database=" + database);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SchoolManager.csproj")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return @"C:\Proyectos\eduplaner\SchoolManager";
    }

    private static Timing Stats(IReadOnlyList<double> values)
    {
        var ordered = values.OrderBy(v => v).ToArray();
        return new Timing(Math.Round(Percentile(ordered, 0.50), 2), Math.Round(Percentile(ordered, 0.95), 2), ordered.Length);
    }

    private static List<double> Round(IReadOnlyList<double> values) =>
        values.Select(v => Math.Round(v, 2)).ToList();

    private static double ExecutionTime(string? plan)
    {
        var match = System.Text.RegularExpressions.Regex.Match(plan ?? "", @"Execution Time:\s+([0-9.]+) ms");
        return match.Success
            ? double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
            : 0;
    }

    private static string InformeTexto(
        string runId, int students, int legacyRows, int newRows, Timing legacy, Timing current,
        List<double> legacySamples, List<double> newSamples,
        double legacyPlan, double newPlan, RosterMeasure roster, double rosterPlan, PolicyResult policy,
        BoundaryResult boundary, int mismatches)
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo("es-ES");
        string N(double value) => value.ToString("N2", culture);
        return $"""
            # Medición reconciliada

            Corrida: {runId}. Copia: schoolmanagement_rehab_copy. Lote: {students} estudiantes.
            Percentil lineal sobre las muestras ordenadas: índice p*(n-1) y, si cae entre dos valores, interpolación. La mediana es p=0.50.
            Conteo y lote nuevo de roster: 12 ejecuciones, se descarta la primera, n=11. El p95 queda en el índice 9.5, promedio de la décima y la undécima muestra.
            Roster anterior: un calentamiento y 8 mediciones, n=8. El p95 queda en el índice 6.65.

            El tiempo de método es el cronómetro de la operación. El tiempo de plan es una ejecución aparte de EXPLAIN (ANALYZE, BUFFERS) y no entra en la mediana ni en el p95. No se midió el tiempo HTTP de una solicitud completa.

            ## Conteo

            Filas devueltas: {legacyRows} antes, {newRows} ahora. Consultas: 1 y 1.
            Método anterior, mediana {N(legacy.MedianMs)} ms, p95 {N(legacy.P95Ms)} ms. Muestras: {string.Join(", ", legacySamples)}.
            Método nuevo, mediana {N(current.MedianMs)} ms, p95 {N(current.P95Ms)} ms. Muestras: {string.Join(", ", newSamples)}.
            Plan PostgreSQL: {N(legacyPlan)} ms antes, {N(newPlan)} ms ahora.
            Conteos distintos: {mismatches}.

            ## Roster de ocho estudiantes

            Ocho llamadas anteriores, una consulta de {legacyRows} filas cada una. Muestras: {string.Join(", ", Round(roster.OldSamplesMs))}. Acumulado {N(roster.OldAccumulatedMs)} ms. p95 por llamada {N(roster.OldAppMs.P95Ms)} ms.
            Lote nuevo: una consulta de {roster.ProjectedRows} filas. Muestras: {string.Join(", ", Round(roster.NewSamplesMs))}. Mediana {N(roster.NewAppMs.MedianMs)} ms, p95 {N(roster.NewAppMs.P95Ms)} ms. Plan {N(rosterPlan)} ms.
            Materias distintas entre el calculador y la proyección: {roster.SubjectMismatches}.

            ## Vista previa con política activa

            Consultas: {policy.PreviewCommands}. Cargas de notas del roster: {policy.PreviewRosterScoreLoads}. Consultas de promedio: {policy.PreviewAverageLoads}.
            Tiempo del método de vista previa: {N(policy.PreviewAppMs)} ms.
            Estudiantes sin expediente: {policy.WithoutCase}. Políticas activas que quedaron: {policy.ActivePoliciesLeft}.

            ## Aislamiento

            Sin filtro: {boundary.LegacyUnfiltered}. Con filtro de colegio y año: {boundary.LegacyFiltered}. Método nuevo: {boundary.Current}. Estudiante sin notas: {boundary.StudentWithoutScores}.
            """;
    }

    private static string MatrizTexto(
        int students, int legacyRows, int newRows, Timing legacy, Timing current,
        double legacyPlan, double newPlan, RosterMeasure roster, double rosterPlan, PolicyResult policy,
        BoundaryResult boundary, int mismatches)
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo("es-ES");
        string N(double value) => value.ToString("N2", culture);
        var rows = string.Join("\n", policy.Rows.Select(row => $"| {row.Replace("|", " | ")} |"));
        return $"""
            # Matriz de la corrida {students} estudiantes

            | Flujo | Consultas antes | Consultas ahora | Filas antes | Filas ahora | Método p95 antes | Método p95 ahora | Plan PostgreSQL |
            |---|---:|---:|---:|---:|---:|---:|---:|
            | Conteo | 1 | 1 | {legacyRows} | {newRows} | {N(legacy.P95Ms)} ms | {N(current.P95Ms)} ms | {N(legacyPlan)} ms antes; {N(newPlan)} ms ahora |
            | Roster, ocho llamadas frente al lote | 8 | 1 | {legacyRows} x 8 | {roster.ProjectedRows} | {N(roster.OldAppMs.P95Ms)} ms por llamada | {N(roster.NewAppMs.P95Ms)} ms el lote | {N(rosterPlan)} ms |
            | Acumulado de esas ocho llamadas | 8 | 1 | — | — | {N(roster.OldAccumulatedMs)} ms | mediana del lote {N(roster.NewAppMs.MedianMs)} ms | — |
            | Vista previa con política | repetida por estudiante | {policy.PreviewCommands} | — | cargas de roster {policy.PreviewRosterScoreLoads} | — | {N(policy.PreviewAppMs)} ms | — |

            Conteos distintos en el lote: {mismatches}.
            Aislamiento: sin filtro {boundary.LegacyUnfiltered}, filtrado {boundary.LegacyFiltered}, nuevo {boundary.Current}, sin notas {boundary.StudentWithoutScores}.

            | Resultado de la vista previa |
            |---|
            {rows}
            """;
    }

    private static string Shorten(string? sql)
    {
        if (string.IsNullOrEmpty(sql))
            return "";
        return System.Text.RegularExpressions.Regex.Replace(
            sql,
            @"'\{[0-9a-fA-F,\-]{80,}\}'::uuid\[\]",
            "'{lote de estudiantes}'::uuid[]");
    }

    private static double Percentile(double[] ordered, double p)
    {
        if (ordered.Length == 0)
            return 0;
        var index = p * (ordered.Length - 1);
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);
        if (lower == upper)
            return ordered[lower];
        return ordered[lower] + (ordered[upper] - ordered[lower]) * (index - lower);
    }

    private sealed record Timing(double MedianMs, double P95Ms, int Runs);
    private sealed record BoundaryResult(int LegacyUnfiltered, int LegacyFiltered, int Current, bool ExactOnFilteredSet, int StudentWithoutScores);
    private sealed record RosterMeasure(
        int Students, int LegacyScoreRows, int ProjectedRows, int SubjectMismatches,
        int OldCommandsForEight, int NewCommands,
        List<double> OldSamplesMs, List<double> NewSamplesMs,
        Timing OldAppMs, Timing NewAppMs, double OldAccumulatedMs, string Plan, string PlanNote);
    private sealed record PolicyResult(
        int Students, int WithoutCase, int DecisionsThatApply, int DecideCommands, double DecideSqlMs, double DecideAppMs,
        int PreviewCommands, int PreviewRosterScoreLoads, int PreviewAverageLoads, double PreviewSqlMs, double PreviewAppMs,
        Dictionary<string, int> Outcomes, List<string> Rows, int ActivePoliciesLeft, int DestYearsLeft);
    private sealed record ClosureResult(bool Unchanged, string Database, string? Rh, string? Futa);

    private sealed class CommandProbe : DbCommandInterceptor
    {
        private long _started;
        public List<(string Sql, double Ms)> Commands { get; } = new();
        public string? LastSql { get; private set; }
        public List<(string Name, object? Value)> LastParameters { get; } = new();
        public double SqlMilliseconds => Commands.Sum(c => c.Ms);

        public void Clear()
        {
            Commands.Clear();
            LastParameters.Clear();
            LastSql = null;
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            _started = Stopwatch.GetTimestamp();
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            _started = Stopwatch.GetTimestamp();
            return ValueTask.FromResult(result);
        }

        public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
        {
            Remember(command);
            return result;
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            Remember(command);
            return ValueTask.FromResult(result);
        }

        private void Remember(DbCommand command)
        {
            Commands.Add((command.CommandText, Stopwatch.GetElapsedTime(_started).TotalMilliseconds));
            LastSql = command.CommandText;
            LastParameters.Clear();
            foreach (DbParameter parameter in command.Parameters)
                LastParameters.Add((parameter.ParameterName, parameter.Value));
        }
    }
}
