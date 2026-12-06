using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Services.Implementations;

public class EnrollmentPlacementService : IEnrollmentPlacementService
{
    private readonly SchoolDbContext _context;

    public EnrollmentPlacementService(SchoolDbContext context)
    {
        _context = context;
    }

    public async Task<EnrollmentPlacementResult> PlaceAsync(EnrollmentPlacementRequest request)
    {
        if (request.StudentId == Guid.Empty || request.AcademicYearId == Guid.Empty)
            return EnrollmentPlacementResult.Fail("Debe indicar estudiante y año lectivo.");

        var existingTx = _context.Database.CurrentTransaction;
        var ownsTx = existingTx == null && _context.Database.IsRelational();
        var tx = existingTx;
        if (ownsTx)
            tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            await AcquireStudentYearLockAsync(request.StudentId, request.AcademicYearId);

            var year = await _context.AcademicYears
                .FirstOrDefaultAsync(y => y.Id == request.AcademicYearId);
            if (year == null)
                return await FailAndRollback(tx, ownsTx, "El año lectivo no existe.");

            var yearError = EnrollmentPlacementRules.ValidateDestinationYear(
                year.SchoolId, request.SchoolId, year.ClosedAt);
            if (yearError != null)
                return await FailAndRollback(tx, ownsTx, yearError);

            var student = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.StudentId);
            if (student == null)
                return await FailAndRollback(tx, ownsTx, "Estudiante no encontrado.");

            var studentError = EnrollmentPlacementRules.ValidateStudentScope(
                student.SchoolId, request.SchoolId, student.Role);
            if (studentError != null)
                return await FailAndRollback(tx, ownsTx, studentError);

            var grade = await _context.GradeLevels.FirstOrDefaultAsync(g => g.Id == request.GradeId);
            var group = await _context.Groups.Include(g => g.ShiftNavigation)
                .FirstOrDefaultAsync(g => g.Id == request.GroupId);
            if (grade == null || group == null)
                return await FailAndRollback(tx, ownsTx, "Grado o grupo no válido.");

            Shift? shift = null;
            var shiftId = request.ShiftId ?? group.ShiftId;
            if (shiftId.HasValue)
                shift = await _context.Shifts.FirstOrDefaultAsync(s => s.Id == shiftId.Value);

            var catalogError = EnrollmentPlacementRules.ValidateCatalogScope(
                grade.SchoolId, group.SchoolId, shift?.SchoolId, request.SchoolId, request.GradeId, request.GroupId);
            if (catalogError != null)
                return await FailAndRollback(tx, ownsTx, catalogError);

