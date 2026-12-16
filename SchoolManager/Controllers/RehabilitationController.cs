using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolManager.Models;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Controllers;

[Authorize(Roles = "admin,superadmin,secretaria,director,teacher")]
public class RehabilitationController : Controller
{
    private readonly IRehabilitationService _service;
    private readonly ICurrentUserService _currentUser;
    private readonly IAcademicYearService _years;

    public RehabilitationController(
        IRehabilitationService service,
        ICurrentUserService currentUser,
        IAcademicYearService years)
    {
        _service = service;
        _currentUser = currentUser;
        _years = years;
    }

    [HttpGet]
    public async Task<IActionResult> Index(Guid? yearId)
    {
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        if (school == null)
            return View(new RehabilitationPage());
        var years = await _years.GetAllBySchoolAsync(school.Id);
        var selected = yearId ?? years.FirstOrDefault(y => y.IsActive)?.Id ?? years.FirstOrDefault()?.Id ?? Guid.Empty;
        var page = new RehabilitationPage { Years = years, YearId = selected, CanConfigure = CanConfigure(), CanEdit = CanEdit() };
        if (selected != Guid.Empty)
        {
            page.Editor = await _service.EditorAsync(school.Id, selected);
            page.Students = await _service.PreviewAsync(school.Id, selected);
        }
        ViewData["Title"] = "Rehabilitación";
        return View(page);
    }

    [HttpGet]
    public async Task<IActionResult> Report(Guid yearId)
    {
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        if (school == null)
            return NotFound();
        ViewData["Title"] = "Reporte de rehabilitación";
        ViewBag.YearId = yearId;
        return View(await _service.GradeReportAsync(school.Id, yearId));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDraft(RehabDraft draft)
    {
        if (!CanConfigure())
            return Forbid();
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        var user = await _currentUser.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión sin colegio." });
        try
        {
            var policy = await _service.SaveDraftAsync(school.Id, user.Id, draft);
            return Json(new { success = true, message = $"Borrador versión {policy.Version} guardado. No queda activo.", id = policy.Id });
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
        if (!CanConfigure())
            return Forbid();
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        var user = await _currentUser.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión sin colegio." });
        try
        {
            await _service.ActivateAsync(school.Id, user.Id, id);
            return Json(new { success = true, message = "Política activada para este colegio y año." });
        }
        catch (InvalidOperationException ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(Guid yearId, Guid studentId)
    {
        if (!CanEdit())
            return Forbid();
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        var user = await _currentUser.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión sin colegio." });
        try
        {
            var id = await _service.OpenAsync(school.Id, user.Id, yearId, studentId);
            return Json(new { success = true, id });
        }
        catch (InvalidOperationException ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Case(Guid id)
    {
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        if (school == null)
            return NotFound();
        var view = await _service.CaseAsync(school.Id, id);
        if (view == null)
            return NotFound();
        view.CanEdit = CanEdit();
        view.CanValidate = CanValidate();
        ViewData["Title"] = "Expediente de rehabilitación";
        return View(view);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Attempt(Guid subjectLineId, decimal score, int expectedVersion)
    {
        if (!CanEdit())
            return Forbid();
        var actor = await Actor();
        if (actor == null)
            return Json(new { success = false, message = "Sesión sin colegio." });
        return await Run(() => _service.RecordAttemptAsync(actor.Value.SchoolId, actor.Value.UserId, subjectLineId, score, expectedVersion));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Correct(Guid attemptId, decimal score, string reason, int expectedVersion)
    {
        if (!CanEdit())
            return Forbid();
        var actor = await Actor();
        if (actor == null)
            return Json(new { success = false, message = "Sesión sin colegio." });
        return await Run(() => _service.CorrectAttemptAsync(actor.Value.SchoolId, actor.Value.UserId, attemptId, score, reason, expectedVersion));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ValidateTrimester(Guid caseId, string subjectName, string trimester, decimal officialGrade, string reason)
    {
        if (!CanValidate())
            return Forbid();
        var actor = await Actor();
        if (actor == null)
            return Json(new { success = false, message = "Sesión sin colegio." });
        return await Run(() => _service.ValidateTrimesterAsync(actor.Value.SchoolId, actor.Value.UserId, caseId, subjectName, trimester, officialGrade, reason));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordOfficialYear(Guid caseId, int expectedVersion)
    {
        if (!CanValidate())
            return Forbid();
        var actor = await Actor();
        if (actor == null)
            return Json(new { success = false, message = "Sesión sin colegio." });
        return await Run(() => _service.RecordOfficialYearAsync(actor.Value.SchoolId, actor.Value.UserId, caseId, expectedVersion));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(Guid caseId, int expectedVersion)
    {
        if (!CanEdit())
            return Forbid();
        var actor = await Actor();
        if (actor == null)
            return Json(new { success = false, message = "Sesión sin colegio." });
        return await Run(() => _service.CloseAsync(actor.Value.SchoolId, actor.Value.UserId, caseId, expectedVersion));
    }

    private async Task<IActionResult> Run(Func<Task> action)
    {
        try
        {
            await action();
            return Json(new { success = true });
        }
        catch (InvalidOperationException ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    private async Task<(Guid SchoolId, Guid UserId)?> Actor()
    {
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        var user = await _currentUser.GetCurrentUserAsync();
        if (school == null || user == null)
            return null;
        return (school.Id, user.Id);
    }

    private bool CanConfigure()
    {
        var role = User.IsInRole("admin") || User.IsInRole("superadmin");
        return role;
    }

    private bool CanEdit() =>
        User.IsInRole("admin") || User.IsInRole("superadmin") || User.IsInRole("secretaria") || User.IsInRole("teacher");

    private bool CanValidate() =>
        User.IsInRole("admin") || User.IsInRole("superadmin") || User.IsInRole("director");
}

public class RehabilitationPage
{
    public List<AcademicYear> Years { get; set; } = [];
    public Guid YearId { get; set; }
    public bool CanConfigure { get; set; }
    public bool CanEdit { get; set; }
    public RehabilitationEditor? Editor { get; set; }
    public IReadOnlyList<RehabStudentRow> Students { get; set; } = [];
}
