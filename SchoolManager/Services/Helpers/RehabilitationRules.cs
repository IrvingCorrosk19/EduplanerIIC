namespace SchoolManager.Services.Helpers;

/// <summary>
/// Rehabilitación académica, separada de la recuperación trimestral del libro.
/// Orden de cálculo: truncar cada nota a un decimal, promedio de trimestre del libro,
/// nota anual = promedio truncado de los trimestres con nota, intento truncado,
/// intento que cuenta, nota oficial y recién entonces el resultado del expediente.
/// Una materia sin nota no se aprueba.
/// </summary>
public static class RehabilitationRules
{
    public const string Draft = "Borrador";
    public const string Active = "Activa";
    public const string Retired = "Retirada";

    public const string Regular = "Flujo regular";
    public const string Pending = "Pendiente de rehabilitación";
    public const string Promoted = "Promoción";
    public const string PromotedPending = "Promoción con pendientes";
    public const string AnotherAttempt = "Pendiente de otra oportunidad";
    public const string Repeat = "Repitencia";
    public const string Review = "Revisión académica";
    public const string OutOfScope = "Fuera de alcance";

    public const string PartialPromote = "PromocionConPendientes";
    public const string PartialRetry = "OtraOportunidad";
    public const string PartialRepeat = "Repitencia";

    public const string OutRepeat = "Repitencia";
    public const string OutReview = "RevisionAcademica";

    public const string OfficialShowBoth = "MostrarAmbas";
    public const string OfficialRehab = "RehabilitacionAprobada";
    public const string OfficialCapped = "TopePublicado";

    public const string BulletinBlockedReason =
        "Revisión académica: el boletín oficial sigue bloqueado porque el promedio de origen y destino no tiene una regla aprobada.";

    public static decimal TruncateOneDecimal(decimal value) => Math.Floor(value * 10m) / 10m;

    public static decimal? AnnualFromTrimesters(IEnumerable<decimal> trimesterFinals)
    {
        var values = trimesterFinals.Select(TruncateOneDecimal).ToList();
        if (values.Count == 0)
            return null;
        return TruncateOneDecimal(values.Average());
    }

    public static bool InScope(RehabPolicy policy, string? gradeName, string? shiftName)
    {
        if (!policy.AllGrades)
        {
            var grades = Split(policy.GradeNames);
            if (grades.Count == 0 || !grades.Contains(Normalize(gradeName)))
                return false;
        }
        if (!policy.AllShifts)
        {
            var shifts = Split(policy.ShiftNames);
            if (shifts.Count == 0 || !shifts.Contains(Normalize(shiftName)))
                return false;
        }
        return true;
    }

    public static RehabOpening Open(RehabPolicy policy, string? gradeName, string? shiftName, IReadOnlyList<RehabSubjectInput> subjects, bool transferred)
    {
        if (!policy.IsActive)
            return new RehabOpening(Regular, CountFailed(subjects, policy.PassingGrade), "La política está en borrador y no clasifica expedientes.", [], transferred);

        if (!InScope(policy, gradeName, shiftName))
        {
            return new RehabOpening(
                OutOfScope,
                CountFailed(subjects, policy.PassingGrade),
                "El grado o la jornada están fuera de la política.",
                [],
                transferred);
        }

        if (subjects.Any(s => s.Annual is null))
        {
            return new RehabOpening(
                Review,
                CountFailed(subjects, policy.PassingGrade),
                "Hay materias sin nota o con trimestres incompletos. No se clasifican como aprobadas.",
                subjects,
                transferred);
        }

        var failed = subjects.Where(s => s.Annual < policy.PassingGrade).ToList();
        if (failed.Count == 0)
            return new RehabOpening(Regular, 0, "Cero materias reprobadas: sigue el flujo regular.", [], transferred);

        var eligible = ParseCounts(policy.EligibleCounts);
        if (!eligible.Contains(failed.Count))
        {
            var outcome = policy.OutOfRangeOutcome == OutReview ? Review : Repeat;
            var reason = outcome == Review
                ? "El conteo queda fuera del rango y la política pide revisión académica."
                : "El conteo queda fuera del rango y la política asigna repitencia.";
            return new RehabOpening(outcome, failed.Count, reason, failed, transferred);
        }

        return new RehabOpening(Pending, failed.Count, "Expediente pendiente de rehabilitación.", failed, transferred);
    }

    public static RehabClose Close(
        RehabPolicy policy,
        IReadOnlyList<RehabSubjectProgress> subjects,
        bool transferred)
    {
        if (subjects.Count == 0)
            return new RehabClose(Review, "No hay materias en el expediente.", []);

        var countedLines = subjects.Select(subject =>
        {
            var counted = CountedAttempt(subject.Attempts, policy.PassingGrade);
            var passed = counted is not null && counted >= policy.PassingGrade;
            return (subject, counted, passed);
        }).ToList();
        var outcome = countedLines.All(l => l.passed)
            ? Promoted
            : ResolvePartial(policy, countedLines.Select(l => new RehabClosedSubject(l.subject.Name, l.subject.Original, l.counted, null, l.passed, false, l.subject.AttemptsUsed)).ToList());
        var lines = countedLines.Select(l =>
        {
            decimal? official = transferred ? null : Official(policy, l.subject.Original, l.counted, l.passed);
            var carried = outcome == PromotedPending && !l.passed && policy.CarryPending;
            return new RehabClosedSubject(l.subject.Name, l.subject.Original, l.counted, official, l.passed, carried, l.subject.AttemptsUsed);
        }).ToList();
        var reason = lines.All(l => l.Passed)
            ? "Todas las materias del expediente alcanzaron el mínimo."
            : PartialReason(policy, lines);
        if (transferred)
            reason = BulletinBlockedReason + " " + reason;
        return new RehabClose(outcome, reason, lines);
    }

