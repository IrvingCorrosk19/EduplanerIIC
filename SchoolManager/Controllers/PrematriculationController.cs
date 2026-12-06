using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Controllers;

[Authorize]
public class PrematriculationController : Controller
{
    private readonly IPrematriculationService _prematriculationService;
    private readonly IPrematriculationPeriodService _periodService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IGradeLevelService _gradeLevelService;
    private readonly IGuardianLinkService _guardianLinks;
    private readonly IEnrollmentPlacementService _enrollment;
    private readonly IAcademicYearService _academicYearService;
    private readonly SchoolDbContext _context;
    private readonly ILogger<PrematriculationController> _logger;

    public PrematriculationController(
        IPrematriculationService prematriculationService,
        IPrematriculationPeriodService periodService,
        ICurrentUserService currentUserService,
        IGradeLevelService gradeLevelService,
        IGuardianLinkService guardianLinks,
        IEnrollmentPlacementService enrollment,
        IAcademicYearService academicYearService,
        SchoolDbContext context,
        ILogger<PrematriculationController> logger)
    {
        _prematriculationService = prematriculationService;
        _periodService = periodService;
        _currentUserService = currentUserService;
        _gradeLevelService = gradeLevelService;
        _guardianLinks = guardianLinks;
        _enrollment = enrollment;
        _academicYearService = academicYearService;
        _context = context;
        _logger = logger;
    }

    [Authorize(Roles = "acudiente,parent,student,estudiante")]
    public async Task<IActionResult> MyPrematriculations()
    {
        var user = await _currentUserService.GetCurrentUserAsync();
        if (user?.SchoolId == null)
            return Unauthorized();

        var role = (user.Role ?? "").ToLower();
        List<PrematriculationDto> rows;
        var linked = new List<GuardianStudentOptionDto>();
        if (role is "student" or "estudiante")
        {
            rows = await _prematriculationService.GetByStudentAsync(user.Id);
        }
        else
        {
            linked = await _guardianLinks.ListLinkedStudentsAsync(user.SchoolId.Value, user.Id);
            ViewBag.HasLinkedStudents = linked.Count > 0;
            ViewBag.LinkedStudents = linked;
            if (linked.Count == 0)
            {
                ViewBag.EmptyReason = "No tiene estudiantes asociados. Solicite a Secretaría el vínculo acudiente–estudiante.";
                return View(new List<PrematriculationDto>());
            }
            var ids = linked.Select(s => s.Id).ToHashSet();
            var all = await _prematriculationService.ListInboxAsync(user.SchoolId.Value, null, null, null, null);
            rows = all.Where(r => ids.Contains(r.StudentId)).ToList();
        }
        return View(rows);
    }

