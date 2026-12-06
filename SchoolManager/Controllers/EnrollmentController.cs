using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Controllers;

[Authorize(Roles = "admin,secretaria")]
public class EnrollmentController : Controller
{
    private readonly IEnrollmentPlacementService _enrollment;
    private readonly IAcademicYearService _academicYearService;
    private readonly ICurrentUserService _currentUserService;
    private readonly SchoolDbContext _context;

    public EnrollmentController(
        IEnrollmentPlacementService enrollment,
        IAcademicYearService academicYearService,
        ICurrentUserService currentUserService,
        SchoolDbContext context)
    {
        _enrollment = enrollment;
        _academicYearService = academicYearService;
        _currentUserService = currentUserService;
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index(Guid? yearId, Guid? gradeId, Guid? groupId, Guid? shiftId, string? q)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        if (school == null)
            return View(new List<EnrollmentRowDto>());

        var years = await _academicYearService.GetAllBySchoolAsync(school.Id);
        var active = years.FirstOrDefault(y => y.IsActive && y.ClosedAt == null);
        var selectedYear = yearId ?? active?.Id;

        var rows = await _enrollment.ListAsync(school.Id, selectedYear, gradeId, groupId, shiftId, q);

        ViewData["Title"] = "Matrícula";
        ViewBag.Years = years;
        ViewBag.SelectedYearId = selectedYear;
        ViewBag.Grades = await _context.GradeLevels.AsNoTracking()
            .Where(g => g.SchoolId == school.Id)
            .OrderBy(g => g.Name)
            .ToListAsync();
        ViewBag.Groups = await _context.Groups.AsNoTracking()
            .Where(g => g.SchoolId == school.Id)
            .OrderBy(g => g.Name)
            .ToListAsync();
        ViewBag.Shifts = await _context.Shifts.AsNoTracking()
            .Where(s => s.SchoolId == school.Id && s.IsActive)
            .OrderBy(s => s.DisplayOrder)
            .ToListAsync();
        ViewBag.FilterGradeId = gradeId;
        ViewBag.FilterGroupId = groupId;
        ViewBag.FilterShiftId = shiftId;
        ViewBag.Search = q ?? "";
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        if (school == null)
            return NotFound();

        var detail = await _enrollment.GetDetailAsync(school.Id, id);
        if (detail == null)
            return NotFound();

        ViewData["Title"] = "Historial de matrícula";
        return View(detail);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Place(
        Guid studentId,
        Guid academicYearId,
        Guid gradeId,
        Guid groupId,
        Guid? shiftId,
        string operation)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        var user = await _currentUserService.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión no válida." });

        if (!Enum.TryParse<EnrollmentOperation>(operation, true, out var op))
            return Json(new { success = false, message = "Operación no reconocida." });

        var result = await _enrollment.PlaceAsync(new EnrollmentPlacementRequest
        {
            SchoolId = school.Id,
            StudentId = studentId,
            AcademicYearId = academicYearId,
            GradeId = gradeId,
            GroupId = groupId,
            ShiftId = shiftId,
            Operation = op,
            OperatorUserId = user.Id
        });

        return Json(new { success = result.Success, message = result.Message, duplicate = result.DuplicateRejected });
    }

    [HttpGet]
    public async Task<IActionResult> Groups(Guid? gradeId)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        if (school == null)
            return Json(Array.Empty<object>());
        var options = await _enrollment.GetGroupOptionsAsync(school.Id, gradeId);
        return Json(options);
    }

    [HttpGet]
    public async Task<IActionResult> Students(string? q)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        if (school == null)
            return Json(Array.Empty<object>());

        var query = _context.Users.AsNoTracking()
            .Where(u => u.SchoolId == school.Id
                && (u.Role.ToLower() == "estudiante" || u.Role.ToLower() == "student"));

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(u =>
                (u.Name + " " + (u.LastName ?? "")).ToLower().Contains(term)
                || (u.DocumentId ?? "").ToLower().Contains(term)
                || (u.Email ?? "").ToLower().Contains(term));
        }

        var list = await query
            .OrderBy(u => u.LastName).ThenBy(u => u.Name)
            .Take(80)
            .Select(u => new
            {
                id = u.Id,
                name = ((u.LastName ?? "") + ", " + u.Name).Trim(' ', ','),
                document = u.DocumentId,
                email = u.Email
            })
            .ToListAsync();
        return Json(list);
    }
}
