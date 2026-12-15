using SchoolManager.Models;

namespace SchoolManager.Services.Helpers;

public sealed record FormatoCarpetasAttendanceTotals(
    int AusenciasT1,
    int TardanzasT1,
    int AusenciasT2,
    int TardanzasT2,
    int AusenciasT3,
    int TardanzasT3,
    int TotalAusencias,
    int TotalTardanzas);

/// <summary>
/// Cálculo único de A/T por trimestre para VistaPrevia, PDF y Excel.
/// </summary>
public static class FormatoCarpetasAttendanceCalculator
{
    public static FormatoCarpetasAttendanceTotals FromBulk(ReportesGrupoBulkData bulk, Guid studentId)
    {
        var trimestres = ReportesInstitucionalesBulkLoader.TrimestresCarpetas(bulk);
        var a = new int[3];
        var t = new int[3];

        for (var i = 0; i < trimestres.Length && i < 3; i++)
        {
            var trimester = bulk.TrimesterEntities.FirstOrDefault(x =>
                string.Equals(x.Name, trimestres[i], StringComparison.OrdinalIgnoreCase));
            var (ausencias, tardanzas) = ReportesInstitucionalesBulkLoader.ContarAsistencia(
                bulk, studentId, trimester);
            a[i] = ausencias;
            t[i] = tardanzas;
        }

        return new FormatoCarpetasAttendanceTotals(
            a[0], t[0], a[1], t[1], a[2], t[2],
            a[0] + a[1] + a[2],
            t[0] + t[1] + t[2]);
    }
}
