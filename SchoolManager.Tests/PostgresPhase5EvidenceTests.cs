using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Implementations;
using SchoolManager.ViewModels;

namespace SchoolManager.Tests;

public class PostgresPhase5EvidenceTests
{
    [Fact]
    public async Task Fase5_mide_el_filtro_amplio_de_aprobados()
    {
        var database = Environment.GetEnvironmentVariable("KRONO_FASE5_DB");
        if (string.IsNullOrWhiteSpace(database))
            return;

        var label = Environment.GetEnvironmentVariable("KRONO_FASE5_LABEL");
        if (string.IsNullOrWhiteSpace(label))
            label = "antes";

        var connection = ConnectionFor(database);
        var probe = new CommandProbe();
        await using var ctx = new SchoolDbContext(Options(connection, probe));
        Assert.Equal(database, await Scalar(ctx, "SELECT current_database()"));

        var schools = await ctx.Schools.AsNoTracking()
            .Select(s => new { s.Id, s.Name })
            .ToListAsync();
        var schoolId = schools[0].Id;
        var civica = await ctx.Subjects.AsNoTracking().FirstAsync(s => s.Name == "CÍVICA" && s.SchoolId == schoolId);
        var slot = await (
            from ta in ctx.TeacherAssignments.AsNoTracking()
            where ta.SubjectAssignment.SubjectId == civica.Id && ta.SubjectAssignment.SchoolId == schoolId
            select new { ta.TeacherId, ta.SubjectAssignment.GroupId, ta.SubjectAssignment.GradeLevelId })
            .FirstAsync();

        var service = new AprobadosReprobadosService(ctx, NullLogger<AprobadosReprobadosService>.Instance, new NoHttp());
        var groupHits = await Sample(8, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var report = await service.GenerarReporteAsync(
                schoolId, "1T", slot.GradeLevelId.ToString(), civica.Id, slot.GroupId, slot.GradeLevelId, null);
            watch.Stop();
            return new Hit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count, report.CantidadAsignaciones, probe.SqlText(), Lines(report));
        });
        var wideHits = await Sample(8, async () =>
        {
            probe.Clear();
            var watch = Stopwatch.StartNew();
            var report = await service.GenerarReporteAsync(
                schoolId, AprobadosReprobadosFiltroValores.Todos, AprobadosReprobadosFiltroValores.Todos,
                Guid.Empty, Guid.Empty, Guid.Empty, null);
            watch.Stop();
            return new Hit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count, report.CantidadAsignaciones, probe.SqlText(), Lines(report));
        });

        var wideReport = await service.GenerarReporteAsync(
            schoolId, AprobadosReprobadosFiltroValores.Todos, AprobadosReprobadosFiltroValores.Todos,
            Guid.Empty, Guid.Empty, Guid.Empty, null);
        var pdfHits = new List<double>();
        byte[]? pdf = null;
        for (var i = 0; i < 4; i++)
        {
            var watch = Stopwatch.StartNew();
            var bytes = await service.ExportarAPdfAsync(wideReport, null);
            watch.Stop();
            pdfHits.Add(watch.Elapsed.TotalMilliseconds);
            pdf ??= bytes;
        }

        var stages = await TimeStages(ctx, probe, schoolId, slot.TeacherId);
        var teacherReport = await service.GenerarReporteAsync(
            schoolId, AprobadosReprobadosFiltroValores.Todos, AprobadosReprobadosFiltroValores.Todos,
            Guid.Empty, Guid.Empty, Guid.Empty, slot.TeacherId);
        var teacherOutside = teacherReport.Estadisticas.Count(row =>
            !wideReport.Estadisticas.Any(admin => SameRow(admin, row)));

        object? otherSchool = null;
        if (schools.Count > 1)
        {
            var other = schools.First(s => s.Id != schoolId);
            var otherReport = await service.GenerarReporteAsync(
                other.Id, AprobadosReprobadosFiltroValores.Todos, AprobadosReprobadosFiltroValores.Todos,
                Guid.Empty, Guid.Empty, Guid.Empty, null);
            var leaked = otherReport.Estadisticas.Count(row => wideReport.Estadisticas.Any(admin =>
                admin.Materia == row.Materia && admin.Grado == row.Grado && admin.Grupo == row.Grupo
                && admin.TotalEstudiantes == row.TotalEstudiantes && admin.Aprobados == row.Aprobados
                && admin.Reprobados == row.Reprobados && admin.TotalEstudiantes > 0));
            otherSchool = new { other.Id, other.Name, assignments = otherReport.CantidadAsignaciones, leaked };
        }

        var years = await ctx.AcademicYears.AsNoTracking()
            .Where(y => y.SchoolId == schoolId)
            .Select(y => new { y.Id, y.Name, y.IsActive })
            .ToListAsync();

        var folder = Path.Combine(FindRepoRoot(), "EVIDENCIAS_KRONOSCHOOL_OPTIMIZACION_LINQ_FASE5");
        Directory.CreateDirectory(Path.Combine(folder, "planes"));
        var lines = wideHits[^1].Lines;
        await File.WriteAllLinesAsync(Path.Combine(folder, $"detalle-{label}.txt"), lines);
        await File.WriteAllTextAsync(Path.Combine(folder, "planes", $"aprobados_amplio_{label}.sql"), Anonymize(wideHits[^1].Sql));
        await File.WriteAllTextAsync(Path.Combine(folder, "planes", $"aprobados_grupo_{label}.sql"), Anonymize(groupHits[^1].Sql));
        if (pdf != null)
            await File.WriteAllBytesAsync(Path.Combine(folder, $"aprobados-amplio-{label}.pdf"), pdf);

        var payload = new
        {
            runId = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            label,
            database,
            schoolId,
            schoolName = schools[0].Name,
            schools = schools.Count,
            years = years.Count,
            civica = new { civica.Name, slot.GroupId, slot.GradeLevelId, slot.TeacherId },
            grupo = Pack(groupHits),
            amplio = Pack(wideHits),
            stages,
            pdf = new
            {
                bytes = pdf?.Length ?? 0,
                warmupMs = Math.Round(pdfHits[0], 2),
                medianMs = Stats(pdfHits.Skip(1).ToList()).Median,
                p95Ms = Stats(pdfHits.Skip(1).ToList()).P95,
                samples = pdfHits.Select(v => Math.Round(v, 2))
            },
            teacher = new
            {
                slot.TeacherId,
                assignments = teacherReport.CantidadAsignaciones,
                adminAssignments = wideReport.CantidadAsignaciones,
                rowsOutsideAdmin = teacherOutside
            },
            otherSchool,
            totales = wideReport.TotalesGenerales,
            groupTotals = groupHits[^1].Lines
        };
        await File.WriteAllTextAsync(
            Path.Combine(folder, $"medicion-{label}.json"),
            JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));

        if (label == "despues")
        {
            var before = await File.ReadAllLinesAsync(Path.Combine(folder, "detalle-antes.txt"));
            Assert.Equal(before, lines);
        }

        Assert.Equal(0, teacherOutside);
        Assert.True(teacherReport.CantidadAsignaciones < wideReport.CantidadAsignaciones);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf!, 0, 4));
    }

    [Fact]
    public async Task Fase5_guarda_el_detalle_por_estudiante()
    {
        var database = Environment.GetEnvironmentVariable("KRONO_FASE5_DB");
        var label = Environment.GetEnvironmentVariable("KRONO_FASE5_LABEL");
        if (string.IsNullOrWhiteSpace(database) || string.IsNullOrWhiteSpace(label) || !label.StartsWith("detalle", StringComparison.OrdinalIgnoreCase))
            return;

        var probe = new CommandProbe();
        await using var ctx = new SchoolDbContext(Options(ConnectionFor(database), probe));
        Assert.Equal(database, await Scalar(ctx, "SELECT current_database()"));
        var schoolId = await ctx.Schools.Select(s => s.Id).FirstAsync();
        var rows = await ctx.SubjectAssignments.AsNoTracking()
            .Where(sa => sa.SchoolId == schoolId || sa.Group!.SchoolId == schoolId)
            .Select(sa => new AprobadosReprobadosAsignacionRow
            {
                SubjectId = sa.SubjectId,
                SubjectName = sa.Subject.Name,
                GroupId = sa.GroupId,
                GroupName = sa.Group.Name,
                GradeLevelId = sa.GradeLevelId,
                GradeLevelName = sa.GradeLevel.Name,
                GroupGrade = sa.Group.Grade
            })
            .ToListAsync();
        var asignaciones = rows.GroupBy(r => new { r.SubjectId, r.GroupId, r.GradeLevelId }).Select(g => g.First()).ToList();
        var trimestres = await ctx.Trimesters.AsNoTracking().Where(t => t.SchoolId == schoolId).OrderBy(t => t.Order).Select(t => t.Name).ToListAsync();
        var trimesterIds = await ctx.Trimesters.AsNoTracking().Where(t => t.SchoolId == schoolId && trimestres.Contains(t.Name)).Select(t => t.Id).ToListAsync();
        var bulk = await AprobadosReportBulkLoader.LoadAsync(ctx, asignaciones, trimestres, trimesterIds, null);
        var lines = new List<string>(asignaciones.Count * 20);
        foreach (var asignacion in asignaciones.OrderBy(a => a.SubjectName).ThenBy(a => a.GradeLevelName).ThenBy(a => a.GroupName))
        {
            var key = new AprobadosAsignacionKey { SubjectId = asignacion.SubjectId, GroupId = asignacion.GroupId, GradeLevelId = asignacion.GradeLevelId };
            if (!bulk.EstudiantesPorGrupo.TryGetValue((asignacion.GroupId, asignacion.GradeLevelId), out var estudiantes))
                continue;
            bulk.ActividadesPorAsignacion.TryGetValue(key, out var actividades);
            actividades ??= new List<ReportesActivityRow>();
            foreach (var estudianteId in estudiantes)
            {
                var notas = new List<string>();
                foreach (var trimestre in trimestres)
                {
                    var acts = actividades
                        .Where(a => string.Equals(a.Trimester, trimestre, StringComparison.OrdinalIgnoreCase))
                        .Select(a => new SchoolManager.Models.Activity { Id = a.Id, Type = a.Type })
                        .ToList();
                    if (acts.Count == 0)
                    {
                        notas.Add("-");
                        continue;
                    }
                    var scores = acts.ToDictionary(a => a.Id, a => bulk.Scores.TryGetValue((estudianteId, a.Id), out var score) ? score : null);
                    var nota = GradebookFinalGradeCalculator.CalcularNotaFinal(acts, scores);
                    notas.Add(nota?.ToString(CultureInfo.InvariantCulture) ?? "");
                }
                var numericas = notas.Where(n => n.Length > 0 && n != "-").Select(n => decimal.Parse(n, CultureInfo.InvariantCulture)).ToList();
                var clasificacion = bulk.EstudiantesRetirados.Contains(estudianteId)
                    ? "retirado"
                    : numericas.Count == 0
                        ? "sin"
                        : numericas.Any(n => n < 3.0m) ? "reprobado" : "aprobado";
                lines.Add($"{asignacion.SubjectName}|{asignacion.GroupName}|{asignacion.GradeLevelName}|{estudianteId}|{string.Join(",", notas)}|{clasificacion}");
            }
        }
        var folder = Path.Combine(FindRepoRoot(), "EVIDENCIAS_KRONOSCHOOL_OPTIMIZACION_LINQ_FASE5");
        Directory.CreateDirectory(folder);
        var detailName = label.Equals("detalle", StringComparison.OrdinalIgnoreCase)
            ? "detalle-estudiantes-antes.txt"
            : "detalle-estudiantes-despues.txt";
        await File.WriteAllLinesAsync(Path.Combine(folder, detailName), lines);
        if (detailName.EndsWith("despues.txt", StringComparison.Ordinal))
        {
            var before = await File.ReadAllLinesAsync(Path.Combine(folder, "detalle-estudiantes-antes.txt"));
            Assert.Equal(before, lines);
        }
        Assert.True(lines.Count > 0);
    }

    [Fact]
    public void Un_trimestre_bajo_3_reprueba_y_la_recuperacion_sigue_vigente()
    {
        var student = Guid.NewGuid();
        var key = new AprobadosAsignacionKey { SubjectId = Guid.NewGuid(), GroupId = Guid.NewGuid(), GradeLevelId = Guid.NewGuid() };
        var apreciacion = Guid.NewGuid();
        var examen = Guid.NewGuid();
        var recuperacion = Guid.NewGuid();
        var cero = Guid.NewGuid();
        var bajo = Guid.NewGuid();
        var justo = Guid.NewGuid();
        var alto = Guid.NewGuid();
        var faltante = Guid.NewGuid();

        var activities = new List<ReportesActivityRow>
        {
            Row(apreciacion, "notas de apreciación", "1T"),
            Row(examen, "examen final", "1T"),
            Row(recuperacion, "recuperación", "1T"),
            Row(cero, "examen final", "2T"),
            Row(bajo, "examen final", "3T"),
            Row(justo, "examen final", "1T"),
            Row(alto, "examen final", "2T"),
            Row(faltante, "examen final", "1T")
        };

        var bulk = new AprobadosReportBulkData
        {
            EstudiantesPorGrupo = new Dictionary<(Guid, Guid), List<Guid>> { [(key.GroupId, key.GradeLevelId)] = new() { student } },
            ActividadesPorAsignacion = new Dictionary<AprobadosAsignacionKey, List<ReportesActivityRow>>
            {
                [key] = activities.Where(a => a.Id == apreciacion || a.Id == examen || a.Id == recuperacion).ToList()
            },
            Scores = new Dictionary<(Guid, Guid), decimal?>
            {
                [(student, apreciacion)] = 2.0m,
                [(student, examen)] = 2.0m,
                [(student, recuperacion)] = 4.2m
            }
        };
        var asignacion = new AprobadosReprobadosAsignacionRow
        {
            SubjectId = key.SubjectId,
            GroupId = key.GroupId,
            GradeLevelId = key.GradeLevelId
        };
        var conRecuperacion = AprobadosReportBulkLoader.CalcularEstadisticas(bulk, asignacion, new[] { "1T" }, null, 3.0m);
        Assert.Equal(1, conRecuperacion.Aprobados);
        Assert.Equal(0, conRecuperacion.Reprobados);

        bulk.Scores[(student, recuperacion)] = null;
        var sinRecuperacion = AprobadosReportBulkLoader.CalcularEstadisticas(bulk, asignacion, new[] { "1T" }, null, 3.0m);
        Assert.Equal(1, sinRecuperacion.Reprobados);

        bulk.ActividadesPorAsignacion[key] = new() { Row(justo, "examen final", "1T"), Row(alto, "examen final", "2T"), Row(bajo, "examen final", "3T") };
        bulk.Scores.Clear();
        bulk.Scores[(student, justo)] = 3.0m;
        bulk.Scores[(student, alto)] = 4.5m;
        bulk.Scores[(student, bajo)] = 2.9m;
        var unTrimestreBajo = AprobadosReportBulkLoader.CalcularEstadisticas(bulk, asignacion, new[] { "1T", "2T", "3T" }, null, 3.0m);
        Assert.Equal(1, unTrimestreBajo.Reprobados);

        bulk.Scores[(student, bajo)] = 3.0m;
        var todosEnElMinimo = AprobadosReportBulkLoader.CalcularEstadisticas(bulk, asignacion, new[] { "1T", "2T", "3T" }, null, 3.0m);
        Assert.Equal(1, todosEnElMinimo.Aprobados);

        bulk.ActividadesPorAsignacion[key] = new() { Row(cero, "examen final", "2T") };
        bulk.Scores.Clear();
        bulk.Scores[(student, cero)] = 0m;
        var notaCero = AprobadosReportBulkLoader.CalcularEstadisticas(bulk, asignacion, new[] { "2T" }, null, 3.0m);
        Assert.Equal(1, notaCero.Reprobados);

        bulk.Scores.Clear();
        var notaFaltante = AprobadosReportBulkLoader.CalcularEstadisticas(bulk, asignacion, new[] { "2T" }, null, 3.0m);
        Assert.Equal(1, notaFaltante.SinCalificaciones);
        Assert.Equal(0, notaFaltante.Reprobados);
    }

    private static ReportesActivityRow Row(Guid id, string type, string trimester) => new()
    {
        Id = id,
        Type = type,
        Trimester = trimester
    };

    private static async Task<object> TimeStages(SchoolDbContext ctx, CommandProbe probe, Guid schoolId, Guid teacherId)
    {
        probe.Clear();
        var watch = Stopwatch.StartNew();
        var rows = await ctx.SubjectAssignments.AsNoTracking()
            .Where(sa => sa.SchoolId == schoolId || sa.Group!.SchoolId == schoolId)
            .Select(sa => new AprobadosReprobadosAsignacionRow
            {
                SubjectId = sa.SubjectId,
                SubjectName = sa.Subject.Name,
                GroupId = sa.GroupId,
                GroupName = sa.Group.Name,
                GradeLevelId = sa.GradeLevelId,
                GradeLevelName = sa.GradeLevel.Name,
                GroupGrade = sa.Group.Grade
            })
            .ToListAsync();
        var asignaciones = rows
            .GroupBy(r => new { r.SubjectId, r.GroupId, r.GradeLevelId })
            .Select(g => g.First())
            .ToList();
        watch.Stop();
        var asignacionesMs = watch.Elapsed.TotalMilliseconds;
        var asignacionesSql = probe.SqlMilliseconds;

        probe.Clear();
        watch.Restart();
        var trimestres = await ctx.Trimesters.AsNoTracking()
            .Where(t => t.SchoolId == schoolId)
            .OrderBy(t => t.Order)
            .Select(t => t.Name)
            .ToListAsync();
        var trimesterIds = await ctx.Trimesters.AsNoTracking()
            .Where(t => t.SchoolId == schoolId && trimestres.Contains(t.Name))
            .Select(t => t.Id)
            .ToListAsync();
        watch.Stop();
        var trimestresMs = watch.Elapsed.TotalMilliseconds;

        probe.Clear();
        watch.Restart();
        var bulk = await AprobadosReportBulkLoader.LoadAsync(ctx, asignaciones, trimestres, trimesterIds, null);
        watch.Stop();
        var cargaMs = watch.Elapsed.TotalMilliseconds;
        var cargaSql = probe.SqlMilliseconds;
        var cargaCommands = probe.Commands.Count;

        probe.Clear();
        watch.Restart();
        var calculated = 0;
        foreach (var asignacion in asignaciones)
        {
            AprobadosReportBulkLoader.CalcularEstadisticas(bulk, asignacion, trimestres, null, 3.0m);
            calculated++;
        }
        watch.Stop();
        var calculoMs = watch.Elapsed.TotalMilliseconds;

        watch.Restart();
        var ordered = asignaciones
            .OrderBy(a => a.SubjectName)
            .ThenBy(a => a.GradeLevelName)
            .ThenBy(a => a.GroupName)
            .Select(a => $"{a.SubjectName}|{a.GradeLevelName}|{a.GroupName}")
            .ToList();
        watch.Stop();
        var armadoMs = watch.Elapsed.TotalMilliseconds;

        probe.Clear();
        watch.Restart();
        await AprobadosReportBulkLoader.LoadAsync(
            ctx,
            asignaciones.Where(a => a.SubjectId != Guid.Empty).Take(1).ToList(),
            trimestres,
            trimesterIds,
            teacherId);
        watch.Stop();
        var docenteCargaMs = watch.Elapsed.TotalMilliseconds;

        return new
        {
            asignaciones = asignaciones.Count,
            asignacionesMs = Math.Round(asignacionesMs, 2),
            asignacionesSqlMs = Math.Round(asignacionesSql, 2),
            trimestresMs = Math.Round(trimestresMs, 2),
            cargaMs = Math.Round(cargaMs, 2),
            cargaSqlMs = Math.Round(cargaSql, 2),
            materializacionMs = Math.Round(cargaMs - cargaSql, 2),
            cargaConsultas = cargaCommands,
            estudiantes = bulk.EstudiantesPorGrupo.Values.Sum(v => v.Count),
            actividades = bulk.ActividadesPorAsignacion.Values.Sum(v => v.Count),
            notas = bulk.Scores.Count,
            retirados = bulk.EstudiantesRetirados.Count,
            calculoMs = Math.Round(calculoMs, 2),
            calculadas = calculated,
            armadoMs = Math.Round(armadoMs, 2),
            filasOrdenadas = ordered.Count,
            docenteCargaMs = Math.Round(docenteCargaMs, 2)
        };
    }

    private static List<string> Lines(AprobadosReprobadosReportViewModel report)
    {
        var lines = report.Estadisticas
            .Select(e => string.Join("|", new[]
            {
                e.Materia ?? "",
                e.Grado,
                e.Grupo,
                e.TotalEstudiantes.ToString(CultureInfo.InvariantCulture),
                e.Aprobados.ToString(CultureInfo.InvariantCulture),
                e.Reprobados.ToString(CultureInfo.InvariantCulture),
                e.ReprobadosHastaLaFecha.ToString(CultureInfo.InvariantCulture),
                e.SinCalificaciones.ToString(CultureInfo.InvariantCulture),
                e.Retirados.ToString(CultureInfo.InvariantCulture),
                e.PorcentajeAprobados.ToString(CultureInfo.InvariantCulture),
                e.PorcentajeReprobados.ToString(CultureInfo.InvariantCulture)
            }))
            .ToList();
        var t = report.TotalesGenerales;
        lines.Add(string.Join("|", "TOTAL", t.TotalEstudiantes, t.TotalAprobados, t.TotalReprobados, t.TotalSinCalificaciones, t.TotalRetirados));
        return lines;
    }

    private static bool SameRow(GradoEstadisticaDto admin, GradoEstadisticaDto row) =>
        admin.Materia == row.Materia && admin.Grado == row.Grado && admin.Grupo == row.Grupo
        && admin.TotalEstudiantes == row.TotalEstudiantes && admin.Aprobados == row.Aprobados
        && admin.Reprobados == row.Reprobados && admin.SinCalificaciones == row.SinCalificaciones
        && admin.Retirados == row.Retirados;

    private static async Task<List<Hit>> Sample(int count, Func<Task<Hit>> action)
    {
        var hits = new List<Hit>(count);
        for (var i = 0; i < count; i++)
            hits.Add(await action());
        return hits;
    }

    private static object Pack(List<Hit> hits)
    {
        var wall = hits.Skip(1).Select(h => h.WallMs).ToList();
        var sql = hits.Skip(1).Select(h => h.SqlMs).ToList();
        var stats = Stats(wall);
        var sqlStats = Stats(sql);
        return new
        {
            runs = hits.Count,
            steady = wall.Count,
            warmupMs = Math.Round(hits[0].WallMs, 2),
            warmupSqlMs = Math.Round(hits[0].SqlMs, 2),
            commands = hits[^1].Commands,
            rows = hits[^1].Rows,
            wallMedian = stats.Median,
            wallP95 = stats.P95,
            sqlMedian = sqlStats.Median,
            sqlP95 = sqlStats.P95,
            wallSamples = wall.Select(v => Math.Round(v, 2)),
            sqlSamples = sql.Select(v => Math.Round(v, 2)),
            fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", hits[^1].Lines))))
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

    private sealed record Hit(double WallMs, double SqlMs, int Commands, int Rows, string Sql, List<string> Lines);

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

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            _started = Stopwatch.GetTimestamp();
            return ValueTask.FromResult(result);
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            Commands.Add((command.CommandText, Stopwatch.GetElapsedTime(_started).TotalMilliseconds));
            return ValueTask.FromResult(result);
        }
    }
}
