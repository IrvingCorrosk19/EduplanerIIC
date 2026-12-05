using Microsoft.EntityFrameworkCore;
using SchoolManager.Models;
using SchoolManager.Services.Interfaces;
using SchoolManager.ViewModels;

namespace SchoolManager.Services.Implementations;

public class RoleDashboardService : IRoleDashboardService
{
    private readonly SchoolDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ISuperAdminService _superAdmin;
    private readonly IMessagingService _messaging;

    public RoleDashboardService(
        SchoolDbContext db,
        ICurrentUserService currentUser,
        ISuperAdminService superAdmin,
        IMessagingService messaging)
    {
        _db = db;
        _currentUser = currentUser;
        _superAdmin = superAdmin;
        _messaging = messaging;
    }

    public async Task<RoleDashboardViewModel> GetAsync()
    {
        var user = await _currentUser.GetCurrentUserAsync();
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        var role = (user?.Role ?? await _currentUser.GetCurrentUserRoleAsync() ?? "").ToLowerInvariant();
        var vm = new RoleDashboardViewModel
        {
            Role = role,
            FullName = user == null ? "" : $"{user.Name} {user.LastName}".Trim(),
            SchoolName = school?.Name ?? "KronoSchool",
            SchoolLogoUrl = school?.LogoUrl
        };

        if (user != null)
        {
            try
            {
                var stats = await _messaging.GetStatsAsync(user.Id);
                vm.UnreadMessages = stats.Unread;
            }
            catch { vm.UnreadMessages = null; }
        }

        var schoolId = school?.Id ?? user?.SchoolId;

        if (role == "superadmin")
        {
            try
            {
                var stats = await _superAdmin.GetSystemStatsAsync();
                vm.Schools = stats.TotalEscuelas;
                vm.Users = stats.TotalUsuarios;
                vm.Students = stats.TotalEstudiantes;
                vm.Teachers = stats.TotalProfesores;
            }
            catch { }
        }
        else if (schoolId.HasValue)
        {
            var sid = schoolId.Value;
            vm.Students = await _db.Users.AsNoTracking().CountAsync(u =>
                u.SchoolId == sid && (u.Role == "student" || u.Role == "Student" || u.Role == "estudiante" || u.Role == "Estudiante"));
            vm.Teachers = await _db.Users.AsNoTracking().CountAsync(u =>
                u.SchoolId == sid && (u.Role == "teacher" || u.Role == "Teacher"));
            vm.Users = await _db.Users.AsNoTracking().CountAsync(u => u.SchoolId == sid);
            vm.Groups = await _db.Groups.AsNoTracking().CountAsync(g => g.SchoolId == sid);
        }

        if (schoolId.HasValue)
        {
            var year = await _db.AcademicYears.AsNoTracking()
                .Where(y => y.SchoolId == schoolId && y.IsActive)
                .OrderByDescending(y => y.StartDate)
                .FirstOrDefaultAsync();
            vm.AcademicYear = year?.Name;

            var tri = await _db.Trimesters.AsNoTracking()
                .Where(t => t.SchoolId == schoolId && t.IsActive)
                .OrderByDescending(t => t.Order)
                .FirstOrDefaultAsync();
            vm.TrimesterName = tri?.Name;
        }

        if (user != null && (role == "teacher" || role == "docente"))
        {
            vm.TeacherAssignments = await _db.TeacherAssignments.AsNoTracking()
                .CountAsync(t => t.TeacherId == user.Id);
            vm.CounselorGroups = await _db.CounselorAssignments.AsNoTracking()
                .CountAsync(c => c.UserId == user.Id && c.IsActive);
        }

        if (user != null && (role == "student" || role == "estudiante"))
        {
            vm.StudentSubjects = await _db.StudentAssignments.AsNoTracking()
                .CountAsync(s => s.StudentId == user.Id);
        }

        try
        {
            var logs = _db.AuditLogs.AsNoTracking().AsQueryable();
            if (schoolId.HasValue && role != "superadmin")
                logs = logs.Where(a => a.SchoolId == schoolId);
            vm.Recent = await logs
                .OrderByDescending(a => a.Timestamp)
                .Take(5)
                .Select(a => new DashboardActivityItem
                {
                    When = a.Timestamp.HasValue ? a.Timestamp.Value.ToString("dd/MM HH:mm") : "",
                    Text = ((a.UserName ?? "") + " " + (a.Action ?? "") + " " + (a.Resource ?? "")).Trim()
                })
                .ToListAsync();
        }
        catch
        {
            vm.Recent = new List<DashboardActivityItem>();
        }

        return vm;
    }
}