    public static decimal? CountedAttempt(IReadOnlyList<decimal?> attempts, decimal passing)
    {
        var recorded = attempts.Where(a => a.HasValue).Select(a => TruncateOneDecimal(a!.Value)).ToList();
        if (recorded.Count == 0)
            return null;
        var passingOnes = recorded.Where(a => a >= passing).ToList();
        return passingOnes.Count > 0 ? passingOnes.Max() : recorded[^1];
    }

    public static decimal? Official(RehabPolicy policy, decimal? original, decimal? counted, bool passed)
    {
        var mode = policy.OfficialMode;
        decimal? value = mode switch
        {
            OfficialRehab when passed && counted.HasValue => counted,
            OfficialCapped when passed && counted.HasValue => counted,
            _ => original
        };
        if (value is null)
            return null;
        var truncated = TruncateOneDecimal(value.Value);
        if (mode == OfficialCapped && policy.PublishedCap is decimal cap && truncated > cap)
            truncated = TruncateOneDecimal(cap);
        return truncated;
    }

    public static bool Passes(decimal score, decimal passing) =>
        TruncateOneDecimal(score) >= passing;

    public static IReadOnlySet<int> ParseCounts(string? raw)
    {
        var set = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(raw))
            return set;
        foreach (var part in raw.Split(',', ';', ' '))
        {
            if (int.TryParse(part.Trim(), out var n) && n > 0 && n <= 20)
                set.Add(n);
        }
        return set;
    }

    public static string NormalizeCounts(IEnumerable<int> counts) =>
        string.Join(",", counts.Where(n => n > 0 && n <= 20).Distinct().OrderBy(n => n));

    private static string ResolvePartial(RehabPolicy policy, List<RehabClosedSubject> lines)
    {
        var failed = lines.Count(l => !l.Passed);
        if (policy.PartialMode == PartialRetry && lines.Any(l => !l.Passed && l.AttemptsUsed < policy.AttemptsPerSubject))
            return AnotherAttempt;
        if (policy.PartialMode == PartialPromote && failed <= policy.MaxPendingToPromote)
            return PromotedPending;
        return Repeat;
    }

    private static string PartialReason(RehabPolicy policy, List<RehabClosedSubject> lines)
    {
        var failed = lines.Count(l => !l.Passed);
        if (policy.PartialMode == PartialRetry && lines.Any(l => !l.Passed && l.AttemptsUsed < policy.AttemptsPerSubject))
            return "Quedan materias reprobadas y todavía hay un intento disponible.";
        if (policy.PartialMode == PartialPromote && failed <= policy.MaxPendingToPromote)
            return $"Promoción con {failed} materia(s) pendiente(s). El máximo configurado es {policy.MaxPendingToPromote}.";
        return "Se agotó la política de aprobación parcial. El resultado explícito es repitencia.";
    }

    private static int CountFailed(IReadOnlyList<RehabSubjectInput> subjects, decimal passing) =>
        subjects.Count(s => s.Annual is decimal annual && annual < passing);

    private static HashSet<string> Split(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : raw.Split(',', ';').Select(Normalize).Where(s => s.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static string Normalize(string? value) => (value ?? "").Trim();
}

public sealed class RehabPolicy
{
    public bool IsActive { get; init; }
    public string EligibleCounts { get; init; } = "1,2,3";
    public string OutOfRangeOutcome { get; init; } = RehabilitationRules.OutRepeat;
    public bool AllGrades { get; init; } = true;
    public string? GradeNames { get; init; }
    public bool AllShifts { get; init; } = true;
    public string? ShiftNames { get; init; }
    public int AttemptsPerSubject { get; init; } = 1;
    public string PartialMode { get; init; } = RehabilitationRules.PartialRepeat;
    public int MaxPendingToPromote { get; init; }
    public bool CarryPending { get; init; }
    public decimal PassingGrade { get; init; } = 3.0m;
    public string OfficialMode { get; init; } = RehabilitationRules.OfficialShowBoth;
    public decimal? PublishedCap { get; init; }
}

public sealed record RehabSubjectInput(string Name, decimal? Annual);

public sealed record RehabOpening(
    string Outcome,
    int FailedCount,
    string Reason,
    IReadOnlyList<RehabSubjectInput> FailedSubjects,
    bool Transferred);

public sealed class RehabSubjectProgress
{
    public string Name { get; init; } = "";
    public decimal? Original { get; init; }
    public List<decimal?> Attempts { get; init; } = [];
    public int AttemptsUsed => Attempts.Count(a => a.HasValue);
}

public sealed record RehabClosedSubject(
    string Name,
    decimal? Original,
    decimal? CountedAttempt,
    decimal? Official,
    bool Passed,
    bool Carried,
    int AttemptsUsed);

public sealed record RehabClose(string Outcome, string Reason, IReadOnlyList<RehabClosedSubject> Subjects);
