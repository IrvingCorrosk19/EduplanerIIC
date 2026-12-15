using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using PuppeteerSharp;
using PuppeteerSharp.Media;
using SchoolManager.Models;
using SchoolManager.Services.Implementations;
using SchoolManager.ViewModels;

namespace SchoolManager.Tests;

public class PostgresPhase4PdfEvidenceTests
{
    [Fact]
    public async Task Fase4_mide_el_pdf_de_carpetas_antes_de_cambiarlo()
    {
        var database = Environment.GetEnvironmentVariable("KRONO_FASE4_DB");
        if (string.IsNullOrWhiteSpace(database))
            return;

        var probe = new CommandProbe();
        await using var ctx = new SchoolDbContext(Options(ConnectionFor(database), probe));
        Assert.Equal(database, await Scalar(ctx, "SELECT current_database()"));

        var schoolId = await ctx.Schools.Select(s => s.Id).FirstAsync();
        var civica = await ctx.Subjects.AsNoTracking().FirstAsync(s => s.Name == "CÍVICA" && s.SchoolId == schoolId);
        var civicaSlot = await (
            from ta in ctx.TeacherAssignments.AsNoTracking()
            where ta.SubjectAssignment.SubjectId == civica.Id && ta.SubjectAssignment.SchoolId == schoolId
            select new Slot(ta.SubjectAssignment.GroupId, ta.SubjectAssignment.GradeLevelId, civica.Id, civica.Name))
            .FirstAsync();

        var widest = await ctx.StudentAssignments.AsNoTracking()
            .GroupBy(sa => new { sa.GroupId, sa.GradeId })
            .Select(g => new { g.Key.GroupId, g.Key.GradeId, N = g.Count() })
            .OrderByDescending(x => x.N)
            .FirstAsync();
        var wideSubject = await ctx.SubjectAssignments.AsNoTracking()
            .Where(s => s.GroupId == widest.GroupId && s.GradeLevelId == widest.GradeId)
            .Select(s => new { s.SubjectId, Name = s.Subject!.Name })
            .FirstAsync();
        var wideSlot = new Slot(widest.GroupId, widest.GradeId, wideSubject.SubjectId, wideSubject.Name);

        var host = new ContentRoot(FindRepoRoot());
        var aprobados = new AprobadosReprobadosService(ctx, NullLogger<AprobadosReprobadosService>.Instance, new NoHttp());
        var pdf = new InformeInstitucionalHtmlPdfService(new Microsoft.AspNetCore.Http.HttpContextAccessor(), NullLogger<InformeInstitucionalHtmlPdfService>.Instance);

        var civicaReport = await TimeReport(ctx, probe, host, aprobados, schoolId, civicaSlot);
        var wideReport = await TimeReport(ctx, probe, host, aprobados, schoolId, wideSlot);
        var civicaHtml = Html(civicaReport.Model);
        var wideHtml = Html(wideReport.Model);

        var label = Environment.GetEnvironmentVariable("KRONO_FASE4_LABEL");
        if (string.IsNullOrWhiteSpace(label))
            label = "antes";
        var civicaPdf = await Sample(6, () => TimePdf(pdf, civicaHtml));
        var widePdf = await Sample(4, () => TimePdf(pdf, wideHtml));
        var stages = label == "antes" ? await Sample(4, () => TimeStages(civicaHtml)) : new List<StageHit>();

        var folder = Path.Combine(FindRepoRoot(), "EVIDENCIAS_KRONOSCHOOL_OPTIMIZACION_PDF_CARPETAS_FASE4");
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(Path.Combine(folder, $"{label}-civica.pdf"), civicaPdf[0].Bytes);
        await File.WriteAllBytesAsync(Path.Combine(folder, $"{label}-amplio.pdf"), widePdf[0].Bytes);

        var payload = new
        {
            runId = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            database,
            referenceQaDownloadMs = 17800,
            note = "La referencia de 17.8 s es una sola descarga HTTP en el QA publicado. Estas muestras separan el armado local y el generador Puppeteer actual.",
            civica = Pack(civicaSlot, civicaReport, civicaPdf),
            amplio = Pack(wideSlot, wideReport, widePdf),
            stagesCivica = stages.Select(s => new
            {
                launchMs = Math.Round(s.LaunchMs, 2),
                setContentMs = Math.Round(s.ContentMs, 2),
                fontsAndDelayMs = Math.Round(s.WaitMs, 2),
                pdfMs = Math.Round(s.PdfMs, 2),
                bytes = s.Bytes
            })
        };
        await File.WriteAllTextAsync(Path.Combine(folder, $"medicion-{label}.json"), JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(civicaPdf[0].Bytes, 0, 4));
        Assert.True(civicaPdf[0].Pages >= 1);
    }

