using SchoolManager.Models;
using SchoolManager.Services.Helpers;

namespace SchoolManager.Services.Interfaces;

public interface IRehabilitationService
{
    Task<RehabilitationPolicy?> ActivePolicyAsync(Guid schoolId, Guid academicYearId);
    Task<RehabilitationEditor> EditorAsync(Guid schoolId, Guid academicYearId);
    Task<RehabilitationPolicy> SaveDraftAsync(Guid schoolId, Guid actorId, RehabDraft draft);
    Task ActivateAsync(Guid schoolId, Guid actorId, Guid policyId);
    Task<IReadOnlyList<RehabStudentRow>> PreviewAsync(Guid schoolId, Guid academicYearId);
    Task<Guid> OpenAsync(Guid schoolId, Guid actorId, Guid academicYearId, Guid studentId);
    Task<RehabCaseView?> CaseAsync(Guid schoolId, Guid caseId);
    Task RecordAttemptAsync(Guid schoolId, Guid actorId, Guid subjectLineId, decimal score, int expectedVersion);
    Task CorrectAttemptAsync(Guid schoolId, Guid actorId, Guid attemptId, decimal score, string reason, int expectedVersion);
    Task CloseAsync(Guid schoolId, Guid actorId, Guid caseId, int expectedVersion);
    Task ValidateTrimesterAsync(Guid schoolId, Guid actorId, Guid caseId, string subjectName, string trimester, decimal officialGrade, string reason);
    Task RecordOfficialYearAsync(Guid schoolId, Guid actorId, Guid caseId, int expectedVersion);
    Task<IReadOnlyList<RehabGradeReportRow>> GradeReportAsync(Guid schoolId, Guid academicYearId);
}

public interface IRehabilitationGate
{
    Task<RehabEnrollmentDecision> DecideAsync(Guid schoolId, Guid academicYearId, Guid studentId);

    /// <summary>
    /// Misma decisión que <see cref="DecideAsync"/> para cada estudiante.
    /// La política, los expedientes y el roster del año se leen una vez.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, RehabEnrollmentDecision>> DecideManyAsync(
        Guid schoolId, Guid academicYearId, IReadOnlyCollection<Guid> studentIds);
}

public sealed record RehabEnrollmentDecision(bool Applies, bool Promotes, bool Block, string? Message, string? CarriedSubjects = null);

public sealed class RehabDraft
{
    public Guid AcademicYearId { get; set; }
    public string EligibleCounts { get; set; } = "1,2,3";
    public string OutOfRangeOutcome { get; set; } = "Repitencia";
    public bool AllGrades { get; set; }
    public string? GradeNames { get; set; }
    public bool AllShifts { get; set; }
    public string? ShiftNames { get; set; }
    public int AttemptsPerSubject { get; set; } = 1;
    public string? AttemptWindowsJson { get; set; }
    public string PartialMode { get; set; } = "Repitencia";
    public int MaxPendingToPromote { get; set; }
    public bool CarryPending { get; set; }
    public decimal PassingGrade { get; set; } = 3.0m;
    public string OfficialMode { get; set; } = "MostrarAmbas";
    public decimal? PublishedCap { get; set; }
    public string AnnualBasis { get; set; } = RehabilitationRules.AnnualPending;
    public string? MissingRecordOutcome { get; set; }
}

public sealed class RehabGradeReportRow
{
    public string Student { get; set; } = "";
    public string Subject { get; set; } = "";
    public string? Original { get; set; }
    public string Attempts { get; set; } = "";
    public string? Official { get; set; }
    public string Mode { get; set; } = "";
    public string Status { get; set; } = "";
    public bool Transferred { get; set; }
}

public sealed class RehabilitationEditor
{
    public Guid AcademicYearId { get; set; }
    public string YearName { get; set; } = "";
    public RehabilitationPolicy? Active { get; set; }
    public RehabilitationPolicy? Draft { get; set; }
    public IReadOnlyList<string> Grades { get; set; } = [];
    public IReadOnlyList<string> Shifts { get; set; } = [];
    public IReadOnlyList<RehabilitationAudit> Audits { get; set; } = [];
}

public sealed class RehabStudentRow
{
    public Guid StudentId { get; set; }
    public string Name { get; set; } = "";
    public string Grade { get; set; } = "";
    public string Shift { get; set; } = "";
    public string Outcome { get; set; } = "";
    public int Failed { get; set; }
    public string Reason { get; set; } = "";
    public Guid? CaseId { get; set; }
    public string? CaseStatus { get; set; }
    public int? PolicyVersion { get; set; }
}

public sealed class RehabCaseView
{
    public RehabilitationCase Case { get; set; } = null!;
    public string StudentName { get; set; } = "";
    public bool CanEdit { get; set; }
    public bool CanValidate { get; set; }
    public bool BulletinBlocked { get; set; }
    public string? BulletinDetail { get; set; }
    public IReadOnlyList<BulletinEvidenceRow> Evidence { get; set; } = [];
    public IReadOnlyList<BulletinValidationRow> Validations { get; set; } = [];
    public IReadOnlyList<BulletinPendingRow> Pending { get; set; } = [];
}

public sealed class BulletinEvidenceRow
{
    public string Subject { get; set; } = "";
    public string Trimester { get; set; } = "";
    public string Group { get; set; } = "";
    public string Grade { get; set; } = "";
    public string ActivityTypes { get; set; } = "";
}

public sealed class BulletinValidationRow
{
    public string Subject { get; set; } = "";
    public string Trimester { get; set; } = "";
    public string OriginGroup { get; set; } = "";
    public string DestinationGroup { get; set; } = "";
    public string OriginGrade { get; set; } = "";
    public string DestinationGrade { get; set; } = "";
    public string OfficialGrade { get; set; } = "";
    public string Actor { get; set; } = "";
    public string ValidatedAt { get; set; } = "";
    public string Reason { get; set; } = "";
}

public sealed class BulletinPendingRow
{
    public string Subject { get; set; } = "";
    public string Trimester { get; set; } = "";
    public string OriginGroup { get; set; } = "";
    public string DestinationGroup { get; set; } = "";
    public string OriginGrade { get; set; } = "";
    public string DestinationGrade { get; set; } = "";
}
