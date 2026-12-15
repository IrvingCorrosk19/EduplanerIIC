using Microsoft.EntityFrameworkCore;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.ViewModels;

namespace SchoolManager.Services.Helpers;

public sealed class AprobadosAsignacionKey : IEquatable<AprobadosAsignacionKey>
{
    public Guid SubjectId { get; init; }
    public Guid GroupId { get; init; }
    public Guid GradeLevelId { get; init; }

    public bool Equals(AprobadosAsignacionKey? other) =>
        other != null &&
        SubjectId == other.SubjectId &&
        GroupId == other.GroupId &&
        GradeLevelId == other.GradeLevelId;

    public override bool Equals(object? obj) => obj is AprobadosAsignacionKey k && Equals(k);

    public override int GetHashCode() => HashCode.Combine(SubjectId, GroupId, GradeLevelId);
}

public sealed class AprobadosReportBulkData
{
    public Dictionary<(Guid GroupId, Guid GradeLevelId), List<Guid>> EstudiantesPorGrupo { get; init; } = new();
    public HashSet<Guid> EstudiantesRetirados { get; init; } = new();
    public Dictionary<AprobadosAsignacionKey, List<ReportesActivityRow>> ActividadesPorAsignacion { get; init; } = new();
    public Dictionary<(Guid StudentId, Guid ActivityId), decimal?> Scores { get; init; } = new();
    public Dictionary<AprobadosAsignacionKey, Guid?> TeacherIdPorAsignacion { get; init; } = new();
    public HashSet<AprobadosAsignacionKey> AsignacionesDocentePermitidas { get; init; } = new();
}

