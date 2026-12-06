using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Controllers;

[Authorize(Roles = "admin,secretaria")]
public class GuardianLinkController : Controller
{
    private readonly IGuardianLinkService _links;
    private readonly ICurrentUserService _currentUser;
    private readonly SchoolDbContext _context;

    public GuardianLinkController(IGuardianLinkService links, ICurrentUserService currentUser, SchoolDbContext context)
    {
        _links = links;
        _currentUser = currentUser;
        _context = context;
    }

    public async Task<IActionResult> Index(string? q)
    {
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        if (school == null)
            return View(new List<GuardianStudentLinkDto>());
        var rows = await _links.ListAsync(school.Id, includeInactive: true);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim().ToLower();
            rows = rows.Where(r =>
                r.GuardianName.ToLower().Contains(s)
                || r.StudentName.ToLower().Contains(s)
                || r.StudentDocumentId.ToLower().Contains(s)
                || r.GuardianEmail.ToLower().Contains(s)).ToList();
        }
        ViewBag.Guardians = await _context.Users.AsNoTracking()
            .Where(u => u.SchoolId == school.Id && (u.Role.ToLower() == "acudiente" || u.Role.ToLower() == "parent"))
            .OrderBy(u => u.LastName)
            .Select(u => new { u.Id, Name = u.Name + " " + u.LastName })
            .ToListAsync();
        ViewBag.Students = await _context.Users.AsNoTracking()
            .Where(u => u.SchoolId == school.Id && (u.Role.ToLower() == "estudiante" || u.Role.ToLower() == "student"))
            .OrderBy(u => u.LastName)
            .Select(u => new { u.Id, Name = u.Name + " " + u.LastName, u.DocumentId })
            .ToListAsync();
        ViewBag.Search = q ?? "";
        return View(rows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Link(Guid guardianUserId, Guid studentUserId)
    {
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        var user = await _currentUser.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión no válida." });
        var result = await _links.LinkAsync(school.Id, guardianUserId, studentUserId, user.Id);
        return Json(new { success = result.Success, message = result.Message });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlink(Guid id, string? reason)
    {
        var school = await _currentUser.GetCurrentUserSchoolAsync();
        var user = await _currentUser.GetCurrentUserAsync();
        if (school == null || user == null)
            return Json(new { success = false, message = "Sesión no válida." });
        var result = await _links.UnlinkAsync(school.Id, id, user.Id, reason);
        return Json(new { success = result.Success, message = result.Message });
    }
}
