using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Services.Implementations;

public class GuardianLinkService : IGuardianLinkService
{
    private readonly SchoolDbContext _context;

    public GuardianLinkService(SchoolDbContext context)
    {
        _context = context;
    }

    public async Task<List<GuardianStudentLinkDto>> ListAsync(Guid schoolId, bool includeInactive = false)
    {
        var query = _context.GuardianStudentLinks.AsNoTracking()
            .Where(l => l.SchoolId == schoolId);
        if (!includeInactive)
            query = query.Where(l => l.IsActive);

        var rows = await query
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();

        var userIds = rows.SelectMany(r => new[] { r.GuardianUserId, r.StudentUserId, r.CreatedBy ?? Guid.Empty, r.DeactivatedBy ?? Guid.Empty })
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        var users = await _context.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id);

        return rows.Select(r =>
        {
            users.TryGetValue(r.GuardianUserId, out var g);
            users.TryGetValue(r.StudentUserId, out var s);
            users.TryGetValue(r.CreatedBy ?? Guid.Empty, out var c);
            users.TryGetValue(r.DeactivatedBy ?? Guid.Empty, out var d);
            return new GuardianStudentLinkDto
            {
                Id = r.Id,
                SchoolId = r.SchoolId,
                GuardianUserId = r.GuardianUserId,
                GuardianName = g == null ? "" : $"{g.Name} {g.LastName}".Trim(),
                GuardianEmail = g?.Email ?? "",
                StudentUserId = r.StudentUserId,
                StudentName = s == null ? "" : $"{s.Name} {s.LastName}".Trim(),
                StudentDocumentId = s?.DocumentId ?? "",
                IsActive = r.IsActive,
                CreatedAt = r.CreatedAt,
                CreatedByName = c == null ? "" : $"{c.Name} {c.LastName}".Trim(),
                DeactivatedAt = r.DeactivatedAt,
                DeactivatedByName = d == null ? "" : $"{d.Name} {d.LastName}".Trim(),
                Reason = r.Reason
            };
        }).ToList();
    }

    public async Task<List<GuardianStudentOptionDto>> ListLinkedStudentsAsync(Guid schoolId, Guid guardianUserId)
    {
        var ids = await _context.GuardianStudentLinks.AsNoTracking()
            .Where(l => l.SchoolId == schoolId && l.GuardianUserId == guardianUserId && l.IsActive)
            .Select(l => l.StudentUserId)
            .ToListAsync();

        return await _context.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id) && u.SchoolId == schoolId)
            .OrderBy(u => u.LastName).ThenBy(u => u.Name)
            .Select(u => new GuardianStudentOptionDto
            {
                Id = u.Id,
                Name = (u.Name + " " + u.LastName).Trim(),
                DocumentId = u.DocumentId ?? ""
            })
            .ToListAsync();
    }

    public Task<bool> IsLinkedAsync(Guid schoolId, Guid guardianUserId, Guid studentUserId) =>
        _context.GuardianStudentLinks.AsNoTracking().AnyAsync(l =>
            l.SchoolId == schoolId
            && l.GuardianUserId == guardianUserId
            && l.StudentUserId == studentUserId
            && l.IsActive);

    public async Task<(bool Success, string Message, Guid? Id)> LinkAsync(
        Guid schoolId, Guid guardianUserId, Guid studentUserId, Guid operatorUserId)
    {
        var guardian = await _context.Users.FirstOrDefaultAsync(u => u.Id == guardianUserId);
        var student = await _context.Users.FirstOrDefaultAsync(u => u.Id == studentUserId);
        var error = GuardianLinkRules.ValidatePair(
            schoolId, guardian?.SchoolId, guardian?.Role, student?.SchoolId, student?.Role);
        if (error != null)
            return (false, error, null);

        var existing = await _context.GuardianStudentLinks
            .FirstOrDefaultAsync(l => l.SchoolId == schoolId
                && l.GuardianUserId == guardianUserId
                && l.StudentUserId == studentUserId);
        if (existing != null)
        {
            if (existing.IsActive)
                return (false, "El vínculo ya existe.", existing.Id);
            existing.IsActive = true;
            existing.DeactivatedAt = null;
            existing.DeactivatedBy = null;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = operatorUserId;
            existing.Reason = "Reactivado";
            await _context.SaveChangesAsync();
            return (true, "Vínculo reactivado.", existing.Id);
        }

        var link = new GuardianStudentLink
        {
            Id = Guid.NewGuid(),
            SchoolId = schoolId,
            GuardianUserId = guardianUserId,
            StudentUserId = studentUserId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = operatorUserId
        };
        _context.GuardianStudentLinks.Add(link);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == "23505")
        {
            return (false, "El vínculo ya existe.", null);
        }
        return (true, "Vínculo registrado.", link.Id);
    }

    public async Task<(bool Success, string Message)> UnlinkAsync(
        Guid schoolId, Guid linkId, Guid operatorUserId, string? reason)
    {
        var link = await _context.GuardianStudentLinks
            .FirstOrDefaultAsync(l => l.Id == linkId && l.SchoolId == schoolId);
        if (link == null)
            return (false, "Vínculo no encontrado.");
        if (!link.IsActive)
            return (false, "El vínculo ya está inactivo.");
        link.IsActive = false;
        link.DeactivatedAt = DateTime.UtcNow;
        link.DeactivatedBy = operatorUserId;
        link.UpdatedAt = DateTime.UtcNow;
        link.UpdatedBy = operatorUserId;
        link.Reason = string.IsNullOrWhiteSpace(reason) ? "Baja" : reason.Trim();
        await _context.SaveChangesAsync();
        return (true, "Vínculo desactivado.");
    }
}
