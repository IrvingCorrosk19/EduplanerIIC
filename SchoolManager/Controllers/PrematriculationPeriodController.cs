using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Controllers;

[Authorize(Roles = "admin,superadmin")]
public class PrematriculationPeriodController : Controller
{
    private readonly IPrematriculationPeriodService _periodService;
    private readonly IAcademicYearService _academicYearService;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<PrematriculationPeriodController> _logger;

    public PrematriculationPeriodController(
        IPrematriculationPeriodService periodService,
        IAcademicYearService academicYearService,
        ICurrentUserService currentUserService,
        ILogger<PrematriculationPeriodController> logger)
    {
        _periodService = periodService;
        _academicYearService = academicYearService;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        if (school == null)
            return View(new List<PrematriculationPeriodDto>());
        ViewBag.Years = await _academicYearService.GetAllBySchoolAsync(school.Id);
        return View(await _periodService.GetAllAsync(school.Id));
    }

    [HttpGet]
    public IActionResult Create()
    {
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid academicYearId, DateTime startDate, DateTime endDate, int maxCapacityPerGroup, decimal requiredAmount)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        var user = await _currentUserService.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión no válida." });
        try
        {
            await _periodService.CreateAsync(new PrematriculationPeriod
            {
                SchoolId = school.Id,
                AcademicYearId = academicYearId,
                StartDate = DateTime.SpecifyKind(startDate.Date, DateTimeKind.Utc),
                EndDate = DateTime.SpecifyKind(endDate.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc),
                IsActive = true,
                MaxCapacityPerGroup = maxCapacityPerGroup > 0 ? maxCapacityPerGroup : 30,
                AutoAssignByShift = false,
                RequiredAmount = requiredAmount < 0 ? 0 : requiredAmount
            }, user.Id);
            return Json(new { success = true, message = "Período creado." });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo crear el período");
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(Guid id)
    {
        return await Run(id, (school, user) => _periodService.OpenAsync(school, id, user));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(Guid id)
    {
        return await Run(id, (school, user) => _periodService.CloseAsync(school, id, user));
    }

    private async Task<IActionResult> Run(Guid id, Func<Guid, Guid, Task> action)
    {
        var school = await _currentUserService.GetCurrentUserSchoolAsync();
        var user = await _currentUserService.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión no válida." });
        try
        {
            await action(school.Id, user.Id);
            return Json(new { success = true });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }
}