            if (!string.IsNullOrWhiteSpace(group.Grade) &&
                !string.Equals(group.Grade.Trim(), grade.Name.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return await FailAndRollback(tx, ownsTx, "El grupo no corresponde al grado seleccionado.");
            }

            var current = await _context.StudentAssignments
                .Where(sa => sa.StudentId == request.StudentId)
                .Select(sa => new EnrollmentActiveAssignment
                {
                    Id = sa.Id,
                    StudentId = sa.StudentId,
                    AcademicYearId = sa.AcademicYearId,
                    GradeId = sa.GradeId,
                    GroupId = sa.GroupId,
                    ShiftId = sa.ShiftId,
                    IsActive = sa.IsActive
                })
                .ToListAsync();

            var opError = EnrollmentPlacementRules.ValidateOperation(
                request.Operation, current, request.StudentId, request.AcademicYearId,
                request.GradeId, request.GroupId, shiftId);
            if (opError != null)
                return await FailAndRollback(tx, ownsTx, opError, duplicate: opError.Contains("ya tiene matrícula", StringComparison.OrdinalIgnoreCase)
                    || opError.Contains("ya está matriculado", StringComparison.OrdinalIgnoreCase)
                    || opError.Contains("ya está en ese grado", StringComparison.OrdinalIgnoreCase));

            if (request.Operation == EnrollmentOperation.ChangePlacement)
            {
                var toClose = EnrollmentPlacementRules.AssignmentsToCloseForChange(
                    current, request.StudentId, request.AcademicYearId);
                var now = DateTime.UtcNow;
                var rows = await _context.StudentAssignments
                    .Where(sa => toClose.Contains(sa.Id))
                    .ToListAsync();
                foreach (var row in rows)
                {
                    row.IsActive = false;
                    row.EndDate = now;
                }
            }

            var assignment = new StudentAssignment
            {
                Id = Guid.NewGuid(),
                StudentId = request.StudentId,
                GradeId = request.GradeId,
                GroupId = request.GroupId,
                ShiftId = shiftId,
                AcademicYearId = request.AcademicYearId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            _context.StudentAssignments.Add(assignment);
            await _context.SaveChangesAsync();
            if (ownsTx && tx != null)
                await tx.CommitAsync();

            var message = request.Operation switch
            {
                EnrollmentOperation.Renewal => "Renovación registrada. El historial del año de origen se conserva.",
                EnrollmentOperation.ChangePlacement => "Cambio de grupo o jornada registrado.",
                _ => "Matrícula registrada."
            };
            return EnrollmentPlacementResult.Ok(assignment.Id, message);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            if (ownsTx && tx != null)
                await tx.RollbackAsync();
            return EnrollmentPlacementResult.Fail(
                "El estudiante ya tiene una matrícula activa en ese año lectivo.",
                duplicate: true);
        }
        catch
        {
            if (ownsTx && tx != null)
                await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<List<EnrollmentRowDto>> ListAsync(
        Guid schoolId,
        Guid? academicYearId,
        Guid? gradeId,
        Guid? groupId,
        Guid? shiftId,
        string? search)
    {
        var students = _context.Users.AsNoTracking()
            .Where(u => u.SchoolId == schoolId
                && (u.Role.ToLower() == "estudiante" || u.Role.ToLower() == "student"));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            students = students.Where(u =>
                (u.Name + " " + (u.LastName ?? "")).ToLower().Contains(q)
                || (u.Email ?? "").ToLower().Contains(q)
                || (u.DocumentId ?? "").ToLower().Contains(q));
        }

        var studentList = await students
            .OrderBy(u => u.LastName).ThenBy(u => u.Name)
            .ToListAsync();

        var studentIds = studentList.Select(s => s.Id).ToList();
        var assignments = await _context.StudentAssignments.AsNoTracking()
            .Where(sa => studentIds.Contains(sa.StudentId) && sa.IsActive)
            .ToListAsync();

        if (academicYearId.HasValue)
            assignments = assignments.Where(sa => sa.AcademicYearId == academicYearId).ToList();

        var gradeIds = assignments.Select(a => a.GradeId).Distinct().ToList();
        var groupIds = assignments.Select(a => a.GroupId).Distinct().ToList();
        var shiftIds = assignments.Where(a => a.ShiftId.HasValue).Select(a => a.ShiftId!.Value).Distinct().ToList();
        var yearIds = assignments.Where(a => a.AcademicYearId.HasValue).Select(a => a.AcademicYearId!.Value).Distinct().ToList();

        var grades = await _context.GradeLevels.AsNoTracking()
            .Where(g => gradeIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id);
        var groups = await _context.Groups.AsNoTracking()
            .Where(g => groupIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id);
        var shifts = await _context.Shifts.AsNoTracking()
            .Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
        var years = await _context.AcademicYears.AsNoTracking()
            .Where(y => yearIds.Contains(y.Id)).ToDictionaryAsync(y => y.Id);

        var byStudent = assignments
            .GroupBy(a => a.StudentId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.CreatedAt).First());

        var rows = new List<EnrollmentRowDto>(studentList.Count);
        foreach (var student in studentList)
        {
            byStudent.TryGetValue(student.Id, out var sa);
            if (gradeId.HasValue && (sa == null || sa.GradeId != gradeId.Value))
                continue;
            if (groupId.HasValue && (sa == null || sa.GroupId != groupId.Value))
                continue;
            if (shiftId.HasValue)
            {
                var effectiveShift = sa?.ShiftId;
                if (effectiveShift != shiftId.Value)
                    continue;
            }

            string gradeName = "", groupName = "", shiftName = "", yearName = "";
            if (sa != null)
            {
                if (grades.TryGetValue(sa.GradeId, out var gr)) gradeName = gr.Name;
                if (groups.TryGetValue(sa.GroupId, out var gp)) groupName = gp.Name;
                if (sa.ShiftId.HasValue && shifts.TryGetValue(sa.ShiftId.Value, out var sh))
                    shiftName = sh.Name;
                else if (groups.TryGetValue(sa.GroupId, out var gp2) && !string.IsNullOrEmpty(gp2.Shift))
                    shiftName = gp2.Shift;
                if (sa.AcademicYearId.HasValue && years.TryGetValue(sa.AcademicYearId.Value, out var yr))
                    yearName = yr.Name;
            }

            rows.Add(new EnrollmentRowDto
            {
                StudentId = student.Id,
                FullName = $"{student.LastName}, {student.Name}".Trim(' ', ','),
                DocumentId = student.DocumentId ?? "",
                Email = student.Email ?? "",
                UserActive = string.Equals(student.Status, "active", StringComparison.OrdinalIgnoreCase),
                AssignmentId = sa?.Id,
                AcademicYearId = sa?.AcademicYearId,
                AcademicYearName = yearName,
                GradeId = sa?.GradeId,
                GradeName = gradeName,
                GroupId = sa?.GroupId,
                GroupName = groupName,
                ShiftId = sa?.ShiftId,
                ShiftName = shiftName,
                EnrolledInYear = sa != null,
                Status = sa != null ? "Matriculado" : "Sin matrícula"
            });
        }

        return rows;
    }