public static class AprobadosReportBulkLoader
{
    internal static async Task<AprobadosReportBulkData> LoadAsync(
        SchoolDbContext context,
        IReadOnlyList<AprobadosReprobadosAsignacionRow> asignaciones,
        IReadOnlyList<string> trimestresNombres,
        IReadOnlyList<Guid> trimesterIds,
        Guid? teacherScopeId)
    {
        var grupoGradePairs = asignaciones
            .Select(a => (a.GroupId, a.GradeLevelId))
            .Distinct()
            .ToList();

        var groupIds = grupoGradePairs.Select(p => p.GroupId).Distinct().ToList();

        var estudiantesPorGrupo = new Dictionary<(Guid, Guid), List<Guid>>();
        if (groupIds.Count > 0)
        {
            var rows = await context.StudentAssignments
                .AsNoTracking()
                .Where(sa => groupIds.Contains(sa.GroupId) && sa.IsActive)
                .Select(sa => new { sa.GroupId, sa.GradeId, sa.StudentId })
                .ToListAsync();

            var porPar = new Dictionary<(Guid, Guid), List<Guid>>();
            foreach (var row in rows)
            {
                var pair = (row.GroupId, row.GradeId);
                if (!porPar.TryGetValue(pair, out var lista))
                {
                    lista = new List<Guid>();
                    porPar[pair] = lista;
                }
                lista.Add(row.StudentId);
            }

            foreach (var pair in grupoGradePairs)
            {
                estudiantesPorGrupo[pair] = porPar.TryGetValue(pair, out var lista)
                    ? lista.Distinct().ToList()
                    : new List<Guid>();
            }
        }

        var allStudentIds = estudiantesPorGrupo.Values.SelectMany(x => x).Distinct().ToList();

        var retirados = allStudentIds.Count == 0
            ? new HashSet<Guid>()
            : (await context.Users
                .AsNoTracking()
                .Where(u => allStudentIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Status })
                .ToListAsync())
                .Where(u => string.Equals(u.Status, "inactive", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(u.Status, "retirado", StringComparison.OrdinalIgnoreCase))
                .Select(u => u.Id)
                .ToHashSet();

        var subjectIds = asignaciones.Select(a => a.SubjectId).Distinct().ToList();

        var activitiesRaw = await context.Activities
            .AsNoTracking()
            .Where(a =>
                groupIds.Contains(a.GroupId!.Value) &&
                subjectIds.Contains(a.SubjectId!.Value) &&
                (trimestresNombres.Contains(a.Trimester!) ||
                 (a.TrimesterId.HasValue && trimesterIds.Contains(a.TrimesterId.Value))))
            .Select(a => new ActivityRaw
            {
                Id = a.Id,
                Type = a.Type,
                Trimester = a.Trimester,
                TrimesterId = a.TrimesterId,
                SubjectId = a.SubjectId,
                SubjectName = a.Subject!.Name,
                GroupId = a.GroupId,
                GradeLevelId = a.GradeLevelId,
                TeacherId = a.TeacherId
            })
            .ToListAsync();

        var actividadesPorClave = new Dictionary<(Guid, Guid, Guid), List<ActivityRaw>>();
        foreach (var activity in activitiesRaw)
        {
            if (!activity.GroupId.HasValue || !activity.GradeLevelId.HasValue || !activity.SubjectId.HasValue)
                continue;
            var clave = (activity.GroupId.Value, activity.GradeLevelId.Value, activity.SubjectId.Value);
            if (!actividadesPorClave.TryGetValue(clave, out var lista))
            {
                lista = new List<ActivityRaw>();
                actividadesPorClave[clave] = lista;
            }
            lista.Add(activity);
        }

        var actividadesPorAsignacion = new Dictionary<AprobadosAsignacionKey, List<ReportesActivityRow>>();
        var teacherPorAsignacion = new Dictionary<AprobadosAsignacionKey, Guid?>();
        foreach (var a in asignaciones)
        {
            var key = new AprobadosAsignacionKey
            {
                SubjectId = a.SubjectId,
                GroupId = a.GroupId,
                GradeLevelId = a.GradeLevelId
            };
            actividadesPorClave.TryGetValue((a.GroupId, a.GradeLevelId, a.SubjectId), out var coincidencias);
            coincidencias ??= new List<ActivityRaw>();
            var teacherId = teacherScopeId ?? coincidencias.Select(x => x.TeacherId).FirstOrDefault();
            teacherPorAsignacion[key] = teacherId;
            actividadesPorAsignacion[key] = coincidencias
                .Where(x => !teacherId.HasValue || x.TeacherId == teacherId)
                .Select(x => new ReportesActivityRow
                {
                    Id = x.Id,
                    Type = x.Type ?? "",
                    Trimester = x.Trimester,
                    TrimesterId = x.TrimesterId,
                    SubjectId = x.SubjectId,
                    SubjectName = x.SubjectName
                })
                .ToList();
        }

        var activityIds = actividadesPorAsignacion.Values.SelectMany(x => x).Select(x => x.Id).Distinct().ToList();
        var scores = new Dictionary<(Guid, Guid), decimal?>();
        if (activityIds.Count > 0 && allStudentIds.Count > 0)
        {
            await foreach (var score in context.StudentActivityScores
                .AsNoTracking()
                .Where(s => allStudentIds.Contains(s.StudentId) && activityIds.Contains(s.ActivityId))
                .Select(s => new { s.StudentId, s.ActivityId, s.Score })
                .AsAsyncEnumerable())
            {
                scores[(score.StudentId, score.ActivityId)] = score.Score;
            }
        }

        var permitidas = new HashSet<AprobadosAsignacionKey>();
        if (teacherScopeId.HasValue)
        {
            var allowed = await context.TeacherAssignments
                .AsNoTracking()
                .Where(ta =>
                    ta.TeacherId == teacherScopeId.Value &&
                    groupIds.Contains(ta.SubjectAssignment.GroupId))
                .Select(ta => new
                {
                    ta.SubjectAssignment.SubjectId,
                    ta.SubjectAssignment.GroupId,
                    ta.SubjectAssignment.GradeLevelId
                })
                .ToListAsync();

            foreach (var x in allowed)
            {
                permitidas.Add(new AprobadosAsignacionKey
                {
                    SubjectId = x.SubjectId,
                    GroupId = x.GroupId,
                    GradeLevelId = x.GradeLevelId
                });
            }
        }

        return new AprobadosReportBulkData
        {
            EstudiantesPorGrupo = estudiantesPorGrupo,
            EstudiantesRetirados = retirados,
            ActividadesPorAsignacion = actividadesPorAsignacion,
            Scores = scores,
            TeacherIdPorAsignacion = teacherPorAsignacion,
            AsignacionesDocentePermitidas = permitidas
        };
    }

