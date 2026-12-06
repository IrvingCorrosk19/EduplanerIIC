using System;

namespace SchoolManager.Models;

public class EnrollmentEvent
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public Guid StudentId { get; set; }
    public Guid? AcademicYearId { get; set; }
    public Guid? AssignmentId { get; set; }
    public Guid? BatchId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public DateTime? EffectiveOn { get; set; }
    public Guid? OperatorUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? Payload { get; set; }

    public virtual School? School { get; set; }
    public virtual User? Student { get; set; }
    public virtual AcademicYear? AcademicYear { get; set; }
    public virtual StudentAssignment? Assignment { get; set; }
    public virtual User? OperatorUser { get; set; }
}
