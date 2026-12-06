namespace SchoolManager.Dtos;

public class GuardianStudentLinkDto
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public Guid GuardianUserId { get; set; }
    public string GuardianName { get; set; } = "";
    public string GuardianEmail { get; set; } = "";
    public Guid StudentUserId { get; set; }
    public string StudentName { get; set; } = "";
    public string StudentDocumentId { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime? DeactivatedAt { get; set; }
    public string DeactivatedByName { get; set; } = "";
    public string? Reason { get; set; }
}

public class GuardianStudentOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string DocumentId { get; set; } = "";
}