    [Authorize(Roles = "acudiente,parent,student,estudiante")]
    public async Task<IActionResult> Create()
    {
        var user = await _currentUserService.GetCurrentUserAsync();
        if (user?.SchoolId == null)
            return Unauthorized();

        var activePeriod = await _periodService.GetActivePeriodAsync(user.SchoolId.Value);
        if (activePeriod == null)
        {
            TempData["ErrorMessage"] = "El período de prematrícula no está disponible";
            return RedirectToAction(nameof(MyPrematriculations));
        }
        ViewBag.ActivePeriod = activePeriod;
        var role = (user.Role ?? "").ToLower();
        ViewBag.IsStudentUser = role is "student" or "estudiante";
        if (ViewBag.IsStudentUser)
        {
            ViewBag.Students = new[] { new GuardianStudentOptionDto { Id = user.Id, Name = $"{user.Name} {user.LastName}" } };
        }
        else
        {
            var linked = await _guardianLinks.ListLinkedStudentsAsync(user.SchoolId.Value, user.Id);
            ViewBag.Students = linked;
            if (linked.Count == 0)
            {
                ViewBag.EmptyReason = "No tiene estudiantes asociados.";
            }
        }
        ViewBag.Grades = await _context.GradeLevels.AsNoTracking()
            .Where(g => g.SchoolId == user.SchoolId)
            .OrderBy(g => g.Name)
            .ToListAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "acudiente,parent,student,estudiante")]
    public async Task<IActionResult> Create(PrematriculationCreateDto dto)
    {
        var user = await _currentUserService.GetCurrentUserAsync();
        if (user?.SchoolId == null)
            return Unauthorized();
        try
        {
            var role = (user.Role ?? "").ToLower();
            Guid? parentId = null;
            if (role is "student" or "estudiante")
            {
                if (dto.StudentId != user.Id)
                    throw new Exception("Solo puede solicitar prematrícula para su propia ficha.");
            }
            else
            {
                var linked = await _guardianLinks.IsLinkedAsync(user.SchoolId.Value, user.Id, dto.StudentId);
                if (!linked)
                    throw new Exception("El estudiante no está vinculado a su cuenta.");
                parentId = user.Id;
            }

            var period = await _periodService.GetActivePeriodAsync(user.SchoolId.Value)
                ?? throw new Exception("El período de prematrícula no está disponible");
            dto.PrematriculationPeriodId = period.Id;
            var created = await _prematriculationService.CreatePrematriculationAsync(dto, parentId);
            TempData["SuccessMessage"] = $"Solicitud registrada. Código: {created.PrematriculationCode}";
            return RedirectToAction(nameof(MyPrematriculations));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error al crear prematrícula");
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Create));
        }
    }

    [HttpGet]
    [Authorize(Roles = "acudiente,parent,student,estudiante,admin,secretaria,superadmin")]
    public async Task<IActionResult> GetAvailableGrades()
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        if (school == null)
            return Json(Array.Empty<object>());
        var grades = await _context.GradeLevels.AsNoTracking()
            .Where(g => g.SchoolId == school.Id)
            .OrderBy(g => g.Name)
            .Select(g => new { id = g.Id, name = g.Name })
            .ToListAsync();
        return Json(grades);
    }

    [HttpGet]
    [Authorize(Roles = "acudiente,parent,student,estudiante,admin,secretaria,superadmin")]
    public async Task<IActionResult> GetAvailableGroups(Guid? gradeId)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        if (school == null)
            return Unauthorized();
        var groups = await _enrollment.GetGroupOptionsAsync(school.Id, gradeId);
        return Json(groups);
    }

    [Authorize(Roles = "admin,secretaria")]
    public async Task<IActionResult> Index(Guid? yearId, Guid? periodId, string? status, string? q)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        if (school == null)
            return View(new List<PrematriculationDto>());

        var years = await _academicYearService.GetAllBySchoolAsync(school.Id);
        var periods = await _periodService.GetAllAsync(school.Id);
        var rows = await _prematriculationService.ListInboxAsync(school.Id, yearId, periodId, status, q);

        ViewBag.Years = years;
        ViewBag.Periods = periods;
        ViewBag.SelectedYearId = yearId;
        ViewBag.SelectedPeriodId = periodId;
        ViewBag.SelectedStatus = status ?? "";
        ViewBag.Search = q ?? "";
        ViewBag.Grades = await _context.GradeLevels.AsNoTracking()
            .Where(g => g.SchoolId == school.Id).OrderBy(g => g.Name).ToListAsync();
        ViewBag.Students = await _context.Users.AsNoTracking()
            .Where(u => u.SchoolId == school.Id && (u.Role.ToLower() == "estudiante" || u.Role.ToLower() == "student"))
            .OrderBy(u => u.LastName)
            .Select(u => new { u.Id, Name = u.Name + " " + u.LastName, u.DocumentId })
            .ToListAsync();
        ViewBag.OpenPeriods = periods.Where(p => p.IsPeriodActive).ToList();
        return View(rows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "admin,secretaria")]
    public async Task<IActionResult> StaffCreate(PrematriculationCreateDto dto)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        var user = await _currentUserService.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión no válida." });
        try
        {
            var student = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == dto.StudentId);
            if (student?.SchoolId != school.Id)
                return Json(new { success = false, message = "El estudiante no pertenece al colegio." });
            var created = await _prematriculationService.CreatePrematriculationAsync(dto, null);
            return Json(new { success = true, message = "Solicitud registrada.", code = created.PrematriculationCode });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "admin,secretaria")]
    public async Task<IActionResult> Approve(Guid id)
    {
        return await StaffAction(id, user => _prematriculationService.ApprovePrematriculationAsync(id, user.Id), "Solicitud aprobada.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "admin,secretaria")]
    public async Task<IActionResult> Reject(Guid id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Json(new { success = false, message = "Indique el motivo del rechazo." });
        return await StaffAction(id, user => _prematriculationService.RejectPrematriculationAsync(id, reason, user.Id), "Solicitud rechazada.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "admin,secretaria,acudiente,parent")]
    public async Task<IActionResult> Cancel(Guid id, string? reason)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        var user = await _currentUserService.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión no válida." });
        var row = await _prematriculationService.GetByIdAsync(id);
        if (row == null || row.SchoolId != school.Id)
            return Json(new { success = false, message = "Solicitud no encontrada." });
        var role = (user.Role ?? "").ToLower();
        if (GuardianLinkRules.IsGuardianRole(role))
        {
            var linked = await _guardianLinks.IsLinkedAsync(school.Id, user.Id, row.StudentId);
            if (!linked)
                return Json(new { success = false, message = "No autorizado." });
        }
        try
        {
            await _prematriculationService.CancelPrematriculationAsync(id, reason, user.Id);
            return Json(new { success = true, message = "Solicitud cancelada." });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "admin,secretaria")]
    public async Task<IActionResult> ConfirmMatriculation(Guid id)
    {
        var user = await _currentUserService.GetCurrentUserAsync();
        return await StaffAction(id, _ => _prematriculationService.ConfirmMatriculationAsync(id, user?.Id), "Matrícula confirmada.");
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        var user = await _currentUserService.GetCurrentUserAsync();
        if (school == null || user == null)
            return Unauthorized();
        var dto = await _prematriculationService.GetDetailDtoAsync(school.Id, id);
        if (dto == null)
            return NotFound();

        var role = (user.Role ?? "").ToLower();
        if (GuardianLinkRules.IsGuardianRole(role))
        {
            if (!await _guardianLinks.IsLinkedAsync(school.Id, user.Id, dto.StudentId))
                return NotFound();
        }
        else if (role is "student" or "estudiante")
        {
            if (dto.StudentId != user.Id)
                return NotFound();
        }
        else if (!GuardianLinkRules.IsStaffRole(role))
        {
            return Forbid();
        }

        var history = await _context.PrematriculationHistories.AsNoTracking()
            .Where(h => h.PrematriculationId == id)
            .OrderByDescending(h => h.ChangedAt)
            .ToListAsync();
        ViewBag.History = history;
        ViewBag.IsStaff = GuardianLinkRules.IsStaffRole(role);
        return View(dto);
    }

    [Authorize]
    public async Task<IActionResult> Certificate(Guid id)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        var user = await _currentUserService.GetCurrentUserAsync();
        if (school == null || user == null)
            return Unauthorized();
        var dto = await _prematriculationService.GetDetailDtoAsync(school.Id, id);
        if (dto == null || dto.Status != PrematriculationWorkflow.Matriculado)
            return NotFound();
        var role = (user.Role ?? "").ToLower();
        var allowed = GuardianLinkRules.IsStaffRole(role)
            || dto.StudentId == user.Id
            || await _guardianLinks.IsLinkedAsync(school.Id, user.Id, dto.StudentId);
        if (!allowed)
            return Forbid();
        var entity = await _prematriculationService.GetByIdAsync(id);
        return View(entity);
    }

    private async Task<IActionResult> StaffAction(Guid id, Func<User, Task> action, string ok)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        var user = await _currentUserService.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión no válida." });
        var row = await _prematriculationService.GetByIdAsync(id);
        if (row == null || row.SchoolId != school.Id)
            return Json(new { success = false, message = "Solicitud no encontrada." });
        try
        {
            await action(user);
            return Json(new { success = true, message = ok });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Acción de prematrícula {Id}", id);
            return Json(new { success = false, message = ex.Message });
        }
    }
}
