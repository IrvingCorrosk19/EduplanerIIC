namespace SchoolManager.Models;

public class GuardianStudentLink
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public Guid GuardianUserId { get; set; }
    public Guid StudentUserId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? DeactivatedAt { get; set; }
    public Guid? DeactivatedBy { get; set; }
    public string? Reason { get; set; }

    public virtual School School { get; set; } = null!;
    public virtual User GuardianUser { get; set; } = null!;
    public virtual User StudentUser { get; set; } = null!;
    public virtual User? CreatedByUser { get; set; }
    public virtual User? DeactivatedByUser { get; set; }
}
