namespace SchoolManager.ViewModels;

public class RoleDashboardViewModel
{
    public string Role { get; set; } = "";
    public string FullName { get; set; } = "";
    public string SchoolName { get; set; } = "";
    public string? SchoolLogoUrl { get; set; }
    public string? AcademicYear { get; set; }
    public string? TrimesterName { get; set; }
    public int? Schools { get; set; }
    public int? Users { get; set; }
    public int? Students { get; set; }
    public int? Teachers { get; set; }
    public int? Groups { get; set; }
    public int? UnreadMessages { get; set; }
    public int? TeacherAssignments { get; set; }
    public int? CounselorGroups { get; set; }
    public int? StudentSubjects { get; set; }
    public List<DashboardActivityItem> Recent { get; set; } = new();
}

public class DashboardActivityItem
{
    public string When { get; set; } = "";
    public string Text { get; set; } = "";
}
