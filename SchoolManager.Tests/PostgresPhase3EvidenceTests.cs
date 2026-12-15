using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Implementations;
using SchoolManager.ViewModels;

namespace SchoolManager.Tests;

public class PostgresPhase3EvidenceTests
{
    [Fact]
    public async Task Fase3_reutiliza_notas_y_mide_reportes()
    {
        var database = Environment.GetEnvironmentVariable("KRONO_FASE3_DB");
        if (string.IsNullOrWhiteSpace(database))
            return;

        var connection = ConnectionFor(database);
        var probe = new CommandProbe();
        await using var ctx = new SchoolDbContext(Options(connection, probe));
        Assert.Equal(database, await Scalar(ctx, "SELECT current_database()"));

        var schoolId = await ctx.Schools.Select(s => s.Id).FirstAsync();
        var civica = await ctx.Subjects.AsNoTracking().FirstAsync(s => s.Name == "CÍVICA" && s.SchoolId == schoolId);
        var slot = await (
            from ta in ctx.TeacherAssignments.AsNoTracking()
            where ta.SubjectAssignment.SubjectId == civica.Id
                && ta.SubjectAssignment.SchoolId == schoolId
            select new
            {
                ta.TeacherId,
                ta.SubjectAssignment.GroupId,
                ta.SubjectAssignment.GradeLevelId
            }).FirstAsync();

        var bulk = await ReportesInstitucionalesBulkLoader.LoadAsync(
            ctx, schoolId, slot.GroupId, slot.GradeLevelId, civica.Id);
        var mismatches = 0;
        var compared = 0;
        var missing = 0;
        var present = 0;
        foreach (var est in bulk.Estudiantes)
        {
            foreach (var trimestre in new[] { "1T", "2T", "3T" })
            {
                var legacy = await LegacyNotaAsync(ctx, schoolId, slot.TeacherId, civica.Id, slot.GroupId, slot.GradeLevelId, trimestre, est.StudentId);
                var current = ReportesInstitucionalesBulkLoader.NotaFinalIndexDesdeBulk(
                    bulk, est.StudentId, trimestre, civica.Id, schoolId, slot.TeacherId);
                compared++;
                if (legacy != current)
                    mismatches++;
                if (current is null) missing++; else present++;
            }
        }

        var withAbsence = bulk.Estudiantes.Count(e =>
        {
            var att = FormatoCarpetasAttendanceCalculator.FromBulk(bulk, e.StudentId);
            return att.TotalAusencias == att.AusenciasT1 + att.AusenciasT2 + att.AusenciasT3
                && att.TotalAusencias > 0
                && (att.AusenciasT1 > 0 || att.AusenciasT2 > 0 || att.AusenciasT3 > 0);
        });
        var doubled = bulk.Estudiantes.Count(e =>
        {
            var att = FormatoCarpetasAttendanceCalculator.FromBulk(bulk, e.StudentId);
            return att.TotalAusencias != att.AusenciasT1 + att.AusenciasT2 + att.AusenciasT3;
        });

        var aprobados = new AprobadosReprobadosService(ctx, NullLogger<AprobadosReprobadosService>.Instance, new NoHttp());
        var host = new ContentRoot(FindRepoRoot());
        var legacyHits = await Sample(12, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var loaded = await ReportesInstitucionalesBulkLoader.LoadAsync(ctx, schoolId, slot.GroupId, slot.GradeLevelId, civica.Id);
            foreach (var trimestre in new[] { "1T", "2T", "3T" })
                await LegacyHeadersAndScoresAsync(ctx, schoolId, slot.TeacherId, civica.Id, slot.GroupId, slot.GradeLevelId, trimestre);
            watch.Stop();
            return new Hit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count, loaded.Scores.Count, probe.SqlText());
        });
        var newHits = await Sample(12, async () =>
        {
            probe.Clear();
            var service = new ReportesInstitucionalesService(ctx, aprobados, null!, host);
            var watch = Stopwatch.StartNew();
            var model = await service.ObtenerFormatoCarpetasReporteAsync(
                schoolId, "Media", civica.Id, slot.GroupId, slot.GradeLevelId, null, "", "");
            watch.Stop();
            return new Hit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count, model.Filas.Count, probe.SqlText());
        });
        var excelHits = await Sample(8, async () =>
        {
            probe.Clear();
            var service = new ReportesInstitucionalesService(ctx, aprobados, null!, host);
            var watch = Stopwatch.StartNew();
            var bytes = await service.ExportarFormatoCarpetasExcelAsync(
                schoolId, "Media", civica.Id, slot.GroupId, slot.GradeLevelId, null, "", "");
            watch.Stop();
            return new Hit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count, bytes.Length, probe.SqlText());
        });

        var oneHits = await Sample(12, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var report = await aprobados.GenerarReporteAsync(
                schoolId, "1T", slot.GradeLevelId.ToString(), civica.Id, slot.GroupId, slot.GradeLevelId, null);
            watch.Stop();
            return new Hit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count, report.Estadisticas.Sum(e => e.TotalEstudiantes), probe.SqlText());
        });
        var wideHits = await Sample(3, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var report = await aprobados.GenerarReporteAsync(
                schoolId, AprobadosReprobadosFiltroValores.Todos, AprobadosReprobadosFiltroValores.Todos,
                Guid.Empty, Guid.Empty, Guid.Empty, null);
            watch.Stop();
            return new Hit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count, report.CantidadAsignaciones, probe.SqlText());
        });

        var folder = Path.Combine(FindRepoRoot(), "EVIDENCIAS_KRONOSCHOOL_OPTIMIZACION_LINQ_FASE3");
        Directory.CreateDirectory(Path.Combine(folder, "planes"));
        await File.WriteAllTextAsync(Path.Combine(folder, "planes", "carpetas_antes.sql"), Anonymize(legacyHits[^1].Sql));
        await File.WriteAllTextAsync(Path.Combine(folder, "planes", "carpetas_despues.sql"), Anonymize(newHits[^1].Sql));
        await File.WriteAllTextAsync(Path.Combine(folder, "planes", "aprobados_grupo.sql"), Anonymize(oneHits[^1].Sql));
        await File.WriteAllTextAsync(Path.Combine(folder, "planes", "aprobados_amplio.sql"), Anonymize(wideHits[^1].Sql));

        var payload = new
        {
            runId = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            database,
            schoolId,
            subject = civica.Name,
            groupId = slot.GroupId,
            gradeLevelId = slot.GradeLevelId,
            teacherId = slot.TeacherId,
            students = bulk.Estudiantes.Count,
            compared,
            mismatches,
            missing,
            present,
            withAbsence,
            doubled,
            activities = bulk.Activities.Count,
            scores = bulk.Scores.Count,
            carpetas = new { before = Pack(legacyHits), preview = Pack(newHits), excel = Pack(excelHits) },
            aprobadosGrupo = Pack(oneHits),
            aprobadosAmplio = Pack(wideHits),
            recoveryInCopy = await ctx.Activities.CountAsync(a => a.Type != null && a.Type.ToLower().Contains("recup"))
        };
        await File.WriteAllTextAsync(Path.Combine(folder, "medicion.json"), JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        Assert.Equal(0, mismatches);
        Assert.Equal(0, doubled);
        Assert.True(withAbsence > 0);
    }

    [Fact]
    public void Recuperacion_y_nota_faltante_siguen_la_regla_del_libro()
    {
        var school = Guid.NewGuid();
        var teacher = Guid.NewGuid();
        var subject = Guid.NewGuid();
        var t1 = Guid.NewGuid();
        var apreciacion = Guid.NewGuid();
        var examen = Guid.NewGuid();
        var recuperacion = Guid.NewGuid();
        var student = Guid.NewGuid();
        var bulk = new ReportesGrupoBulkData
        {
            TrimesterNameToId = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase) { ["1T"] = t1 },
            Activities = new List<ReportesActivityRow>
            {
                Row(apreciacion, "Apreciación 1", "notas de apreciación", teacher, subject, school, t1),
                Row(examen, "Examen I", "examen final", teacher, subject, school, t1),
                Row(recuperacion, "Recuperación", "recuperación", teacher, subject, school, t1)
            },
            Scores = new Dictionary<(Guid, Guid), decimal?>
            {
                [(student, apreciacion)] = 4.5m,
                [(student, examen)] = 2.0m,
                [(student, recuperacion)] = 4.0m
            }
        };
        var withRecovery = ReportesInstitucionalesBulkLoader.NotaFinalIndexDesdeBulk(bulk, student, "1T", subject, school, teacher);
        bulk.Scores[(student, recuperacion)] = null;
        var withoutRecovery = ReportesInstitucionalesBulkLoader.NotaFinalIndexDesdeBulk(bulk, student, "1T", subject, school, teacher);
        bulk.Scores.Remove((student, apreciacion));
        bulk.Scores.Remove((student, examen));
        bulk.Scores.Remove((student, recuperacion));
        var missing = ReportesInstitucionalesBulkLoader.NotaFinalIndexDesdeBulk(bulk, student, "1T", subject, school, teacher);
        bulk.Scores[(student, examen)] = 0m;
        var zero = ReportesInstitucionalesBulkLoader.NotaFinalIndexDesdeBulk(bulk, student, "1T", subject, school, teacher);

        Assert.Equal(4.2m, withRecovery);
        Assert.Equal(3.2m, withoutRecovery);
        Assert.Null(missing);
        Assert.Equal(0m, zero);
    }

    private static ReportesActivityRow Row(Guid id, string name, string type, Guid teacher, Guid subject, Guid school, Guid trimester) =>
        new()
        {
            Id = id,
            Name = name,
            Type = type,
            Trimester = "1T",
            TrimesterId = trimester,
            SubjectId = subject,
            TeacherId = teacher,
            SchoolId = school,
            CreatedAt = DateTime.UtcNow
        };

    private static async Task<decimal?> LegacyNotaAsync(
        SchoolDbContext ctx, Guid schoolId, Guid teacherId, Guid subjectId, Guid groupId, Guid gradeLevelId, string trimestre, Guid studentId)
    {
        var trimester = await ctx.Trimesters.AsNoTracking().FirstOrDefaultAsync(t => t.Name == trimestre && t.SchoolId == schoolId);
        if (trimester == null)
            return null;
        var headers = await ctx.Activities.AsNoTracking()
            .VisibleOnTeacherGradebookIndex(teacherId, groupId, subjectId, gradeLevelId, schoolId, trimester.Id, trimestre)
            .OrderBy(a => a.CreatedAt)
            .Select(a => new ActivityHeaderDto { Id = a.Id, Name = a.Name, Type = a.Type })
            .ToListAsync();
        if (headers.Count == 0)
            return null;
        var notas = await ctx.StudentActivityScores.AsNoTracking()
            .Where(sa => sa.StudentId == studentId
                && sa.Activity.TeacherId == teacherId
                && sa.Activity.SubjectId == subjectId
                && sa.Activity.GroupId == groupId
                && sa.Activity.GradeLevelId == gradeLevelId
                && sa.Activity.Trimester == trimestre)
            .OrderBy(sa => sa.Activity.CreatedAt)
            .ThenBy(sa => sa.Activity.Id)
            .Select(sa => new NotaDetalleDto
            {
                Tipo = sa.Activity.Type,
                Actividad = sa.Activity.Name,
                Nota = sa.Score.HasValue ? sa.Score.Value.ToString("0.00", CultureInfo.InvariantCulture) : ""
            })
            .ToListAsync();
        return TeacherGradebookIndexCalculator.CalcularNotaFinal(headers, notas);
    }

    private static async Task LegacyHeadersAndScoresAsync(
        SchoolDbContext ctx, Guid schoolId, Guid teacherId, Guid subjectId, Guid groupId, Guid gradeLevelId, string trimestre)
    {
        var trimester = await ctx.Trimesters.AsNoTracking().FirstOrDefaultAsync(t => t.Name == trimestre && t.SchoolId == schoolId);
        if (trimester == null)
            return;
        await ctx.Activities.AsNoTracking()
            .VisibleOnTeacherGradebookIndex(teacherId, groupId, subjectId, gradeLevelId, schoolId, trimester.Id, trimestre)
            .OrderBy(a => a.CreatedAt)
            .Select(a => new { a.Id, a.Name, a.Type })
            .ToListAsync();
        await ctx.StudentActivityScores.AsNoTracking()
            .Where(sa => sa.Activity.TeacherId == teacherId
                && sa.Activity.SubjectId == subjectId
                && sa.Activity.GroupId == groupId
                && sa.Activity.GradeLevelId == gradeLevelId
                && sa.Activity.Trimester == trimestre)
            .Select(sa => new { sa.StudentId, sa.ActivityId, sa.Score })
            .ToListAsync();
    }

    private static async Task<List<Hit>> Sample(int count, Func<Task<Hit>> action)
    {
        var hits = new List<Hit>();
        for (var i = 0; i < count; i++)
            hits.Add(await action());
        return hits;
    }

    private static object Pack(List<Hit> hits)
    {
        var wall = hits.Skip(1).Select(h => h.WallMs).ToList();
        var sql = hits.Skip(1).Select(h => h.SqlMs).ToList();
        return new
        {
            commands = hits[^1].Commands,
            rows = hits[^1].Rows,
            wallMedian = Stats(wall).Median,
            wallP95 = Stats(wall).P95,
            sqlMedian = Stats(sql).Median,
            sqlP95 = Stats(sql).P95,
            wallSamples = wall.Select(v => Math.Round(v, 2)),
            sqlSamples = sql.Select(v => Math.Round(v, 2))
        };
    }

    private static (double Median, double P95) Stats(IReadOnlyList<double> values)
    {
        var ordered = values.OrderBy(v => v).ToArray();
        return (Math.Round(Percentile(ordered, 0.50), 2), Math.Round(Percentile(ordered, 0.95), 2));
    }

    private static double Percentile(double[] ordered, double p)
    {
        if (ordered.Length == 0) return 0;
        var index = p * (ordered.Length - 1);
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);
        if (lower == upper) return ordered[lower];
        return ordered[lower] + (ordered[upper] - ordered[lower]) * (index - lower);
    }

    private static string Anonymize(string? sql) =>
        Regex.Replace(sql ?? "", @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", "{uuid}");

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

    private sealed record Hit(double WallMs, double SqlMs, int Commands, int Rows, string Sql);

    private sealed class ContentRoot : Microsoft.AspNetCore.Hosting.IWebHostEnvironment
    {
        public ContentRoot(string root) { ContentRootPath = root; WebRootPath = root; }
        public string ApplicationName { get; set; } = "SchoolManager";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
        public string ContentRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Development";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
        public string WebRootPath { get; set; }
    }

    private sealed class NoHttp : System.Net.Http.IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class CommandProbe : DbCommandInterceptor
    {
        private long _started;
        public List<(string Sql, double Ms)> Commands { get; } = new();
        public double SqlMilliseconds => Commands.Sum(c => c.Ms);
        public string SqlText() => string.Join("\n\n", Commands.Select(c => c.Sql));
        public void Clear() => Commands.Clear();

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(System.Data.Common.DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            _started = Stopwatch.GetTimestamp();
            return ValueTask.FromResult(result);
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(System.Data.Common.DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            Commands.Add((command.CommandText, Stopwatch.GetElapsedTime(_started).TotalMilliseconds));
            return ValueTask.FromResult(result);
        }
    }
}
