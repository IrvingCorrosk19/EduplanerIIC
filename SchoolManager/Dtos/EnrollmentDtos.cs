using SchoolManager.Services.Helpers;

namespace SchoolManager.Dtos;

public sealed class EnrollmentPlacementRequest
{
    public Guid SchoolId { get; init; }
    public Guid StudentId { get; init; }
    public Guid AcademicYearId { get; init; }
    public Guid GradeId { get; init; }
    public Guid GroupId { get; init; }
    public Guid? ShiftId { get; init; }
    public EnrollmentOperation Operation { get; init; }
    public Guid? OperatorUserId { get; init; }
    public string? Reason { get; init; }
    public DateTime? EffectiveOn { get; init; }
}

public sealed class EnrollmentPlacementResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public Guid? AssignmentId { get; init; }
    public bool DuplicateRejected { get; init; }

    public static EnrollmentPlacementResult Ok(Guid assignmentId, string message) =>
        new() { Success = true, AssignmentId = assignmentId, Message = message };

    public static EnrollmentPlacementResult Fail(string message, bool duplicate = false) =>
        new() { Success = false, Message = message, DuplicateRejected = duplicate };
}

public sealed class EnrollmentRowDto
{
    public Guid StudentId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string DocumentId { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public bool UserActive { get; init; }
    public Guid? AssignmentId { get; init; }
    public Guid? AcademicYearId { get; init; }
    public string AcademicYearName { get; init; } = string.Empty;
    public Guid? GradeId { get; init; }
    public string GradeName { get; init; } = string.Empty;
    public Guid? GroupId { get; init; }
    public string GroupName { get; init; } = string.Empty;
    public Guid? ShiftId { get; init; }
    public string ShiftName { get; init; } = string.Empty;
    public bool EnrolledInYear { get; init; }
    public string Status { get; init; } = "Sin matrícula";
    public DateTime? EndDate { get; init; }
}

public sealed class EnrollmentWithdrawRequest
{
    public Guid SchoolId { get; init; }
    public Guid StudentId { get; init; }
    public Guid AcademicYearId { get; init; }
    public string Reason { get; init; } = string.Empty;
    public DateTime EffectiveOn { get; init; }
    public Guid? OperatorUserId { get; init; }
}

public sealed class EnrollmentBulkPreviewRequest
{
    public Guid SchoolId { get; init; }
    public Guid OriginYearId { get; init; }
    public Guid DestYearId { get; init; }
    public Guid PromoteGroupId { get; init; }
    public Guid RepeatGroupId { get; init; }
    public List<Guid> StudentIds { get; init; } = new();
}

public sealed class EnrollmentBulkRowDto
{
    public Guid StudentId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string DocumentId { get; init; } = string.Empty;
    public string OriginGradeName { get; init; } = string.Empty;
    public string OriginGroupName { get; init; } = string.Empty;
    public int FailedSubjects { get; init; }
    public string Outcome { get; init; } = string.Empty;
    public Guid? DestGradeId { get; init; }
    public string DestGradeName { get; init; } = string.Empty;
    public Guid? DestGroupId { get; init; }
    public string DestGroupName { get; init; } = string.Empty;
    public Guid? DestShiftId { get; init; }
    public string DestShiftName { get; init; } = string.Empty;
    public bool Eligible { get; init; }
    public string Reason { get; init; } = string.Empty;
    public bool Success { get; init; }
    public bool SkippedDuplicate { get; init; }
    public Guid? AssignmentId { get; init; }
}

public sealed class EnrollmentBulkPreviewDto
{
    public string PreviewToken { get; init; } = string.Empty;
    public int Selected { get; init; }
    public int Eligible { get; init; }
    public int Excluded { get; init; }
    public List<EnrollmentBulkRowDto> Rows { get; init; } = new();
}

public sealed class EnrollmentBulkConfirmResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public Guid? BatchId { get; init; }
    public bool StalePreview { get; init; }
    public int Applied { get; init; }
    public int Failed { get; init; }
    public int Skipped { get; init; }
    public List<EnrollmentBulkRowDto> Rows { get; init; } = new();
}

public sealed class EnrollmentMovementDto
{
    public Guid Id { get; init; }
    public string EventType { get; init; } = string.Empty;
    public string EventLabel { get; init; } = string.Empty;
    public string? Reason { get; init; }
    public DateTime? EffectiveOn { get; init; }
    public string OperatorName { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public Guid? AcademicYearId { get; init; }
    public string AcademicYearName { get; init; } = string.Empty;
}

public sealed class EnrollmentHistoryItemDto
{
    public Guid AssignmentId { get; init; }
    public Guid? AcademicYearId { get; init; }
    public string AcademicYearName { get; init; } = string.Empty;
    public string GradeName { get; init; } = string.Empty;
    public Guid GradeId { get; init; }
    public string GroupName { get; init; } = string.Empty;
    public Guid GroupId { get; init; }
    public string ShiftName { get; init; } = string.Empty;
    public Guid? ShiftId { get; init; }
    public bool IsActive { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime? CreatedAt { get; init; }
    public DateTime? EndDate { get; init; }
}

public sealed class EnrollmentScoreRowDto
{
    public string AcademicYearName { get; init; } = string.Empty;
    public string SubjectName { get; init; } = string.Empty;
    public string ActivityName { get; init; } = string.Empty;
    public string GroupName { get; init; } = string.Empty;
    public decimal? Score { get; init; }
}

public sealed class EnrollmentAttendanceRowDto
{
    public string AcademicYearName { get; init; } = string.Empty;
    public string Date { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string SubjectName { get; init; } = string.Empty;
    public string GroupName { get; init; } = string.Empty;
}

public sealed class EnrollmentDetailDto
{
    public Guid StudentId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string DocumentId { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public List<EnrollmentHistoryItemDto> History { get; init; } = new();
    public List<EnrollmentMovementDto> Movements { get; init; } = new();
    public List<EnrollmentScoreRowDto> Scores { get; init; } = new();
    public List<EnrollmentAttendanceRowDto> Attendance { get; init; } = new();
}

public sealed class AcademicYearRowDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public bool IsActive { get; init; }
    public DateTime? ClosedAt { get; init; }
    public string Status { get; init; } = string.Empty;
    public int ActiveEnrollments { get; init; }
}
