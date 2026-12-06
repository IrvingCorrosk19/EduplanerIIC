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
    public DateTime? CreatedAt { get; init; }
    public DateTime? EndDate { get; init; }
}

public sealed class EnrollmentDetailDto
{
    public Guid StudentId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string DocumentId { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public List<EnrollmentHistoryItemDto> History { get; init; } = new();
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