    internal static (int Total, int Aprobados, decimal PorcentajeAprobados,
        int Reprobados, decimal PorcentajeReprobados,
        int ReprobadosHastaLaFecha, decimal PorcentajeReprobadosHastaLaFecha,
        int SinCalificaciones, decimal PorcentajeSinCalificaciones,
        int Retirados, decimal PorcentajeRetirados)
        CalcularEstadisticas(
            AprobadosReportBulkData bulk,
            AprobadosReprobadosAsignacionRow asignacion,
            IReadOnlyList<string> trimestresNombres,
            Guid? teacherScopeId,
            decimal notaMinimaAprobacion)
    {
        var key = new AprobadosAsignacionKey
        {
            SubjectId = asignacion.SubjectId,
            GroupId = asignacion.GroupId,
            GradeLevelId = asignacion.GradeLevelId
        };

        if (teacherScopeId.HasValue && !bulk.AsignacionesDocentePermitidas.Contains(key))
        {
            if (!bulk.EstudiantesPorGrupo.TryGetValue((asignacion.GroupId, asignacion.GradeLevelId), out var estudiantesSinPermiso))
                estudiantesSinPermiso = new List<Guid>();
            var totalSinPermiso = estudiantesSinPermiso.Count;
            return (totalSinPermiso, 0, 0, 0, 0, 0, 0, totalSinPermiso, 100m, 0, 0);
        }

        if (!bulk.EstudiantesPorGrupo.TryGetValue((asignacion.GroupId, asignacion.GradeLevelId), out var estudiantes))
            estudiantes = new List<Guid>();

        var total = estudiantes.Count;
        if (total == 0)
            return (0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        bulk.ActividadesPorAsignacion.TryGetValue(key, out var actividades);
        actividades ??= new List<ReportesActivityRow>();

        var porTrimestre = new List<List<Activity>>(trimestresNombres.Count);
        foreach (var trimestre in trimestresNombres)
        {
            var acts = new List<Activity>();
            foreach (var activity in actividades)
            {
                if (string.Equals(activity.Trimester, trimestre, StringComparison.OrdinalIgnoreCase))
                    acts.Add(new Activity { Id = activity.Id, Type = activity.Type });
            }
            porTrimestre.Add(acts);
        }

        int aprobados = 0, reprobados = 0, sinCalificaciones = 0, retirados = 0;
        var notasDelEstudiante = new ScorePorEstudiante(bulk.Scores);

        foreach (var estudianteId in estudiantes)
        {
            if (bulk.EstudiantesRetirados.Contains(estudianteId))
            {
                retirados++;
                continue;
            }

            notasDelEstudiante.StudentId = estudianteId;
            var notasFinales = new List<decimal>();
            foreach (var actsTrimestre in porTrimestre)
            {
                if (actsTrimestre.Count == 0 || !TieneAlgunaNota(actsTrimestre, notasDelEstudiante))
                    continue;

                var notaFinal = GradebookFinalGradeCalculator.CalcularNotaFinal(actsTrimestre, notasDelEstudiante);
                if (notaFinal.HasValue)
                    notasFinales.Add(notaFinal.Value);
            }

            if (notasFinales.Count == 0)
            {
                sinCalificaciones++;
                continue;
            }

            if (notasFinales.Any(n => n < notaMinimaAprobacion))
                reprobados++;
            else
                aprobados++;
        }

        return (
            total,
            aprobados,
            total > 0 ? aprobados * 100m / total : 0,
            reprobados,
            total > 0 ? reprobados * 100m / total : 0,
            reprobados,
            total > 0 ? reprobados * 100m / total : 0,
            sinCalificaciones,
            total > 0 ? sinCalificaciones * 100m / total : 0,
            retirados,
            total > 0 ? retirados * 100m / total : 0);
    }

    private static bool TieneAlgunaNota(List<Activity> actividades, ScorePorEstudiante notas)
    {
        foreach (var activity in actividades)
        {
            if (notas.TryGetValue(activity.Id, out var score) && score.HasValue)
                return true;
        }
        return false;
    }

    private sealed class ActivityRaw
    {
        public Guid Id { get; set; }
        public string? Type { get; set; }
        public string? Trimester { get; set; }
        public Guid? TrimesterId { get; set; }
        public Guid? SubjectId { get; set; }
        public string SubjectName { get; set; } = "";
        public Guid? GroupId { get; set; }
        public Guid? GradeLevelId { get; set; }
        public Guid? TeacherId { get; set; }
    }

    /// <summary>
    /// Lee la nota del estudiante en el lote. Una nota ausente y una nota nula producen el mismo promedio.
    /// </summary>
    private sealed class ScorePorEstudiante : IReadOnlyDictionary<Guid, decimal?>
    {
        private readonly Dictionary<(Guid StudentId, Guid ActivityId), decimal?> _scores;

        public ScorePorEstudiante(Dictionary<(Guid StudentId, Guid ActivityId), decimal?> scores) => _scores = scores;

        public Guid StudentId { get; set; }

        public decimal? this[Guid key] => TryGetValue(key, out var value) ? value : null;

        public IEnumerable<Guid> Keys => Array.Empty<Guid>();

        public IEnumerable<decimal?> Values => Array.Empty<decimal?>();

        public int Count => 0;

        public bool ContainsKey(Guid key) => _scores.ContainsKey((StudentId, key));

        public bool TryGetValue(Guid key, out decimal? value) => _scores.TryGetValue((StudentId, key), out value);

        public IEnumerator<KeyValuePair<Guid, decimal?>> GetEnumerator() =>
            Enumerable.Empty<KeyValuePair<Guid, decimal?>>().GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