    private static object Pack(Slot slot, ReportHit report, List<PdfHit> pdf)
    {
        var steady = pdf.Skip(1).ToList();
        return new
        {
            subject = slot.SubjectName,
            groupId = slot.GroupId,
            gradeLevelId = slot.GradeLevelId,
            students = report.Students,
            commands = report.Commands,
            reportWallMs = Math.Round(report.WallMs, 2),
            sqlMs = Math.Round(report.SqlMs, 2),
            htmlChars = report.HtmlChars,
            firstPdfMs = Math.Round(pdf[0].Ms, 2),
            firstPages = pdf[0].Pages,
            firstBytes = pdf[0].Bytes.Length,
            runs = pdf.Count,
            steadyRuns = steady.Count,
            pdfMedian = Stats(steady.Select(x => x.Ms).ToList()).Median,
            pdfP95 = Stats(steady.Select(x => x.Ms).ToList()).P95,
            pages = pdf[^1].Pages,
            bytes = pdf[^1].Bytes.Length,
            samplesMs = pdf.Select(x => Math.Round(x.Ms, 2))
        };
    }

    private static async Task<ReportHit> TimeReport(
        SchoolDbContext ctx, CommandProbe probe, ContentRoot host, AprobadosReprobadosService aprobados, Guid schoolId, Slot slot)
    {
        probe.Clear();
        var service = new ReportesInstitucionalesService(ctx, aprobados, null!, host);
        var watch = Stopwatch.StartNew();
        var model = await service.ObtenerFormatoCarpetasReporteAsync(
            schoolId, "Media", slot.SubjectId, slot.GroupId, slot.GradeLevelId, null, "", "");
        watch.Stop();
        var html = Html(model);
        return new ReportHit(watch.Elapsed.TotalMilliseconds, probe.SqlMilliseconds, probe.Commands.Count, model.Filas.Count, html.Length, model);
    }

    private static async Task<PdfHit> TimePdf(InformeInstitucionalHtmlPdfService pdf, string html)
    {
        var watch = Stopwatch.StartNew();
        var bytes = await pdf.GenerarPdfDesdeHtmlAsync(html, landscape: false);
        watch.Stop();
        return new PdfHit(watch.Elapsed.TotalMilliseconds, bytes, CountPages(bytes));
    }

    private static async Task<StageHit> TimeStages(string html)
    {
        var executable = new[]
        {
            @"C:\Program Files\Google\Chrome\Application\chrome.exe",
            @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
        }.FirstOrDefault(File.Exists);

        var options = new LaunchOptions
        {
            Headless = true,
            Args = new[] { "--no-sandbox", "--disable-setuid-sandbox", "--disable-dev-shm-usage" }
        };
        if (!string.IsNullOrEmpty(executable))
            options.ExecutablePath = executable;

        var watch = Stopwatch.StartNew();
        await using var browser = await Puppeteer.LaunchAsync(options);
        var launch = watch.Elapsed.TotalMilliseconds;
        await using var page = await browser.NewPageAsync();
        watch.Restart();
        await page.SetContentAsync(html, new NavigationOptions
        {
            WaitUntil = new[] { WaitUntilNavigation.Networkidle0 },
            Timeout = 90_000
        });
        var content = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        await page.EvaluateExpressionAsync("document.fonts.ready");
        await Task.Delay(300);
        var wait = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        var bytes = await page.PdfDataAsync(new PdfOptions
        {
            Landscape = false,
            PrintBackground = true,
            PreferCSSPageSize = true,
            Width = "8.5in",
            Height = "14in",
            MarginOptions = new MarginOptions { Top = "6mm", Bottom = "6mm", Left = "5mm", Right = "5mm" }
        });
        return new StageHit(launch, content, wait, watch.Elapsed.TotalMilliseconds, bytes.Length);
    }

