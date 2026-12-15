using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Implementations;
using SchoolManager.Services.Interfaces;
using SchoolManager.ViewModels;

namespace SchoolManager.Tests;

public class PostgresPhase2EvidenceTests
{
    [Fact]
    public async Task Fase2_mide_libro_y_directorio_en_la_misma_copia()
    {
        var database = Environment.GetEnvironmentVariable("KRONO_FASE2_DB");
        if (string.IsNullOrWhiteSpace(database))
            return;

        var connection = ConnectionFor(database);
        var probe = new CommandProbe();
        await using var ctx = new SchoolDbContext(Options(connection, probe));
        var dbName = await Scalar(ctx, "SELECT current_database()");
        Assert.Equal(database, dbName);

        var schoolId = await ctx.Users.Where(u => u.Role == "teacher" && u.SchoolId != null)
            .Select(u => u.SchoolId!.Value).FirstAsync();
        var actor = await ctx.Users.AsNoTracking()
            .Where(u => u.SchoolId == schoolId && (u.Role == "admin" || u.Role == "Admin"))
            .Select(u => new User { Id = u.Id, SchoolId = u.SchoolId, Role = u.Role })
            .FirstAsync();
        var teachers = await ctx.Users.AsNoTracking()
            .Where(u => u.SchoolId == schoolId && u.Role == "teacher")
            .OrderBy(u => u.Id)
            .Select(u => u.Id)
            .ToListAsync();
        Assert.Equal(129, teachers.Count);
        var teacherA = teachers[0];
        var teacherB = teachers[teachers.Count / 2];

        var current = new FixedUser(actor);
        var users = new UserService(ctx, current, NullLogger<UserService>.Instance);
        var groups = new TeacherGroupService(ctx, current);
        var types = new ActivityTypeService(ctx, current);

        var oldBook = await Sample(12, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var loaded = await users.GetAllWithAssignmentsByRoleAsync("teacher");
            watch.Stop();
            var selected = loaded.First(t => t.Id == teacherA);
            return new SampleHit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count,
                loaded.Count, loaded.Sum(t => t.TeacherAssignments.Count), selected.TeacherAssignments.Count, probe.Snapshot());
        });
        var newBook = await Sample(12, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var loaded = await users.GetTeacherForGradebookAsync(teacherA);
            watch.Stop();
            Assert.NotNull(loaded);
            return new SampleHit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count,
                loaded == null ? 0 : 1, loaded!.TeacherAssignments.Count, loaded.TeacherAssignments.Count, probe.Snapshot());
        });

        var oldPage = await Sample(12, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var loaded = await users.GetAllWithAssignmentsByRoleAsync("teacher");
            var selected = loaded.First(t => t.Id == teacherA);
            _ = Pairs(selected);
            var trimesters = await ctx.Trimesters.AsNoTracking().Where(t => t.SchoolId == schoolId).ToListAsync();
            _ = await groups.GetByTeacherAsync(teacherA, trimesters.FirstOrDefault()?.Name ?? "");
            _ = await types.GetAllAsync();
            watch.Stop();
            return new SampleHit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count,
                loaded.Count, loaded.Sum(t => t.TeacherAssignments.Count), selected.TeacherAssignments.Count, probe.Snapshot());
        });
        var newPage = await Sample(12, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var loaded = await users.GetTeacherForGradebookAsync(teacherA);
            _ = Pairs(loaded!);
            var trimesters = await ctx.Trimesters.AsNoTracking().Where(t => t.SchoolId == schoolId).ToListAsync();
            _ = await groups.GetByTeacherAsync(teacherA, trimesters.FirstOrDefault()?.Name ?? "");
            _ = await types.GetAllAsync();
            watch.Stop();
            return new SampleHit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count,
                1, loaded!.TeacherAssignments.Count, loaded.TeacherAssignments.Count, probe.Snapshot());
        });

        var beforeAll = await users.GetAllWithAssignmentsByRoleAsync("teacher");
        var pairMismatches = 0;
        var assignmentRows = beforeAll.Sum(t => t.TeacherAssignments.Count);
        foreach (var before in beforeAll)
        {
            var after = await users.GetTeacherForGradebookAsync(before.Id);
            if (after == null || !Pairs(before).SequenceEqual(Pairs(after)))
                pairMismatches++;
        }
        Assert.Equal(874, assignmentRows);
        var otherSchool = await users.GetTeacherForGradebookAsync(Guid.NewGuid());
        Assert.Null(otherSchool);
        var second = await users.GetTeacherForGradebookAsync(teacherB);
        Assert.NotNull(second);

        var oldDirectory = await Sample(12, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var loaded = await users.GetAllForIndexAsync();
            watch.Stop();
            return new SampleHit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count,
                loaded.Count, loaded.Count, loaded.Count, probe.Snapshot());
        });
        var newDirectory = await Sample(12, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var page = await users.GetIndexPageAsync(new UserIndexFilter { Page = 1 });
            watch.Stop();
            return new SampleHit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count,
                page.Rows.Count, page.TotalCount, page.GroupOptions.Count, probe.Snapshot());
        });

        var census = await users.GetAllForIndexAsync();
        Assert.Equal(2070, census.Count);
        var ordered = census.OrderBy(u => u.Name).ThenBy(u => u.LastName).ThenBy(u => u.Id).ToList();
        var page1 = await users.GetIndexPageAsync(new UserIndexFilter { Page = 1 });
        var page2 = await users.GetIndexPageAsync(new UserIndexFilter { Page = 2 });
        Assert.Equal(ordered.Take(25).Select(u => u.Id), page1.Rows.Select(r => r.Id));
        Assert.Equal(ordered.Skip(25).Take(25).Select(u => u.Id), page2.Rows.Select(r => r.Id));
        Assert.Equal(2070, page1.TotalCount);
        Assert.Equal((int)Math.Ceiling(2070 / 25d), page1.TotalPages);

        var shown = new Dictionary<Guid, UserIndexRow>();
        foreach (var row in page1.Rows) shown[row.Id] = row;
        foreach (var row in page2.Rows) shown[row.Id] = row;
        var labelMismatches = 0;
        var multiActive = census.Count(u => (u.StudentAssignments?.Count(sa => sa.IsActive) ?? 0) > 1);
        foreach (var user in ordered.Take(50))
        {
            if (!shown.TryGetValue(user.Id, out var actual))
                continue;
            var expected = ExpectedRow(user);
            if (expected.Grade != actual.GradeName || expected.Key != actual.GroupKey || expected.Label != actual.GroupLabel)
                labelMismatches++;
        }

        var searchKey = new[] { "a", "e", "o", "i", "n" }
            .Select(term => new { Term = term, Count = ordered.Count(u => MatchesSearch(u, term)) })
            .Where(item => item.Count > 25)
            .OrderBy(item => item.Count)
            .First().Term;
        var searchPages = await AllPages(users, new UserIndexFilter { Search = searchKey });
        var searchExpected = ordered.Where(u => MatchesSearch(u, searchKey)).Select(u => u.Id).ToList();
        Assert.True(searchExpected.Count > 25);
        Assert.Equal(searchExpected, searchPages);

        var gradeName = ordered.Select(ExpectedRow).Where(r => r.Grade != "N/A" && r.Grade != "Sin asignar")
            .GroupBy(r => r.Grade).OrderByDescending(g => g.Count()).First().Key;
        var combined = await AllPages(users, new UserIndexFilter { Role = "Estudiante", Grade = gradeName, Search = searchKey });
        var combinedExpected = ordered.Where(u => IsStudent(u.Role) && ExpectedRow(u).Grade == gradeName && MatchesSearch(u, searchKey)).Select(u => u.Id).ToList();
        Assert.Equal(combinedExpected, combined);

        var empty = await users.GetIndexPageAsync(new UserIndexFilter { Search = "zzzznada-fase2" });
        Assert.Equal(0, empty.TotalCount);
        Assert.Empty(empty.Rows);

        var narrowed = await users.GetIndexPageAsync(new UserIndexFilter { Role = "Director", Page = 9 });
        Assert.Equal(1, narrowed.Page);

        var oldKeys = GroupKeys(census);
        var newKeys = page1.GroupOptions.Select(o => o.Key).OrderBy(k => k).ToList();
        var missingKeys = oldKeys.Except(newKeys).ToList();

        var oldBookStats = Stats(Tail(oldBook.Select(s => s.WallMs)));
        var newBookStats = Stats(Tail(newBook.Select(s => s.WallMs)));
        var oldBookSql = Stats(Tail(oldBook.Select(s => s.SqlMs)));
        var newBookSql = Stats(Tail(newBook.Select(s => s.SqlMs)));
        var oldPageStats = Stats(Tail(oldPage.Select(s => s.WallMs)));
        var newPageStats = Stats(Tail(newPage.Select(s => s.WallMs)));
        var oldDirStats = Stats(Tail(oldDirectory.Select(s => s.WallMs)));
        var newDirStats = Stats(Tail(newDirectory.Select(s => s.WallMs)));
        var oldDirSql = Stats(Tail(oldDirectory.Select(s => s.SqlMs)));
        var newDirSql = Stats(Tail(newDirectory.Select(s => s.SqlMs)));

        var folder = Path.Combine(FindRepoRoot(), "EVIDENCIAS_KRONOSCHOOL_OPTIMIZACION_LINQ_FASE2");
        Directory.CreateDirectory(folder);
        var plans = Path.Combine(folder, "planes");
        Directory.CreateDirectory(plans);
        await File.WriteAllTextAsync(Path.Combine(plans, "libro_antes.sql"), Anonymize(string.Join("\n\n", oldBook[0].Sql.Select(c => c.Sql))));
        await File.WriteAllTextAsync(Path.Combine(plans, "libro_despues.sql"), Anonymize(string.Join("\n\n", newBook[0].Sql.Select(c => c.Sql))));
        await File.WriteAllTextAsync(Path.Combine(plans, "directorio_antes.sql"), Anonymize(string.Join("\n\n", oldDirectory[0].Sql.Select(c => c.Sql))));
        await File.WriteAllTextAsync(Path.Combine(plans, "directorio_despues.sql"), Anonymize(string.Join("\n\n", newDirectory[0].Sql.Select(c => c.Sql))));
        await File.WriteAllTextAsync(Path.Combine(plans, "libro_antes.txt"), await ExplainAll(connection, oldBook[^1].Sql));
        await File.WriteAllTextAsync(Path.Combine(plans, "libro_despues.txt"), await ExplainAll(connection, newBook[^1].Sql));
        await File.WriteAllTextAsync(Path.Combine(plans, "directorio_antes.txt"), await ExplainAll(connection, oldDirectory[^1].Sql));
        await File.WriteAllTextAsync(Path.Combine(plans, "directorio_despues.txt"), await ExplainAll(connection, newDirectory[^1].Sql));

        var payload = new
        {
            runId = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            database = dbName,
            schoolId,
            teacherA,
            teacherB,
            teachers = teachers.Count,
            assignments = 874,
            users = census.Count,
            pairMismatches,
            labelMismatches,
            multiActive,
            missingGroupKeys = missingKeys.Count,
            search = searchKey,
            searchCount = searchExpected.Count,
            combinedCount = combinedExpected.Count,
            gradebookQuery = new { before = Pack(oldBook, oldBookStats, oldBookSql), after = Pack(newBook, newBookStats, newBookSql) },
            gradebookPage = new { before = Pack(oldPage, oldPageStats, Stats(Tail(oldPage.Select(s => s.SqlMs)))), after = Pack(newPage, newPageStats, Stats(Tail(newPage.Select(s => s.SqlMs)))) },
            directory = new { before = Pack(oldDirectory, oldDirStats, oldDirSql), after = Pack(newDirectory, newDirStats, newDirSql) }
        };
        await File.WriteAllTextAsync(Path.Combine(folder, "medicion.json"), JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        await File.WriteAllTextAsync(Path.Combine(folder, "INFORME.md"), Informe(payload.runId, oldBookStats, newBookStats, oldBookSql, newBookSql, oldPageStats, newPageStats, oldDirStats, newDirStats, oldDirSql, newDirSql, pairMismatches, labelMismatches, multiActive, missingKeys.Count, searchKey, searchExpected.Count, combinedExpected.Count, census.Count));
        await File.WriteAllTextAsync(Path.Combine(folder, "MATRIZ_ANTES_DESPUES.md"), Matriz(oldBookStats, newBookStats, oldBookSql, newBookSql, oldPageStats, newPageStats, oldDirStats, newDirStats, oldDirSql, newDirSql, census.Count));

        Assert.Equal(0, pairMismatches);
        Assert.Equal(0, labelMismatches);
        Assert.Empty(missingKeys);
    }

    private static async Task<List<Guid>> AllPages(UserService users, UserIndexFilter filter)
    {
        var first = await users.GetIndexPageAsync(filter);
        var ids = first.Rows.Select(r => r.Id).ToList();
        for (var page = 2; page <= first.TotalPages; page++)
        {
            filter.Page = page;
            var next = await users.GetIndexPageAsync(filter);
            ids.AddRange(next.Rows.Select(r => r.Id));
        }
        return ids;
    }

    private static bool MatchesSearch(User user, string term)
    {
        var full = ((user.Name ?? "") + " " + (user.LastName ?? "")).Trim();
        return Contains(user.Name, term) || Contains(user.LastName, term) || Contains(full, term) || Contains(user.Email, term) || Contains(user.DocumentId, term);
    }

    private static bool Contains(string? value, string term) =>
        (value ?? "").Contains(term, StringComparison.OrdinalIgnoreCase);

    private static bool IsStudent(string? role)
    {
        var value = role?.ToLowerInvariant();
        return value == "student" || value == "estudiante";
    }

    private static (string Grade, string Key, string Label) ExpectedRow(User user)
    {
        if (!IsStudent(user.Role))
            return ("N/A", "N/A", "N/A");
        var assignment = user.StudentAssignments?.Where(sa => sa.IsActive).OrderBy(sa => sa.Id).FirstOrDefault();
        if (assignment == null)
            return ("Sin asignar", "Sin asignar", "Sin asignar");
        var grade = string.IsNullOrWhiteSpace(assignment.Grade?.Name) ? "Sin asignar" : assignment.Grade!.Name;
        return (grade, AcademicGroupLabelHelper.FilterKey(assignment.GradeId, assignment.GroupId, assignment.ShiftId),
            AcademicGroupLabelHelper.Format(assignment.Grade?.Name, assignment.Group?.Name, assignment.Shift?.Name));
    }

    private static List<string> GroupKeys(IEnumerable<User> users)
    {
        var map = new HashSet<string>(StringComparer.Ordinal);
        foreach (var assignment in users.SelectMany(u => u.StudentAssignments ?? Enumerable.Empty<StudentAssignment>()).Where(sa => sa.IsActive))
        {
            var key = AcademicGroupLabelHelper.FilterKey(assignment.GradeId, assignment.GroupId, assignment.ShiftId);
            if (key != "Sin asignar")
                map.Add(key);
        }
        return map.OrderBy(k => k).ToList();
    }

    private static List<string> Pairs(User teacher) =>
        (teacher.TeacherAssignments ?? new List<TeacherAssignment>())
        .Select(a => $"{a.SubjectAssignment.SubjectId:N}|{a.SubjectAssignment.GroupId:N}|{a.SubjectAssignment.GradeLevelId:N}|{a.SubjectAssignment.Subject?.Name}|{a.SubjectAssignment.Group?.Name}|{a.SubjectAssignment.GradeLevel?.Name}")
        .OrderBy(v => v, StringComparer.Ordinal)
        .ToList();

    private static async Task<List<SampleHit>> Sample(int count, Func<Task<SampleHit>> action)
    {
        var hits = new List<SampleHit>();
        for (var i = 0; i < count; i++)
            hits.Add(await action());
        return hits;
    }

    private static List<double> Tail(IEnumerable<double> values) => values.Skip(1).ToList();

    private static object Pack(List<SampleHit> hits, Timing wall, Timing sql) => new
    {
        wallMedian = wall.MedianMs,
        wallP95 = wall.P95Ms,
        sqlMedian = sql.MedianMs,
        sqlP95 = sql.P95Ms,
        commands = hits[^1].Commands,
        materialized = hits[^1].Materialized,
        total = hits[^1].Total,
        extra = hits[^1].Extra,
        wallSamples = Tail(hits.Select(h => Math.Round(h.WallMs, 2))),
        sqlSamples = Tail(hits.Select(h => Math.Round(h.SqlMs, 2)))
    };

    private static string Informe(string runId, Timing oldBook, Timing newBook, Timing oldBookSql, Timing newBookSql, Timing oldPage, Timing newPage, Timing oldDir, Timing newDir, Timing oldDirSql, Timing newDirSql, int pairs, int labels, int multi, int missingKeys, string search, int searchCount, int combined, int users)
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo("es-ES");
        string N(double value) => value.ToString("N2", culture);
        return $"""
            # Fase 2 — libro docente y directorio

            Corrida: {runId}. Copia: schoolmanagement_rehab_copy. Colegio único. Docentes 129. Asignaciones 874. Usuarios con colegio {users}. La auditoría hablaba de 2071 usuarios; esta copia tiene {users}.
            Percentil lineal: 12 ejecuciones, se descarta la primera, n=11, índice p*(n-1). Mediana p=0.50. p95 en el índice 9.5.
            El tiempo de consulta es la suma de los comandos SQL de esa operación. El tiempo de carga es el cronómetro de la composición de la pantalla, sin HTTP. El plan EXPLAIN (ANALYZE, BUFFERS) es aparte y no entra en la mediana.

            ## Libro docente

            Pares materia-grupo-grado distintos entre la consulta anterior y la nueva, para los 129 docentes: {pairs}.
            Consulta anterior: 129 docentes y 874 asignaciones. Consulta nueva: 1 docente y sus asignaciones.
            Método anterior, mediana {N(oldBook.MedianMs)} ms, p95 {N(oldBook.P95Ms)} ms. SQL mediana {N(oldBookSql.MedianMs)} ms, p95 {N(oldBookSql.P95Ms)} ms.
            Método nuevo, mediana {N(newBook.MedianMs)} ms, p95 {N(newBook.P95Ms)} ms. SQL mediana {N(newBookSql.MedianMs)} ms, p95 {N(newBookSql.P95Ms)} ms.
            Carga de la pantalla, sin el cierre automático de trimestres: mediana {N(oldPage.MedianMs)} ms antes, {N(newPage.MedianMs)} ms ahora. p95 {N(oldPage.P95Ms)} ms antes, {N(newPage.P95Ms)} ms ahora.

            ## Directorio

            Filas materializadas: {users} antes, 25 ahora. El total autorizado sigue siendo {users}.
            Método anterior, mediana {N(oldDir.MedianMs)} ms, p95 {N(oldDir.P95Ms)} ms. SQL mediana {N(oldDirSql.MedianMs)} ms, p95 {N(oldDirSql.P95Ms)} ms.
            Página nueva, mediana {N(newDir.MedianMs)} ms, p95 {N(newDir.P95Ms)} ms. SQL mediana {N(newDirSql.MedianMs)} ms, p95 {N(newDirSql.P95Ms)} ms.
            Etiquetas de grado y grupo distintas frente a la asignación activa de menor id: {labels}. Estudiantes con más de una asignación activa: {multi}. Claves de grupo de asignaciones que faltan en el selector: {missingKeys}.
            Búsqueda «{search}»: {searchCount} coincidencias, más de una página, mismas filas y el mismo orden. Filtro combinado estudiante + grado + esa búsqueda: {combined}. Búsqueda vacía: 0. Pedir la página 9 de Director vuelve a la página 1.

            El aislamiento entre dos colegios no se puede probar en esta copia porque solo tiene un colegio. Queda para el QA publicado.
            """;
    }

    private static string Matriz(Timing oldBook, Timing newBook, Timing oldBookSql, Timing newBookSql, Timing oldPage, Timing newPage, Timing oldDir, Timing newDir, Timing oldDirSql, Timing newDirSql, int users)
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo("es-ES");
        string N(double value) => value.ToString("N2", culture);
        return $"""
            # Matriz antes y después

            | Pantalla | Filas materializadas antes | Filas materializadas ahora | Consulta p95 antes | Consulta p95 ahora | SQL p95 antes | SQL p95 ahora | Carga p95 antes | Carga p95 ahora |
            |---|---:|---:|---:|---:|---:|---:|---:|---:|
            | Libro docente | 129 docentes, 874 asignaciones | 1 docente | {N(oldBook.P95Ms)} ms | {N(newBook.P95Ms)} ms | {N(oldBookSql.P95Ms)} ms | {N(newBookSql.P95Ms)} ms | {N(oldPage.P95Ms)} ms | {N(newPage.P95Ms)} ms |
            | Directorio | {users} | 25 | {N(oldDir.P95Ms)} ms | {N(newDir.P95Ms)} ms | {N(oldDirSql.P95Ms)} ms | {N(newDirSql.P95Ms)} ms | {N(oldDir.P95Ms)} ms | {N(newDir.P95Ms)} ms |

            Mediana del libro: consulta {N(oldBook.MedianMs)} → {N(newBook.MedianMs)} ms. SQL {N(oldBookSql.MedianMs)} → {N(newBookSql.MedianMs)} ms. Carga {N(oldPage.MedianMs)} → {N(newPage.MedianMs)} ms.
            Mediana del directorio: consulta {N(oldDir.MedianMs)} → {N(newDir.MedianMs)} ms. SQL {N(oldDirSql.MedianMs)} → {N(newDirSql.MedianMs)} ms.
            """;
    }

    private static async Task<string> ExplainAll(string connection, IReadOnlyList<Captured> commands)
    {
        var blocks = new List<string>();
        foreach (var command in commands.Take(4))
        {
            try
            {
                blocks.Add(await Explain(connection, command.Sql, command.Parameters));
            }
            catch (Exception ex)
            {
                blocks.Add("No se pudo explicar este comando: " + ex.GetType().Name);
            }
        }
        return string.Join(Environment.NewLine + Environment.NewLine, blocks);
    }

    private static async Task<string> Explain(string connection, string sql, IReadOnlyList<(string Name, object? Value)> parameters)
    {
        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("EXPLAIN (ANALYZE, BUFFERS) " + sql, conn);
        foreach (var parameter in parameters)
            cmd.Parameters.AddWithValue(parameter.Name, parameter.Value ?? DBNull.Value);
        await using var reader = await cmd.ExecuteReaderAsync();
        var lines = new List<string>();
        while (await reader.ReadAsync())
            lines.Add(reader.GetString(0));
        return Anonymize(string.Join(Environment.NewLine, lines));
    }

    private static string Anonymize(string? sql)
    {
        if (string.IsNullOrEmpty(sql))
            return "";
        return Regex.Replace(sql, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", "{uuid}");
    }

    private static async Task<string> Scalar(SchoolDbContext ctx, string sql)
    {
        var connection = ctx.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        return (await cmd.ExecuteScalarAsync())?.ToString() ?? "";
    }

    private static DbContextOptions<SchoolDbContext> Options(string connection, CommandProbe probe) =>
        new DbContextOptionsBuilder<SchoolDbContext>().UseNpgsql(connection, o => o.CommandTimeout(180)).AddInterceptors(probe).Options;

    private static string ConnectionFor(string database)
    {
        var json = File.ReadAllText(Path.Combine(FindRepoRoot(), "appsettings.Development.json"));
        var source = JsonDocument.Parse(json).RootElement.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString()
            ?? throw new InvalidOperationException("No hay cadena de desarrollo.");
        return Regex.Replace(source, @"Database=[^;]*", "Database=" + database);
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
    private sealed record Captured(string Sql, List<(string Name, object? Value)> Parameters);
    private sealed record SampleHit(double WallMs, double SqlMs, int Commands, int Materialized, int Total, int Extra, List<Captured> Sql);

    private sealed class FixedUser : ICurrentUserService
    {
        private readonly User _user;
        public FixedUser(User user) => _user = user;
        public Task<Guid?> GetCurrentUserIdAsync() => Task.FromResult<Guid?>(_user.Id);
        public Task<User?> GetCurrentUserAsync() => Task.FromResult<User?>(_user);
        public Task<bool> IsAuthenticatedAsync() => Task.FromResult(true);
        public Task<string?> GetCurrentUserRoleAsync() => Task.FromResult<string?>(_user.Role);
        public Task<School?> GetCurrentUserSchoolAsync() => Task.FromResult<School?>(new School { Id = _user.SchoolId!.Value });
    }

    private sealed class CommandProbe : DbCommandInterceptor
    {
        private long _started;
        public List<(string Sql, double Ms, List<(string Name, object? Value)> Parameters)> Commands { get; } = new();
        public List<Captured> Snapshot() => Commands.Select(c => new Captured(c.Sql, c.Parameters.ToList())).ToList();
        public double SqlMilliseconds => Commands.Sum(c => c.Ms);
        public void Clear() => Commands.Clear();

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
            Commands.Add((command.CommandText, Stopwatch.GetElapsedTime(_started).TotalMilliseconds, ParametersOf(command)));
            return result;
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            Commands.Add((command.CommandText, Stopwatch.GetElapsedTime(_started).TotalMilliseconds, ParametersOf(command)));
            return ValueTask.FromResult(result);
        }

        private static List<(string Name, object? Value)> ParametersOf(DbCommand command) =>
            command.Parameters.Cast<System.Data.Common.DbParameter>()
                .Select(p => (p.ParameterName.StartsWith('@') ? p.ParameterName : "@" + p.ParameterName, p.Value))
                .ToList();
    }
}