    public async Task<EnrollmentDetailDto?> GetDetailAsync(Guid schoolId, Guid studentId)
    {
        var student = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == studentId && u.SchoolId == schoolId);
        if (student == null)
            return null;

        var assignments = await _context.StudentAssignments.AsNoTracking()
            .Where(sa => sa.StudentId == studentId)
            .OrderByDescending(sa => sa.CreatedAt)
            .ToListAsync();

        var gradeIds = assignments.Select(a => a.GradeId).Distinct().ToList();
        var groupIds = assignments.Select(a => a.GroupId).Distinct().ToList();
        var shiftIds = assignments.Where(a => a.ShiftId.HasValue).Select(a => a.ShiftId!.Value).Distinct().ToList();
        var yearIds = assignments.Where(a => a.AcademicYearId.HasValue).Select(a => a.AcademicYearId!.Value).Distinct().ToList();

        var grades = await _context.GradeLevels.AsNoTracking()
            .Where(g => gradeIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id);
        var groups = await _context.Groups.AsNoTracking()
            .Where(g => groupIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id);
        var shifts = await _context.Shifts.AsNoTracking()
            .Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
        var years = await _context.AcademicYears.AsNoTracking()
            .Where(y => yearIds.Contains(y.Id)).ToDictionaryAsync(y => y.Id);

        var history = assignments.Select(sa =>
        {
            grades.TryGetValue(sa.GradeId, out var gr);
            groups.TryGetValue(sa.GroupId, out var gp);
            string shiftName = "";
            if (sa.ShiftId.HasValue && shifts.TryGetValue(sa.ShiftId.Value, out var sh))
                shiftName = sh.Name;
            else if (!string.IsNullOrEmpty(gp?.Shift))
                shiftName = gp.Shift;
            string yearName = sa.AcademicYearId.HasValue && years.TryGetValue(sa.AcademicYearId.Value, out var yr)
                ? yr.Name
                : "(sin año)";
            return new EnrollmentHistoryItemDto
            {
                AssignmentId = sa.Id,
                AcademicYearId = sa.AcademicYearId,
                AcademicYearName = yearName,
                GradeId = sa.GradeId,
                GradeName = gr?.Name ?? "?",
                GroupId = sa.GroupId,
                GroupName = gp?.Name ?? "?",
                ShiftId = sa.ShiftId,
                ShiftName = shiftName,
                IsActive = sa.IsActive,
                CreatedAt = sa.CreatedAt,
                EndDate = sa.EndDate
            };
        }).ToList();

        return new EnrollmentDetailDto
        {
            StudentId = student.Id,
            FullName = $"{student.Name} {student.LastName}".Trim(),
            DocumentId = student.DocumentId ?? "",
            Email = student.Email ?? "",
            History = history
        };
    }

    public async Task<List<object>> GetGroupOptionsAsync(Guid schoolId, Guid? gradeId)
    {
        var groups = _context.Groups.AsNoTracking()
            .Include(g => g.ShiftNavigation)
            .Where(g => g.SchoolId == schoolId);

        GradeLevel? grade = null;
        if (gradeId.HasValue)
        {
            grade = await _context.GradeLevels.AsNoTracking()
                .FirstOrDefaultAsync(g => g.Id == gradeId.Value && (g.SchoolId == null || g.SchoolId == schoolId));
            if (grade != null && !string.IsNullOrWhiteSpace(grade.Name))
            {
                var gradeName = grade.Name;
                groups = groups.Where(g => g.Grade == null || g.Grade == gradeName);
            }
        }

        var list = await groups.OrderBy(g => g.Name).ToListAsync();
        return list.Select(g => (object)new
        {
            id = g.Id,
            name = g.Name,
            grade = g.Grade,
            shiftId = g.ShiftId,
            shiftName = g.ShiftNavigation?.Name ?? g.Shift ?? "",
            display = $"{g.Name} · {(g.ShiftNavigation?.Name ?? g.Shift ?? "Sin jornada")}"
        }).ToList();
    }

    private async Task AcquireStudentYearLockAsync(Guid studentId, Guid yearId)
    {
        try
        {
            if (!_context.Database.IsRelational())
                return;
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtext({studentId.ToString()}), hashtext({yearId.ToString()}))");
        }
        catch (PostgresException)
        {
            // Entorno sin PostgreSQL (pruebas): continuar sin lock de base.
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        return ex.InnerException is PostgresException pg && pg.SqlState == "23505";
    }

    private static async Task<EnrollmentPlacementResult> FailAndRollback(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? tx, bool ownsTx, string message, bool duplicate = false)
    {
        if (ownsTx && tx != null)
            await tx.RollbackAsync();
        return EnrollmentPlacementResult.Fail(message, duplicate);
    }
}