    private static string Html(FormatoCarpetasReportViewModel model)
    {
        var rows = string.Join("", model.Filas.Select(f =>
            $"<tr><td>{f.Numero}</td><td>{f.Nombre}</td><td>{FormatoCarpetasFilaViewModel.FormatearNota(f.NotaTrim1)}</td><td>{FormatoCarpetasFilaViewModel.FormatearNota(f.NotaTrim2)}</td><td>{FormatoCarpetasFilaViewModel.FormatearNota(f.NotaTrim3)}</td><td>{FormatoCarpetasFilaViewModel.FormatearNota(f.PromedioFinal)}</td><td>{f.AusenciasT1}</td><td>{f.TardanzasT1}</td><td>{f.AusenciasT2}</td><td>{f.TardanzasT2}</td><td>{f.AusenciasT3}</td><td>{f.TardanzasT3}</td><td>{f.TotalAusencias}</td><td>{f.TotalTardanzas}</td></tr>"));
        return "<!DOCTYPE html><html><head><meta charset=\"utf-8\" />"
            + "<link rel=\"stylesheet\" href=\"/css/reporte-institucional-base.css\" />"
            + "<link rel=\"stylesheet\" href=\"/css/reporte-formato-carpetas.css\" />"
            + "<link rel=\"stylesheet\" href=\"/css/reporte-pagina-legal.css\" />"
            + "</head><body class=\"reporte-carpetas reporte-pagina-legal\"><div id=\"printArea\">"
            + $"<h1>{model.InstitutoNombre}</h1><p>{model.MateriaNombre} {model.GrupoEtiqueta}</p><table>{rows}</table></div></body></html>";
    }

    private static int CountPages(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        return Regex.Matches(text, @"/Type\s*/Page(?!s)").Count;
    }

    private static async Task<List<T>> Sample<T>(int count, Func<Task<T>> action)
    {
        var hits = new List<T>();
        for (var i = 0; i < count; i++)
            hits.Add(await action());
        return hits;
    }

    private static (double Median, double P95) Stats(IReadOnlyList<double> values)
    {
        var ordered = values.OrderBy(v => v).ToArray();
        if (ordered.Length == 0) return (0, 0);
        return (Math.Round(Percentile(ordered, 0.50), 2), Math.Round(Percentile(ordered, 0.95), 2));
    }

    private static double Percentile(double[] ordered, double p)
    {
        var index = p * (ordered.Length - 1);
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);
        if (lower == upper) return ordered[lower];
        return ordered[lower] + (ordered[upper] - ordered[lower]) * (index - lower);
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

    private sealed record Slot(Guid GroupId, Guid GradeLevelId, Guid SubjectId, string SubjectName);
    private sealed record ReportHit(double WallMs, double SqlMs, int Commands, int Students, int HtmlChars, FormatoCarpetasReportViewModel Model);
    private sealed record PdfHit(double Ms, byte[] Bytes, int Pages);
    private sealed record StageHit(double LaunchMs, double ContentMs, double WaitMs, double PdfMs, int Bytes);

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
        public List<string> Commands { get; } = new();
        public double SqlMilliseconds { get; private set; }
        public void Clear() { Commands.Clear(); SqlMilliseconds = 0; }

        public override ValueTask<InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(
            System.Data.Common.DbCommand command, CommandEventData eventData, InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken = default)
        {
            _started = Stopwatch.GetTimestamp();
            return ValueTask.FromResult(result);
        }

        public override ValueTask<System.Data.Common.DbDataReader> ReaderExecutedAsync(
            System.Data.Common.DbCommand command, CommandExecutedEventData eventData, System.Data.Common.DbDataReader result, CancellationToken cancellationToken = default)
        {
            SqlMilliseconds += Stopwatch.GetElapsedTime(_started).TotalMilliseconds;
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
