using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;
using SchoolManager.ViewModels;

using System.Text.RegularExpressions;

namespace SchoolManager.Services.Implementations
{
    public class AprobadosReprobadosService : IAprobadosReprobadosService
    {
        private readonly SchoolDbContext _context;
        private readonly ILogger<AprobadosReprobadosService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;
        private const decimal NotaMinimaAprobacion = 3.0m;

        public AprobadosReprobadosService(
            SchoolDbContext context,
            ILogger<AprobadosReprobadosService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<AprobadosReprobadosReportViewModel> GenerarReporteAsync(
            Guid schoolId,
            string trimestre,
            string nivelEducativo,
            Guid materiaId,
            Guid groupId,
            Guid gradeLevelId,
            Guid? teacherScopeId = null)
        {
            if (string.IsNullOrWhiteSpace(nivelEducativo))
                throw new ArgumentException("Debe seleccionar un nivel (grado).");

            var todasMaterias = AprobadosReprobadosFiltroValores.EsTodos(materiaId);
            var todosGrupos = AprobadosReprobadosFiltroValores.EsTodos(groupId);
            var todosTrimestres = AprobadosReprobadosFiltroValores.EsTodos(trimestre);
            var todosNiveles = AprobadosReprobadosFiltroValores.EsTodos(nivelEducativo);

            var asignaciones = await ResolverAsignacionesFiltroAsync(
                schoolId, nivelEducativo, materiaId, groupId, gradeLevelId, teacherScopeId);

            if (asignaciones.Count == 0)
                throw new UnauthorizedAccessException("No hay asignaciones disponibles para los filtros seleccionados.");

            var school = await _context.Schools.FindAsync(schoolId)
                ?? throw new Exception("Escuela no encontrada");

            var trimestresNombres = todosTrimestres
                ? await ObtenerTrimestresDisponiblesAsync(schoolId)
                : new List<string> { trimestre };

            if (trimestresNombres.Count == 0)
                throw new Exception("No hay trimestres configurados para esta escuela.");

            var trimesterIds = await _context.Trimesters
                .AsNoTracking()
                .Where(t => t.SchoolId == schoolId && trimestresNombres.Contains(t.Name))
                .Select(t => t.Id)
                .ToListAsync();

            var bulk = await AprobadosReportBulkLoader.LoadAsync(
                _context, asignaciones, trimestresNombres, trimesterIds, teacherScopeId);

            var estadisticas = new List<GradoEstadisticaDto>();
            var mostrarMateria = todasMaterias || asignaciones.Select(a => a.SubjectId).Distinct().Count() > 1;

            foreach (var asignacion in asignaciones.OrderBy(a => a.SubjectName).ThenBy(a => OrdenGrado(a.GradeLevelName, a.GroupGrade)).ThenBy(a => a.GroupName))
            {
                var gradoDisplay = FormatearNombreGrado(asignacion.GradeLevelName, null);
                var grupoDisplay = FormatearEtiquetaGrupo(asignacion);

                var stats = AprobadosReportBulkLoader.CalcularEstadisticas(
                    bulk, asignacion, trimestresNombres, teacherScopeId, NotaMinimaAprobacion);

                estadisticas.Add(new GradoEstadisticaDto
                {
                    Materia = mostrarMateria ? asignacion.SubjectName : null,
                    Grado = gradoDisplay,
                    Grupo = grupoDisplay,
                    TotalEstudiantes = stats.Total,
                    Aprobados = stats.Aprobados,
                    PorcentajeAprobados = stats.PorcentajeAprobados,
                    Reprobados = stats.Reprobados,
                    PorcentajeReprobados = stats.PorcentajeReprobados,
                    ReprobadosHastaLaFecha = stats.ReprobadosHastaLaFecha,
                    PorcentajeReprobadosHastaLaFecha = stats.PorcentajeReprobadosHastaLaFecha,
                    SinCalificaciones = stats.SinCalificaciones,
                    PorcentajeSinCalificaciones = stats.PorcentajeSinCalificaciones,
                    Retirados = stats.Retirados,
                    PorcentajeRetirados = stats.PorcentajeRetirados
                });
            }

            var etiquetaTrimestre = todosTrimestres
                ? "Todos los trimestres"
                : trimestre;
            var etiquetaNivel = todosNiveles
                ? (teacherScopeId.HasValue ? "Todos mis niveles" : "Todos los niveles")
                : ResolverEtiquetaGrado(nivelEducativo, asignaciones);
            var etiquetaFiltro = ConstruirEtiquetaFiltro(
                etiquetaTrimestre, etiquetaNivel, todasMaterias, todosGrupos, asignaciones, teacherScopeId);

            return new AprobadosReprobadosReportViewModel
            {
                InstitutoNombre = school.Name,
                LogoUrl = school.LogoUrl ?? "",
                ProfesorCoordinador = "",
                Trimestre = etiquetaTrimestre,
                AnoLectivo = DateTime.UtcNow.Year.ToString(),
                NivelEducativo = etiquetaFiltro,
                FechaGeneracion = DateTime.UtcNow,
                Estadisticas = estadisticas,
                TotalesGenerales = CalcularTotalesGenerales(estadisticas),
                TrimestresDisponibles = await ObtenerTrimestresDisponiblesAsync(schoolId),
                MostrarColumnaMateria = mostrarMateria,
                EsConsolidado = todasMaterias && todosGrupos && todosNiveles,
                CantidadAsignaciones = asignaciones.Count
            };
        }

        public async Task<List<string>> ObtenerTrimestresDisponiblesAsync(Guid schoolId)
        {
            return await _context.Trimesters
                .Where(t => t.SchoolId == schoolId)
                .OrderBy(t => t.Order)
                .Select(t => t.Name)
                .ToListAsync();
        }

        public async Task<List<AprobadosReprobadosNivelFiltroDto>> ObtenerNivelesFiltroAsync(Guid schoolId, Guid? teacherScopeId = null)
        {
            var rows = await CargarAsignacionesAsync(schoolId, teacherScopeId);
            return rows
                .GroupBy(r => r.GradeLevelId)
                .Select(g =>
                {
                    var first = g.First();
                    return new AprobadosReprobadosNivelFiltroDto
                    {
                        Id = first.GradeLevelId,
                        Nombre = FormatearNombreGrado(first.GradeLevelName, null),
                        Orden = OrdenGrado(first.GradeLevelName, first.GroupGrade)
                    };
                })
                .OrderBy(n => n.Orden)
                .ThenBy(n => n.Nombre, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public async Task<List<(Guid Id, string Nombre)>> ObtenerMateriasFiltroAsync(
            Guid schoolId, string? nivelEducativo = null, Guid? teacherScopeId = null)
        {
            var rows = FiltrarPorGrado(await CargarAsignacionesAsync(schoolId, teacherScopeId), nivelEducativo);
            return rows
                .GroupBy(r => r.SubjectId)
                .Select(g => (g.Key, g.First().SubjectName))
                .OrderBy(x => x.Item2)
                .ToList();
        }

        public async Task<List<AprobadosReprobadosGrupoFiltroDto>> ObtenerGruposFiltroAsync(
            Guid schoolId, Guid materiaId, string? nivelEducativo = null, Guid? teacherScopeId = null)
        {
            var rows = FiltrarPorGrado(await CargarAsignacionesAsync(schoolId, teacherScopeId), nivelEducativo);
            var todasMaterias = AprobadosReprobadosFiltroValores.EsTodos(materiaId);

            var filtered = todasMaterias
                ? rows
                : rows.Where(r => r.SubjectId == materiaId);

            return filtered
                .GroupBy(r => new { r.SubjectId, r.GroupId, r.GradeLevelId })
                .Select(g =>
                {
                    var first = g.First();
                    var etiquetaGrupo = FormatearEtiquetaGrupo(first);
                    var nombre = todasMaterias
                        ? $"{first.SubjectName} — {etiquetaGrupo}"
                        : etiquetaGrupo;
                    return new AprobadosReprobadosGrupoFiltroDto
                    {
                        SubjectId = todasMaterias ? first.SubjectId : null,
                        GroupId = first.GroupId,
                        GradeLevelId = first.GradeLevelId,
                        Nombre = nombre,
                        GradoGrupo = FormatearNombreGrado(first.GradeLevelName, null)
                    };
                })
                .OrderBy(g => g.Nombre)
                .ToList();
        }

        public async Task<List<AprobadosReprobadosComboFiltroDto>> ObtenerAsignacionesComboAsync(
            Guid schoolId, Guid? teacherScopeId = null)
        {
            var rows = await CargarAsignacionesAsync(schoolId, teacherScopeId);
            return rows
                .GroupBy(r => new { r.SubjectId, r.GroupId, r.GradeLevelId })
                .Select(g => g.First())
                .OrderBy(r => r.SubjectName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => OrdenGrado(r.GradeLevelName, r.GroupGrade))
                .ThenBy(r => r.GroupName, StringComparer.OrdinalIgnoreCase)
                .Select(r => new AprobadosReprobadosComboFiltroDto
                {
                    Value = $"{r.SubjectId}|{r.GroupId}|{r.GradeLevelId}",
                    Text = $"{r.SubjectName} - {r.GradeLevelName} {r.GroupName}"
                })
                .ToList();
        }

        private async Task<List<AprobadosReprobadosAsignacionRow>> ResolverAsignacionesFiltroAsync(
            Guid schoolId,
            string nivelEducativo,
            Guid materiaId,
            Guid groupId,
            Guid gradeLevelId,
            Guid? teacherScopeId)
        {
            var rows = FiltrarPorGrado(await CargarAsignacionesAsync(schoolId, teacherScopeId), nivelEducativo);
            IEnumerable<AprobadosReprobadosAsignacionRow> query = rows;

            if (!AprobadosReprobadosFiltroValores.EsTodos(materiaId))
                query = query.Where(r => r.SubjectId == materiaId);

            if (!AprobadosReprobadosFiltroValores.EsTodos(groupId))
            {
                query = query.Where(r => r.GroupId == groupId && r.GradeLevelId == gradeLevelId);
                var lista = query.ToList();
                if (lista.Count == 0)
                    throw new UnauthorizedAccessException("La combinación materia/grupo no está disponible para este usuario.");
                return lista
                    .GroupBy(r => new { r.SubjectId, r.GroupId, r.GradeLevelId })
                    .Select(g => g.First())
                    .ToList();
            }

            return query
                .GroupBy(r => new { r.SubjectId, r.GroupId, r.GradeLevelId })
                .Select(g => g.First())
                .ToList();
        }

        private static string ConstruirEtiquetaFiltro(
            string trimestreEtiqueta,
            string nivelEtiqueta,
            bool todasMaterias,
            bool todosGrupos,
            List<AprobadosReprobadosAsignacionRow> asignaciones,
            Guid? teacherScopeId)
        {
            if (asignaciones.Count == 1)
            {
                var a = asignaciones[0];
                return $"{nivelEtiqueta} · {a.SubjectName} — {FormatearEtiquetaGrupo(a)}";
            }

            var partes = new List<string> { trimestreEtiqueta, nivelEtiqueta };
            if (todasMaterias)
                partes.Add(teacherScopeId.HasValue ? "Todas mis materias" : "Todas las materias");
            else
                partes.Add(asignaciones[0].SubjectName);

            if (todosGrupos)
                partes.Add(teacherScopeId.HasValue ? "Todos mis grupos" : "Todos los grupos");
            else if (asignaciones.Count == 1)
                partes.Add(FormatearEtiquetaGrupo(asignaciones[0]));

            return string.Join(" · ", partes);
        }

        private static List<AprobadosReprobadosAsignacionRow> FiltrarPorGrado(
            List<AprobadosReprobadosAsignacionRow> rows,
            string? nivelGradeLevelId)
        {
            if (AprobadosReprobadosFiltroValores.EsTodos(nivelGradeLevelId))
                return rows;

            if (!Guid.TryParse(nivelGradeLevelId, out var gradeLevelId))
                return new List<AprobadosReprobadosAsignacionRow>();

            return rows.Where(r => r.GradeLevelId == gradeLevelId).ToList();
        }

        private static string FormatearNombreGrado(string? gradeLevelName, string? groupGrade)
        {
            // Priorizar grade_levels (nivel de la asignación), no groups.grade que puede no coincidir
            var numero = ExtractGradeNumber(gradeLevelName);
            if (numero.HasValue)
                return $"{numero}°";

            if (!string.IsNullOrWhiteSpace(groupGrade))
                return groupGrade.Trim();

            return string.IsNullOrWhiteSpace(gradeLevelName) ? "Grado" : gradeLevelName.Trim();
        }

        /// <summary>
        /// Etiqueta de grupo alineada al filtro y TeacherGradebook: 7-A, 7-A2, etc.
        /// </summary>
        private static string FormatearEtiquetaGrupo(AprobadosReprobadosAsignacionRow a)
        {
            var nombre = (a.GroupName ?? "").Trim();
            if (string.IsNullOrEmpty(nombre))
                return "-";

            if (nombre.Contains('-', StringComparison.Ordinal))
                return nombre;

            var gradoCorto = FormatearNombreGrado(a.GradeLevelName, null).Replace("°", "", StringComparison.Ordinal).Trim();
            if (string.IsNullOrEmpty(gradoCorto))
                return nombre;

            return $"{gradoCorto}-{nombre}";
        }

        private static int OrdenGrado(string? gradeLevelName, string? groupGrade) =>
            ExtractGradeNumber(gradeLevelName) ?? ExtractGradeNumber(groupGrade) ?? 999;

        private static string ResolverEtiquetaGrado(
            string nivelGradeLevelId,
            List<AprobadosReprobadosAsignacionRow> asignaciones)
        {
            if (Guid.TryParse(nivelGradeLevelId, out var gradeLevelId))
            {
                var row = asignaciones.FirstOrDefault(r => r.GradeLevelId == gradeLevelId);
                if (row != null)
                    return FormatearNombreGrado(row.GradeLevelName, null);
            }

            return nivelGradeLevelId;
        }

        private static int? ExtractGradeNumber(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;
            var match = Regex.Match(name, @"(\d+)");
            return match.Success && int.TryParse(match.Value, out var n) ? n : null;
        }

        /// <summary>
        /// Misma fuente que TeacherGradebook/Index: teacher_assignments → subject_assignments.
        /// Admin/director: todas las asignaciones de la escuela.
        /// </summary>
        private async Task<List<AprobadosReprobadosAsignacionRow>> CargarAsignacionesAsync(Guid schoolId, Guid? teacherScopeId)
        {
            if (teacherScopeId.HasValue)
            {
                return await _context.TeacherAssignments
                    .Where(ta => ta.TeacherId == teacherScopeId.Value)
                    .Select(ta => new AprobadosReprobadosAsignacionRow
                    {
                        SubjectId = ta.SubjectAssignment.SubjectId,
                        SubjectName = ta.SubjectAssignment.Subject!.Name,
                        GroupId = ta.SubjectAssignment.GroupId,
                        GroupName = ta.SubjectAssignment.Group!.Name,
                        GradeLevelId = ta.SubjectAssignment.GradeLevelId,
                        GradeLevelName = ta.SubjectAssignment.GradeLevel!.Name,
                        GroupGrade = ta.SubjectAssignment.Group.Grade
                    })
                    .ToListAsync();
            }

            var rows = await _context.SubjectAssignments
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

            return rows
                .GroupBy(r => new { r.SubjectId, r.GroupId, r.GradeLevelId })
                .Select(g => g.First())
                .ToList();
        }

        private async Task<(int Total, int Aprobados, decimal PorcentajeAprobados,
            int Reprobados, decimal PorcentajeReprobados,
            int ReprobadosHastaLaFecha, decimal PorcentajeReprobadosHastaLaFecha,
            int SinCalificaciones, decimal PorcentajeSinCalificaciones,
            int Retirados, decimal PorcentajeRetirados)>
            CalcularEstadisticasGrupoAsync(
                Guid grupoId,
                Guid gradeLevelId,
                IReadOnlyList<string> trimestresNombres,
                IReadOnlyList<Guid> trimesterIds,
                Guid materiaId,
                Guid? teacherScopeId = null)
        {
            var groupSchoolId = await _context.Groups.AsNoTracking()
                .Where(g => g.Id == grupoId)
                .Select(g => g.SchoolId)
                .FirstOrDefaultAsync();
            Guid? yearId = null;
            if (groupSchoolId.HasValue)
            {
                yearId = await _context.AcademicYears.AsNoTracking()
                    .Where(y => y.SchoolId == groupSchoolId && y.IsActive && y.ClosedAt == null)
                    .OrderByDescending(y => y.StartDate)
                    .Select(y => (Guid?)y.Id)
                    .FirstOrDefaultAsync();
            }

            var estudiantesDelGrupo = await _context.StudentAssignments
                .ActiveInYear(yearId)
                .Where(sa => sa.GroupId == grupoId && sa.GradeId == gradeLevelId)
                .Select(sa => sa.StudentId)
                .Distinct()
                .ToListAsync();

            var total = estudiantesDelGrupo.Count;
            if (total == 0)
                return (0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

            if (teacherScopeId.HasValue)
            {
                var puedeMateria = await _context.TeacherAssignments.AnyAsync(ta =>
                    ta.TeacherId == teacherScopeId.Value &&
                    ta.SubjectAssignment.GroupId == grupoId &&
                    ta.SubjectAssignment.GradeLevelId == gradeLevelId &&
                    ta.SubjectAssignment.SubjectId == materiaId);
                if (!puedeMateria)
                    return (total, 0, 0, 0, 0, 0, 0, total, 100m, 0, 0);
            }

            var teacherIdActividades = teacherScopeId
                ?? await ResolverTeacherIdAsignacionAsync(grupoId, gradeLevelId, materiaId);

            var actividadesQuery = _context.Activities
                .AsNoTracking()
                .Where(a => a.SubjectId == materiaId &&
                            a.GroupId == grupoId &&
                            a.GradeLevelId == gradeLevelId &&
                            (trimestresNombres.Contains(a.Trimester!) ||
                             (a.TrimesterId.HasValue && trimesterIds.Contains(a.TrimesterId.Value))));

            if (teacherIdActividades.HasValue)
                actividadesQuery = actividadesQuery.Where(a => a.TeacherId == teacherIdActividades.Value);

            var actividades = await actividadesQuery.ToListAsync();
            var activityIds = actividades.Select(a => a.Id).ToList();

            var scoresPorEstudiante = activityIds.Count == 0
                ? new Dictionary<Guid, List<StudentActivityScore>>()
                : (await _context.StudentActivityScores
                    .AsNoTracking()
                    .Where(s => estudiantesDelGrupo.Contains(s.StudentId) && activityIds.Contains(s.ActivityId))
                    .ToListAsync())
                    .GroupBy(s => s.StudentId)
                    .ToDictionary(g => g.Key, g => g.ToList());

            var usuariosConStatus = await _context.Users
                .Where(u => estudiantesDelGrupo.Contains(u.Id))
                .Select(u => new { u.Id, u.Status })
                .ToListAsync();

            var setRetirados = usuariosConStatus
                .Where(u => string.Equals(u.Status, "inactive", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(u.Status, "retirado", StringComparison.OrdinalIgnoreCase))
                .Select(u => u.Id)
                .ToHashSet();

            int aprobados = 0, reprobados = 0, reprobadosHastaLaFecha = 0, sinCalificaciones = 0, retirados = 0;

            foreach (var estudianteId in estudiantesDelGrupo)
            {
                if (setRetirados.Contains(estudianteId))
                {
                    retirados++;
                    continue;
                }

                var scoreRows = scoresPorEstudiante.GetValueOrDefault(estudianteId) ?? new List<StudentActivityScore>();
                var scoreDict = scoreRows.ToDictionary(s => s.ActivityId, s => s.Score);

                var notasFinales = new List<decimal>();
                foreach (var trimestre in trimestresNombres)
                {
                    var actsTrimestre = actividades
                        .Where(a => string.Equals(a.Trimester, trimestre, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    if (actsTrimestre.Count == 0)
                        continue;

                    var notaFinal = GradebookFinalGradeCalculator.CalcularNotaFinal(actsTrimestre, scoreDict);
                    if (notaFinal.HasValue)
                        notasFinales.Add(notaFinal.Value);
                }

                if (notasFinales.Count == 0)
                {
                    sinCalificaciones++;
                    continue;
                }

                if (notasFinales.Any(n => n < NotaMinimaAprobacion))
                {
                    reprobadosHastaLaFecha++;
                    reprobados++;
                }
                else
                {
                    aprobados++;
                }
            }

            return (
                total,
                aprobados,
                total > 0 ? aprobados * 100m / total : 0,
                reprobados,
                total > 0 ? reprobados * 100m / total : 0,
                reprobadosHastaLaFecha,
                total > 0 ? reprobadosHastaLaFecha * 100m / total : 0,
                sinCalificaciones,
                total > 0 ? sinCalificaciones * 100m / total : 0,
                retirados,
                total > 0 ? retirados * 100m / total : 0);
        }

        private async Task<Guid?> ResolverTeacherIdAsignacionAsync(Guid groupId, Guid gradeLevelId, Guid subjectId)
        {
            var teacherId = await _context.TeacherAssignments
                .Where(ta =>
                    ta.SubjectAssignment.GroupId == groupId &&
                    ta.SubjectAssignment.GradeLevelId == gradeLevelId &&
                    ta.SubjectAssignment.SubjectId == subjectId)
                .Select(ta => (Guid?)ta.TeacherId)
                .FirstOrDefaultAsync();

            return teacherId == Guid.Empty ? null : teacherId;
        }

        private static TotalesGeneralesDto CalcularTotalesGenerales(List<GradoEstadisticaDto> estadisticas)
        {
            var total = estadisticas.Sum(e => e.TotalEstudiantes);
            var aprobados = estadisticas.Sum(e => e.Aprobados);
            var reprobados = estadisticas.Sum(e => e.Reprobados);
            var reprobadosHastaLaFecha = estadisticas.Sum(e => e.ReprobadosHastaLaFecha);
            var sinCalificaciones = estadisticas.Sum(e => e.SinCalificaciones);
            var retirados = estadisticas.Sum(e => e.Retirados);

            return new TotalesGeneralesDto
            {
                TotalEstudiantes = total,
                TotalAprobados = aprobados,
                PorcentajeAprobados = total > 0 ? Math.Round(aprobados * 100m / total, 2) : 0,
                TotalReprobados = reprobados,
                PorcentajeReprobados = total > 0 ? Math.Round(reprobados * 100m / total, 2) : 0,
                TotalReprobadosHastaLaFecha = reprobadosHastaLaFecha,
                PorcentajeReprobadosHastaLaFecha = total > 0 ? Math.Round(reprobadosHastaLaFecha * 100m / total, 2) : 0,
                TotalSinCalificaciones = sinCalificaciones,
                PorcentajeSinCalificaciones = total > 0 ? Math.Round(sinCalificaciones * 100m / total, 2) : 0,
                TotalRetirados = retirados,
                PorcentajeRetirados = total > 0 ? Math.Round(retirados * 100m / total, 2) : 0
            };
        }

        #region PDF institucional – solo capa visual (read-only, sin lógica de negocio)

        private const string PdfColorInstitutional = "#1f4e79";
        private const string PdfColorTotalRow = "#1a3a52";
        private const string PdfColorAprobacionFuerte = "#153a5e";
        private const string PdfColorAprobados = "#2e7d32";
        private const string PdfColorReprobados = "#c62828";
        private const float PdfMarginCm = 1.5f;
        private const float PdfLogoHeightPt = 60f;
        private const float PdfHeaderLinePt = 2f;

        public async Task<byte[]> ExportarAPdfAsync(AprobadosReprobadosReportViewModel reporte, byte[]? logoBytes = null)
        {
            QuestPDF.Settings.License = LicenseType.Community;
            if (logoBytes == null)
                logoBytes = await TryDownloadLogoAsync(reporte.LogoUrl);
            if (logoBytes != null && !IsValidImageBytes(logoBytes))
                logoBytes = null;

            var doc = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(reporte.EsConsolidado ? PageSizes.A4.Landscape() : PageSizes.A4);
                    page.Margin(PdfMarginCm, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial"));
                    page.Header().Element(c => BuildHeader(c, reporte, logoBytes));
                    page.Content().Layers(layers =>
                    {
                        layers.Layer().AlignCenter().AlignMiddle().Text(reporte.InstitutoNombre).FontSize(72).FontColor(Colors.Grey.Lighten2);
                        layers.PrimaryLayer().Element(c => BuildContent(c, reporte));
                    });
                    page.Footer().Element(c => BuildFooter(c, reporte));
                });
            });
            return doc.GeneratePdf();
        }

        private async Task<byte[]?> TryDownloadLogoAsync(string? logoUrl)
        {
            if (string.IsNullOrWhiteSpace(logoUrl) ||
                (!logoUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                 !logoUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                return null;
            try { return await _httpClientFactory.CreateClient().GetByteArrayAsync(logoUrl); }
            catch { return null; }
        }

        private static bool IsValidImageBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 4) return false;
            if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return true;
            if (bytes[0] == 0xFF && bytes[1] == 0xD8) return true;
            if (bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46) return true;
            return false;
        }

        private static void BuildHeader(IContainer container, AprobadosReprobadosReportViewModel reporte, byte[]? logoBytes)
        {
            container.Column(col =>
            {
                col.Item().PaddingTop(4).PaddingBottom(14).Row(r =>
                {
                    if (logoBytes != null)
                        r.ConstantItem(PdfLogoHeightPt).Height(PdfLogoHeightPt).Image(logoBytes);
                    r.RelativeItem().PaddingLeft(logoBytes != null ? 12 : 0).AlignLeft().AlignMiddle().Column(c =>
                    {
                        c.Item().PaddingBottom(6).Text(reporte.InstitutoNombre).FontSize(22).Bold().FontColor(PdfColorInstitutional);
                        c.Item().Text("Cuadro de Aprobados y Reprobados por Grado").FontSize(13).FontColor(Colors.Grey.Darken2);
                    });
                });
                col.Item().LineHorizontal(PdfHeaderLinePt).LineColor(PdfColorInstitutional);
                col.Item().PaddingBottom(12);
            });
        }

        private static void BuildInfoBlock(IContainer container, AprobadosReprobadosReportViewModel reporte)
        {
            container.PaddingBottom(12).Background(Colors.Grey.Lighten4).Padding(10).Row(r =>
            {
                r.RelativeItem().Column(c => { c.Item().Text("Coordinador").FontSize(7).FontColor(Colors.Grey.Darken1); c.Item().Text(reporte.ProfesorCoordinador).FontSize(9).Bold(); });
                r.RelativeItem().Column(c => { c.Item().Text("Trimestre").FontSize(7).FontColor(Colors.Grey.Darken1); c.Item().Text(reporte.Trimestre).FontSize(9); });
                r.RelativeItem().Column(c => { c.Item().Text("Año lectivo").FontSize(7).FontColor(Colors.Grey.Darken1); c.Item().Text(reporte.AnoLectivo).FontSize(9); });
                r.RelativeItem().Column(c => { c.Item().Text("Asignación").FontSize(7).FontColor(Colors.Grey.Darken1); c.Item().Text(reporte.NivelEducativo).FontSize(9); });
                r.RelativeItem().Column(c => { c.Item().Text("Fecha de generación").FontSize(7).FontColor(Colors.Grey.Darken1); c.Item().Text(reporte.FechaGeneracion.ToString("dd/MM/yyyy HH:mm")).FontSize(9); });
            });
        }

        private static void BuildSummary(IContainer container, TotalesGeneralesDto totales)
        {
            var pctGeneral = totales.TotalEstudiantes > 0 ? Math.Round(totales.TotalAprobados * 100m / totales.TotalEstudiantes, 2) : 0m;
            container.PaddingBottom(16).Row(r =>
            {
                r.RelativeItem(2.2f).Background(Colors.White).Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(14).AlignCenter().Column(c =>
                {
                    c.Item().Text("Total estudiantes").FontSize(9).FontColor(Colors.Grey.Darken2);
                    c.Item().PaddingTop(6).Text(totales.TotalEstudiantes.ToString()).FontSize(30).Bold().FontColor(PdfColorInstitutional);
                });
                r.ConstantItem(10);
                r.RelativeItem().Background(Colors.White).Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(12).AlignCenter().Column(c =>
                {
                    c.Item().Text("Aprobados").FontSize(8).FontColor(Colors.Grey.Darken2);
                    c.Item().PaddingTop(4).Text(totales.TotalAprobados.ToString()).FontSize(28).Bold().FontColor(PdfColorAprobados);
                });
                r.ConstantItem(10);
                r.RelativeItem().Background(Colors.White).Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(12).AlignCenter().Column(c =>
                {
                    c.Item().Text("Reprobados").FontSize(8).FontColor(Colors.Grey.Darken2);
                    c.Item().PaddingTop(4).Text(totales.TotalReprobados.ToString()).FontSize(28).Bold().FontColor(PdfColorReprobados);
                });
                r.ConstantItem(10);
                r.RelativeItem(1.4f).Background(PdfColorAprobacionFuerte).Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(14).AlignCenter().Column(c =>
                {
                    c.Item().Text("% Aprobación general").FontSize(9).FontColor(Colors.White);
                    c.Item().PaddingTop(6).Text($"{pctGeneral:F1}%").FontSize(30).Bold().FontColor(Colors.White);
                });
            });
        }

        private static void BuildMainTable(
            IContainer container,
            List<GradoEstadisticaDto> stats,
            TotalesGeneralesDto totales,
            bool mostrarMateria)
        {
            container.Table(table =>
            {
                table.ColumnsDefinition(def =>
                {
                    if (mostrarMateria) def.RelativeColumn(1.1f);
                    def.RelativeColumn(0.7f);
                    def.RelativeColumn(0.7f);
                    def.RelativeColumn(0.7f);
                    def.RelativeColumn(0.7f);
                    def.RelativeColumn(0.7f);
                    def.RelativeColumn(0.8f);
                    def.RelativeColumn(0.7f);
                    def.RelativeColumn(0.7f);
                });
                table.Header(header =>
                {
                    if (mostrarMateria)
                        header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignLeft().Text("Materia").FontSize(8).Bold().FontColor(Colors.White);
                    header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignLeft().Text("Nivel").FontSize(8).Bold().FontColor(Colors.White);
                    header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignLeft().Text("Grupo").FontSize(8).Bold().FontColor(Colors.White);
                    header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text("Total").FontSize(8).Bold().FontColor(Colors.White);
                    header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text("Aprob.").FontSize(8).Bold().FontColor(Colors.White);
                    header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text("Reprob.").FontSize(8).Bold().FontColor(Colors.White);
                    header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text("Rep.hasta").FontSize(8).Bold().FontColor(Colors.White);
                    header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text("Sin Cal.").FontSize(8).Bold().FontColor(Colors.White);
                    header.Cell().Background(PdfColorInstitutional).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text("Retir.").FontSize(8).Bold().FontColor(Colors.White);
                });
                foreach (var e in stats)
                {
                    if (mostrarMateria)
                        table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignLeft().Text(e.Materia ?? "").FontSize(8);
                    table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignLeft().Text(e.Grado).FontSize(8);
                    table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignLeft().Text(e.Grupo).FontSize(8);
                    table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignCenter().Text(e.TotalEstudiantes.ToString()).FontSize(8);
                    table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignCenter().Text(e.Aprobados.ToString()).FontSize(8).FontColor(PdfColorAprobados);
                    table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignCenter().Text(e.Reprobados.ToString()).FontSize(8).FontColor(PdfColorReprobados);
                    table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignCenter().Text(e.ReprobadosHastaLaFecha.ToString()).FontSize(8);
                    table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignCenter().Text(e.SinCalificaciones.ToString()).FontSize(8).FontColor(Colors.Grey.Darken1);
                    table.Cell().PaddingVertical(5).PaddingHorizontal(4).AlignCenter().Text(e.Retirados.ToString()).FontSize(8);
                }
                var colspanEtiqueta = mostrarMateria ? 3u : 2u;
                table.Cell().ColumnSpan(colspanEtiqueta).Background(PdfColorTotalRow).PaddingVertical(8).PaddingHorizontal(4).AlignLeft().Text("TOTALES").FontSize(9).Bold().FontColor(Colors.White);
                table.Cell().Background(PdfColorTotalRow).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text(totales.TotalEstudiantes.ToString()).FontSize(10).Bold().FontColor(Colors.White);
                table.Cell().Background(PdfColorTotalRow).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text(totales.TotalAprobados.ToString()).FontSize(10).Bold().FontColor("#c8e6c9");
                table.Cell().Background(PdfColorTotalRow).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text(totales.TotalReprobados.ToString()).FontSize(10).Bold().FontColor("#ffcdd2");
                table.Cell().Background(PdfColorTotalRow).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text(totales.TotalReprobadosHastaLaFecha.ToString()).FontSize(10).Bold().FontColor(Colors.White);
                table.Cell().Background(PdfColorTotalRow).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text(totales.TotalSinCalificaciones.ToString()).FontSize(10).Bold().FontColor(Colors.White);
                table.Cell().Background(PdfColorTotalRow).PaddingVertical(8).PaddingHorizontal(4).AlignCenter().Text(totales.TotalRetirados.ToString()).FontSize(10).Bold().FontColor(Colors.White);
            });
        }

        private static void BuildFooter(IContainer container, AprobadosReprobadosReportViewModel reporte)
        {
            var codigoValidacion = $"REP-APR-{reporte.FechaGeneracion:yyyy}-{reporte.Trimestre}-{reporte.FechaGeneracion:HHmm}";
            container.PaddingTop(8).BorderTop(1f).BorderColor(Colors.Grey.Lighten2).Row(r =>
            {
                r.RelativeItem().AlignLeft().DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Darken1))
                    .Text($"Sistema: SchoolManager · {reporte.FechaGeneracion:dd/MM/yyyy HH:mm} · Cód. validación: {codigoValidacion}");
                r.RelativeItem().AlignRight().DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Darken1))
                    .Text(t => { t.CurrentPageNumber().Format(n => $"Página {n} de "); t.TotalPages().Format(n => $"{n}"); });
            });
        }

