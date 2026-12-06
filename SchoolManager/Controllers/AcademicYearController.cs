using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Controllers;

[Authorize(Roles = "admin,superadmin")]
public class AcademicYearController : Controller
{
    private readonly IAcademicYearService _academicYearService;
    private readonly ICurrentUserService _currentUserService;
    private readonly SchoolDbContext _context;

    public AcademicYearController(
        IAcademicYearService academicYearService,
        ICurrentUserService currentUserService,
        SchoolDbContext context)
    {
        _academicYearService = academicYearService;
        _currentUserService = currentUserService;
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var school = await RequireSchool();
        if (school == null)
            return View(new List<AcademicYearRowDto>());

        var years = await _academicYearService.GetAllBySchoolAsync(school.Id);
        var counts = await _context.StudentAssignments
            .Where(sa => sa.IsActive && sa.AcademicYearId != null)
            .GroupBy(sa => sa.AcademicYearId!.Value)
            .Select(g => new { YearId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.YearId, x => x.Count);

        var rows = years.Select(y => new AcademicYearRowDto
        {
            Id = y.Id,
            Name = y.Name,
            Description = y.Description,
            StartDate = y.StartDate,
            EndDate = y.EndDate,
            IsActive = y.IsActive,
            ClosedAt = y.ClosedAt,
            Status = AcademicYearRules.StatusLabel(y.IsActive, y.ClosedAt),
            ActiveEnrollments = counts.TryGetValue(y.Id, out var n) ? n : 0
        }).ToList();

        ViewData["Title"] = "Año lectivo";
        ViewBag.SchoolName = school.Name;
        return View(rows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name, DateTime startDate, DateTime endDate, string? description)
    {
        var school = await RequireSchool();
        if (school == null)
            return Json(new { success = false, message = "No hay colegio asociado a la sesión." });

        var user = await _currentUserService.GetCurrentUserAsync();
        try
        {
            var year = await _academicYearService.CreatePlannedAsync(
                school.Id, name, startDate, endDate, description, user?.Id);
            return Json(new
            {
                success = true,
                message = "Año lectivo preparado. El año activo no se modificó.",
                id = year.Id
            });
        }
        catch (InvalidOperationException ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(Guid id)
    {
        var school = await RequireSchool();
        if (school == null)
            return Json(new { success = false, message = "No hay colegio asociado a la sesión." });

        var user = await _currentUserService.GetCurrentUserAsync();
        try
        {
            await _academicYearService.ActivateAsync(school.Id, id, user?.Id);
            return Json(new { success = true, message = "Año lectivo activado. Las matrículas y notas no se movieron." });
        }
        catch (InvalidOperationException ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(Guid id)
    {
        var school = await RequireSchool();
        if (school == null)
            return Json(new { success = false, message = "No hay colegio asociado a la sesión." });

        var user = await _currentUserService.GetCurrentUserAsync();
        try
        {
            await _academicYearService.CloseAsync(school.Id, id, user?.Id);
            return Json(new { success = true, message = "Año lectivo cerrado. El historial de estudiantes se conserva." });
        }
        catch (InvalidOperationException ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    private Task<School?> RequireSchool() => _currentUserService.GetCurrentUserSchoolAsync();
}
