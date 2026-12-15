namespace SchoolManager.Models;

public class RehabilitationPolicy
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public Guid AcademicYearId { get; set; }
    public int Version { get; set; }
    public string Status { get; set; } = RehabilitationRulesStatus.Draft;
    public string EligibleCounts { get; set; } = "1,2,3";
    public string OutOfRangeOutcome { get; set; } = "Repitencia";
    public bool AllGrades { get; set; } = true;
    public string? GradeNames { get; set; }
    public bool AllShifts { get; set; } = true;
    public string? ShiftNames { get; set; }
    public int AttemptsPerSubject { get; set; } = 1;
    public string? AttemptWindowsJson { get; set; }
    public string PartialMode { get; set; } = "Repitencia";
    public int MaxPendingToPromote { get; set; }
    public bool CarryPending { get; set; }
    public decimal PassingGrade { get; set; } = 3.0m;
    public string OfficialMode { get; set; } = "MostrarAmbas";
    public decimal? PublishedCap { get; set; }
    public string AnnualBasis { get; set; } = "Pendiente";
    public string? MissingRecordOutcome { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public Guid? ActivatedBy { get; set; }
    public School? School { get; set; }
    public AcademicYear? AcademicYear { get; set; }
}

public static class RehabilitationRulesStatus
{
    public const string Draft = "Borrador";
    public const string Active = "Activa";
    public const string Retired = "Retirada";
}

public class RehabilitationCase
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public Guid AcademicYearId { get; set; }
    public Guid StudentId { get; set; }
    public Guid PolicyId { get; set; }
    public int PolicyVersion { get; set; }
    public string Status { get; set; } = "";
    public int FailedCount { get; set; }
    public int StateVersion { get; set; }
    public string? Reason { get; set; }
    public bool Transferred { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public RehabilitationPolicy? Policy { get; set; }
    public User? Student { get; set; }
    public ICollection<RehabilitationSubjectLine> Subjects { get; set; } = new List<RehabilitationSubjectLine>();
}

public class RehabilitationSubjectLine
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public Guid? SubjectId { get; set; }
    public string SubjectName { get; set; } = "";
    public decimal? OriginalGrade { get; set; }
    public decimal? OfficialGrade { get; set; }
    public bool Passed { get; set; }
    public bool Carried { get; set; }
    public RehabilitationCase? Case { get; set; }
    public ICollection<RehabilitationAttempt> Attempts { get; set; } = new List<RehabilitationAttempt>();
}

public class RehabilitationAttempt
{
    public Guid Id { get; set; }
    public Guid SubjectLineId { get; set; }
    public int AttemptNumber { get; set; }
    public decimal? Score { get; set; }
    public DateTime RecordedAt { get; set; }
    public Guid? RecordedBy { get; set; }
    public RehabilitationSubjectLine? SubjectLine { get; set; }
    public ICollection<RehabilitationCorrection> Corrections { get; set; } = new List<RehabilitationCorrection>();
}

public class RehabilitationCorrection
{
    public Guid Id { get; set; }
    public Guid AttemptId { get; set; }
    public decimal? PreviousScore { get; set; }
    public decimal? NewScore { get; set; }
    public Guid? ActorId { get; set; }
    public DateTime At { get; set; }
    public string Reason { get; set; } = "";
    public RehabilitationAttempt? Attempt { get; set; }
}

public class TrimesterOfficialValidation
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public Guid AcademicYearId { get; set; }
    public Guid StudentId { get; set; }
    public string SubjectName { get; set; } = "";
    public string Trimester { get; set; } = "";
    public Guid? OriginGroupId { get; set; }
    public Guid? DestinationGroupId { get; set; }
    public string OriginGroupName { get; set; } = "";
    public string DestinationGroupName { get; set; } = "";
    public decimal? OriginGrade { get; set; }
    public decimal? DestinationGrade { get; set; }
    public decimal OfficialGrade { get; set; }
    public Guid ActorId { get; set; }
    public DateTime ValidatedAt { get; set; }
    public string Reason { get; set; } = "";
}

public class RehabilitationAudit
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public Guid? PolicyId { get; set; }
    public Guid? CaseId { get; set; }
    public Guid? ActorId { get; set; }
    public DateTime At { get; set; }
    public string Action { get; set; } = "";
    public string Detail { get; set; } = "";
}