        private static void BuildContent(IContainer container, AprobadosReprobadosReportViewModel reporte)
        {
            var stats = reporte.Estadisticas ?? new List<GradoEstadisticaDto>();
            var totales = reporte.TotalesGenerales ?? new TotalesGeneralesDto();
            container.Column(col =>
            {
                col.Item().Element(c => BuildInfoBlock(c, reporte));
                if (stats.Count == 0)
                {
                    col.Item().PaddingTop(12).AlignCenter().Text("No hay datos para los filtros seleccionados.").FontSize(10).FontColor(Colors.Grey.Darken1);
                    return;
                }
                col.Item().Element(c => BuildSummary(c, totales));
                col.Item().Element(c => BuildMainTable(c, stats, totales, reporte.MostrarColumnaMateria));
            });
        }

        #endregion

        public Task<byte[]> ExportarAExcelAsync(AprobadosReprobadosReportViewModel reporte)
        {
            throw new NotImplementedException("Exportación a Excel pendiente de implementación");
        }

        public async Task<(bool Success, string Message)> PrepararDatosParaReporteAsync(Guid schoolId)
        {
            try
            {
                var trimester3T = await _context.Trimesters
                    .FirstOrDefaultAsync(t => t.SchoolId == schoolId && t.Name == "3T");
                if (trimester3T == null)
                    return (false, "No existe el trimestre 3T para esta escuela. Cree primero el trimestre en la configuración.");

                var activities = await _context.Activities.Where(a => a.SchoolId == schoolId).ToListAsync();
                foreach (var a in activities)
                {
                    a.Trimester = "3T";
                    a.TrimesterId = trimester3T.Id;
                }

                await _context.SaveChangesAsync();
                return (true, $"Datos preparados: {activities.Count} actividades asociadas al 3T.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparando datos para reporte aprobados/reprobados");
                return (false, $"Error: {ex.Message}");
            }
        }
    }
}
