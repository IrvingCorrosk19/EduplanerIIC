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
    private readonly ITimeZoneService? _schoolClock;
    private readonly IRehabilitationGate? _rehabilitation;

    public EnrollmentPlacementService(SchoolDbContext context, ITimeZoneService? schoolClock = null, IRehabilitationGate? rehabilitation = null)
    {
        _context = context;
        _schoolClock = schoolClock;
        _rehabilitation = rehabilitation;
    }

    private DateOnly SchoolToday() =>
        _schoolClock?.Today() ?? SchoolClock.LocalToday(TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("America/Panama"));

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

            if (request.Operation == EnrollmentOperation.Renewal && _rehabilitation != null)
            {
                var rehabError = await RenewalRehabErrorAsync(request.SchoolId, request.StudentId, request.AcademicYearId, grade.Name);
                if (rehabError != null)
                    return await FailAndRollback(tx, ownsTx, rehabError);
            }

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

            DateTime? effective = null;
            List<StudentAssignment> closedRows = new();
            if (request.Operation == EnrollmentOperation.ChangePlacement)
            {
                if (string.IsNullOrWhiteSpace(request.Reason))
                    return await FailAndRollback(tx, ownsTx, "Indique el motivo del cambio.");
                if (request.EffectiveOn == null)
                    return await FailAndRollback(tx, ownsTx, "Indique la fecha efectiva.");

                effective = DateTime.SpecifyKind(request.EffectiveOn.Value.Date, DateTimeKind.Utc);
                var previousEnds = await _context.StudentAssignments.AsNoTracking()
                    .Where(sa => sa.StudentId == request.StudentId
                        && sa.AcademicYearId == request.AcademicYearId
                        && sa.EndDate != null)
                    .Select(sa => sa.EndDate!.Value)
                    .ToListAsync();
                if (previousEnds.Count > 0 && effective.Value.Date < previousEnds.Max().Date)
                {
                    return await FailAndRollback(
                        tx, ownsTx,
                        "La fecha efectiva no puede ser anterior al inicio del grupo vigente.");
                }
                var toClose = EnrollmentPlacementRules.AssignmentsToCloseForChange(
                    current, request.StudentId, request.AcademicYearId);
                closedRows = await _context.StudentAssignments
                    .Where(sa => toClose.Contains(sa.Id))
                    .ToListAsync();
                foreach (var row in closedRows)
                {
                    row.IsActive = false;
                    row.EndDate = effective;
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
                CreatedAt = effective ?? DateTime.UtcNow
            };
            _context.StudentAssignments.Add(assignment);
            if (request.Operation == EnrollmentOperation.ChangePlacement && effective.HasValue)
            {
                var origin = closedRows.FirstOrDefault();
                var originGrade = origin == null
                    ? ""
                    : await _context.GradeLevels.AsNoTracking()
                        .Where(g => g.Id == origin.GradeId)
                        .Select(g => g.Name)
                        .FirstOrDefaultAsync() ?? "";
                var originGroup = origin == null
                    ? ""
                    : await _context.Groups.AsNoTracking()
                        .Where(g => g.Id == origin.GroupId)
                        .Select(g => g.Name)
                        .FirstOrDefaultAsync() ?? "";
                var originLabel = $"{originGrade} {originGroup}".Trim();
                var destLabel = $"{grade.Name} {group.Name}".Trim();
                _context.EnrollmentEvents.Add(new EnrollmentEvent
                {
                    Id = Guid.NewGuid(),
                    SchoolId = request.SchoolId,
                    StudentId = request.StudentId,
                    AcademicYearId = request.AcademicYearId,
                    AssignmentId = assignment.Id,
                    EventType = "ChangePlacement",
                    Reason = $"{originLabel} → {destLabel}. {request.Reason.Trim()}",
                    EffectiveOn = effective,
                    OperatorUserId = request.OperatorUserId,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else if (request.Operation == EnrollmentOperation.Renewal)
            {
                _context.EnrollmentEvents.Add(new EnrollmentEvent
                {
                    Id = Guid.NewGuid(),
                    SchoolId = request.SchoolId,
                    StudentId = request.StudentId,
                    AcademicYearId = request.AcademicYearId,
                    AssignmentId = assignment.Id,
                    EventType = "Renewal",
                    Reason = $"{grade.Name} {group.Name}. {(request.Reason ?? "").Trim()}",
                    EffectiveOn = effective,
                    OperatorUserId = request.OperatorUserId,
                    CreatedAt = DateTime.UtcNow
                });
            }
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
            .Where(sa => studentIds.Contains(sa.StudentId))
            .ToListAsync();

        if (academicYearId.HasValue)
            assignments = assignments.Where(sa => sa.AcademicYearId == academicYearId).ToList();
        else
            assignments = assignments.Where(sa => sa.IsActive).ToList();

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

        var today = SchoolToday();
        var inForceIds = new HashSet<Guid>();
        var byStudent = assignments
            .GroupBy(a => a.StudentId)
            .ToDictionary(g => g.Key, g =>
            {
                var picked = EnrollmentWindow.Pick(g, a => a.EndDate, today);
                if (picked != null)
                    inForceIds.Add(picked.Id);
                return picked ?? g
                    .OrderByDescending(a => a.IsActive)
                    .ThenByDescending(a => a.CreatedAt)
                    .First();
            });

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
                EnrolledInYear = sa != null && (inForceIds.Contains(sa.Id) || (sa.IsActive && sa.EndDate == null)),
                Status = sa == null
                    ? "Sin matrícula"
                    : inForceIds.Contains(sa.Id) || (sa.IsActive && sa.EndDate == null) ? "Matriculado" : "Retirado",
                EndDate = sa?.EndDate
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

        var historyToday = SchoolToday();
        var historyOrder = assignments.OrderBy(sa => sa.EndDate ?? DateTime.MaxValue).ThenBy(sa => sa.CreatedAt).ToList();
        var history = historyOrder.Select((sa, index) =>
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
            var previousEnd = EnrollmentWindow.PreviousEnd(historyOrder, index, row => row.EndDate);
            DateOnly? end = sa.EndDate.HasValue ? DateOnly.FromDateTime(sa.EndDate.Value) : null;
            var inForce = EnrollmentWindow.Contains(previousEnd, end, historyToday);
            var scheduled = !inForce && previousEnd.HasValue && historyToday < previousEnd.Value;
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
                IsActive = inForce,
                Status = inForce ? "Activa" : scheduled ? "Programada" : "Historial",
                CreatedAt = sa.CreatedAt,
                EndDate = sa.EndDate
            };
        }).ToList();

        var events = await _context.EnrollmentEvents.AsNoTracking()
            .Where(e => e.SchoolId == schoolId && e.StudentId == studentId)
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync();
        var operatorIds = events.Where(e => e.OperatorUserId.HasValue).Select(e => e.OperatorUserId!.Value).Distinct().ToList();
        var operators = operatorIds.Count == 0
            ? new Dictionary<Guid, User>()
            : await _context.Users.AsNoTracking()
                .Where(u => operatorIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id);
        var eventYearIds = events.Where(e => e.AcademicYearId.HasValue).Select(e => e.AcademicYearId!.Value).Distinct().ToList();
        foreach (var yid in eventYearIds)
        {
            if (!years.ContainsKey(yid))
            {
                var extra = await _context.AcademicYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == yid);
                if (extra != null)
                    years[yid] = extra;
            }
        }

        var movements = events.Select(e =>
        {
            operators.TryGetValue(e.OperatorUserId ?? Guid.Empty, out var op);
            string yearName = e.AcademicYearId.HasValue && years.TryGetValue(e.AcademicYearId.Value, out var yr)
                ? yr.Name
                : "";
            return new EnrollmentMovementDto
            {
                Id = e.Id,
                EventType = e.EventType,
                EventLabel = EventLabel(e.EventType),
                Reason = e.Reason,
                EffectiveOn = e.EffectiveOn,
                OperatorName = op == null ? "" : $"{op.Name} {op.LastName}".Trim(),
                CreatedAt = e.CreatedAt,
                AcademicYearId = e.AcademicYearId,
                AcademicYearName = yearName
            };
        }).ToList();

        var rawScores = await _context.StudentActivityScores.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.Score != null)
            .OrderBy(s => s.CreatedAt)
            .ToListAsync();
        var activityIds = rawScores.Select(s => s.ActivityId).Distinct().ToList();
        var activities = activityIds.Count == 0
            ? new Dictionary<Guid, Activity>()
            : await _context.Activities.AsNoTracking()
                .Where(a => activityIds.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id);
        var subjectIds = activities.Values.Where(a => a.SubjectId.HasValue).Select(a => a.SubjectId!.Value).Distinct().ToList();
        var subjects = subjectIds.Count == 0
            ? new Dictionary<Guid, Subject>()
            : await _context.Subjects.AsNoTracking()
                .Where(s => subjectIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id);
        var scoreGroupIds = activities.Values.Where(a => a.GroupId.HasValue).Select(a => a.GroupId!.Value).Distinct().ToList();
        var scoreGroups = scoreGroupIds.Count == 0
            ? new Dictionary<Guid, Group>()
            : await _context.Groups.AsNoTracking()
                .Where(g => scoreGroupIds.Contains(g.Id))
                .ToDictionaryAsync(g => g.Id);
        var scoreYearIds = rawScores.Where(s => s.AcademicYearId.HasValue).Select(s => s.AcademicYearId!.Value).Distinct().ToList();
        foreach (var yid in scoreYearIds)
        {
            if (!years.ContainsKey(yid))
            {
                var extra = await _context.AcademicYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == yid);
                if (extra != null)
                    years[yid] = extra;
            }
        }
        var scores = rawScores
            .GroupBy(s => s.ActivityId)
            .Select(g => g.Last())
            .Select(s =>
        {
            activities.TryGetValue(s.ActivityId, out var act);
            Subject? sub = null;
            if (act?.SubjectId is Guid sid)
                subjects.TryGetValue(sid, out sub);
            Group? scoreGroup = null;
            if (act?.GroupId is Guid gid)
                scoreGroups.TryGetValue(gid, out scoreGroup);
            string yearName = s.AcademicYearId.HasValue && years.TryGetValue(s.AcademicYearId.Value, out var yr)
                ? yr.Name
                : "";
            return new EnrollmentScoreRowDto
            {
                AcademicYearName = yearName,
                SubjectName = sub?.Name ?? "",
                ActivityName = act?.Name ?? "",
                GroupName = scoreGroup?.Name ?? "",
                Score = s.Score
            };
        }).ToList();

        var rawAttendance = await _context.Attendances.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.Date)
            .Take(50)
            .ToListAsync();
        var attSubjectIds = rawAttendance.Where(a => a.SubjectId.HasValue).Select(a => a.SubjectId!.Value).Distinct().ToList();
        foreach (var sid in attSubjectIds)
        {
            if (!subjects.ContainsKey(sid))
            {
                var extra = await _context.Subjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sid);
                if (extra != null)
                    subjects[sid] = extra;
            }
        }
        var attYearIds = rawAttendance.Where(a => a.AcademicYearId.HasValue).Select(a => a.AcademicYearId!.Value).Distinct().ToList();
        foreach (var yid in attYearIds)
        {
            if (!years.ContainsKey(yid))
            {
                var extra = await _context.AcademicYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == yid);
                if (extra != null)
                    years[yid] = extra;
            }
        }
        var attGroupIds = rawAttendance.Where(a => a.GroupId.HasValue).Select(a => a.GroupId!.Value).Distinct().ToList();
        foreach (var gid in attGroupIds)
        {
            if (!groups.ContainsKey(gid))
            {
                var extraGroup = await _context.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == gid);
                if (extraGroup != null)
                    groups[gid] = extraGroup;
            }
        }
        var attendance = rawAttendance.Select(a =>
        {
            Subject? sub = null;
            if (a.SubjectId.HasValue)
                subjects.TryGetValue(a.SubjectId.Value, out sub);
            Group? attGroup = null;
            if (a.GroupId.HasValue)
                groups.TryGetValue(a.GroupId.Value, out attGroup);
            string yearName = a.AcademicYearId.HasValue && years.TryGetValue(a.AcademicYearId.Value, out var yr)
                ? yr.Name
                : "";
            return new EnrollmentAttendanceRowDto
            {
                AcademicYearName = yearName,
                Date = a.Date.ToString("dd/MM/yyyy"),
                Status = a.Status ?? "",
                SubjectName = sub?.Name ?? "",
                GroupName = attGroup?.Name ?? ""
            };
        }).ToList();

        return new EnrollmentDetailDto
        {
            StudentId = student.Id,
            FullName = $"{student.Name} {student.LastName}".Trim(),
            DocumentId = student.DocumentId ?? "",
            Email = student.Email ?? "",
            History = history,
            Movements = movements,
            Scores = scores,
            Attendance = attendance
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

    public async Task<EnrollmentPlacementResult> WithdrawAsync(EnrollmentWithdrawRequest request)
    {
        if (request.StudentId == Guid.Empty || request.AcademicYearId == Guid.Empty)
            return EnrollmentPlacementResult.Fail("Debe indicar estudiante y año lectivo.");
        if (string.IsNullOrWhiteSpace(request.Reason))
            return EnrollmentPlacementResult.Fail("Debe indicar el motivo del retiro.");

        var existingTx = _context.Database.CurrentTransaction;
        var ownsTx = existingTx == null && _context.Database.IsRelational();
        var tx = existingTx;
        if (ownsTx)
            tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            await AcquireStudentYearLockAsync(request.StudentId, request.AcademicYearId);

            var year = await _context.AcademicYears.FirstOrDefaultAsync(y => y.Id == request.AcademicYearId);
            if (year == null)
                return await FailAndRollback(tx, ownsTx, "El año lectivo no existe.");
            if (year.SchoolId != request.SchoolId)
                return await FailAndRollback(tx, ownsTx, "El año lectivo no pertenece al colegio del operador.");

            var student = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.StudentId);
            if (student == null)
                return await FailAndRollback(tx, ownsTx, "Estudiante no encontrado.");
            var studentError = EnrollmentPlacementRules.ValidateStudentScope(
                student.SchoolId, request.SchoolId, student.Role);
            if (studentError != null)
                return await FailAndRollback(tx, ownsTx, studentError);

            var assignments = await _context.StudentAssignments
                .Where(a => a.StudentId == request.StudentId && a.AcademicYearId == request.AcademicYearId)
                .ToListAsync();
            var active = assignments.Where(a => a.IsActive).ToList();
            if (active.Count == 0)
            {
                if (assignments.Count > 0)
                    return await FailAndRollback(tx, ownsTx, "El estudiante ya está retirado en ese año lectivo.", duplicate: true);
                return await FailAndRollback(tx, ownsTx, "No hay matrícula activa para retirar en ese año lectivo.");
            }

            var effective = request.EffectiveOn.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(request.EffectiveOn.Date, DateTimeKind.Utc)
                : request.EffectiveOn.ToUniversalTime().Date;

            foreach (var assignment in active)
            {
                assignment.IsActive = false;
                assignment.EndDate = effective;
            }

            _context.EnrollmentEvents.Add(new EnrollmentEvent
            {
                Id = Guid.NewGuid(),
                SchoolId = request.SchoolId,
                StudentId = request.StudentId,
                AcademicYearId = request.AcademicYearId,
                AssignmentId = active[0].Id,
                EventType = "Withdraw",
                Reason = request.Reason.Trim(),
                EffectiveOn = effective,
                OperatorUserId = request.OperatorUserId,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            if (ownsTx && tx != null)
                await tx.CommitAsync();

            return EnrollmentPlacementResult.Ok(active[0].Id, "Retiro registrado. La asignación quedó inactiva.");
        }
        catch (Exception)
        {
            if (ownsTx && tx != null)
                await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<EnrollmentBulkPreviewDto> PreviewBulkAsync(EnrollmentBulkPreviewRequest request)
    {
        var rows = await BuildBulkRowsAsync(request);
        var token = EnrollmentAcademicRules.PreviewToken(
            request.OriginYearId, request.DestYearId, request.PromoteGroupId, request.RepeatGroupId, request.StudentIds);
        return new EnrollmentBulkPreviewDto
        {
            PreviewToken = token,
            Selected = request.StudentIds.Distinct().Count(),
            Eligible = rows.Count(r => r.Eligible),
            Excluded = rows.Count(r => !r.Eligible),
            Rows = rows
        };
    }

    public async Task<EnrollmentBulkConfirmResult> ConfirmBulkAsync(
        EnrollmentBulkPreviewRequest request,
        string previewToken,
        Guid? operatorUserId)
    {
        var expected = EnrollmentAcademicRules.PreviewToken(
            request.OriginYearId, request.DestYearId, request.PromoteGroupId, request.RepeatGroupId, request.StudentIds);
        if (string.IsNullOrWhiteSpace(previewToken) ||
            !string.Equals(expected, previewToken.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return new EnrollmentBulkConfirmResult
            {
                Success = false,
                StalePreview = true,
                Message = "La vista previa está obsoleta. Vuelva a generar la previsualización antes de confirmar.",
                Rows = await BuildBulkRowsAsync(request)
            };
        }

        var previewRows = await BuildBulkRowsAsync(request);
        var batchId = Guid.NewGuid();
        var resultRows = new List<EnrollmentBulkRowDto>();
        var applied = 0;
        var failed = 0;
        var skipped = 0;

        foreach (var row in previewRows)
        {
            if (!row.Eligible)
            {
                skipped++;
                resultRows.Add(row);
                continue;
            }

            var place = await PlaceAsync(new EnrollmentPlacementRequest
            {
                SchoolId = request.SchoolId,
                StudentId = row.StudentId,
                AcademicYearId = request.DestYearId,
                GradeId = row.DestGradeId ?? Guid.Empty,
                GroupId = row.DestGroupId ?? Guid.Empty,
                ShiftId = row.DestShiftId,
                Operation = EnrollmentOperation.Renewal,
                OperatorUserId = operatorUserId
            });

            if (place.Success)
            {
                applied++;
                _context.EnrollmentEvents.Add(new EnrollmentEvent
                {
                    Id = Guid.NewGuid(),
                    SchoolId = request.SchoolId,
                    StudentId = row.StudentId,
                    AcademicYearId = request.DestYearId,
                    AssignmentId = place.AssignmentId,
                    BatchId = batchId,
                    EventType = row.Outcome == "Repitencia" ? "BulkRepeat" : "BulkPromote",
                    Reason = row.Outcome,
                    OperatorUserId = operatorUserId,
                    CreatedAt = DateTime.UtcNow,
                    Payload = $"origin={request.OriginYearId:N}"
                });
                resultRows.Add(CloneBulkRow(row, true, false, place.Message, place.AssignmentId));
            }
            else if (place.DuplicateRejected ||
                     place.Message.Contains("ya está matriculado", StringComparison.OrdinalIgnoreCase) ||
                     place.Message.Contains("ya tiene matrícula", StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                resultRows.Add(CloneBulkRow(row, true, true, "Ya matriculado en el destino. No se duplicó la asignación.", place.AssignmentId));
            }
            else
            {
                failed++;
                resultRows.Add(CloneBulkRow(row, false, false, place.Message, null));
            }
        }

        await _context.SaveChangesAsync();

        var ok = failed == 0;
        var message = ok
            ? $"Renovación aplicada: {applied} exitosos, {skipped} omitidos."
            : $"Renovación parcial: {applied} exitosos, {failed} con error, {skipped} omitidos. Puede reintentar los casos fallidos.";

        return new EnrollmentBulkConfirmResult
        {
            Success = ok,
            Message = message,
            BatchId = batchId,
            Applied = applied,
            Failed = failed,
            Skipped = skipped,
            Rows = resultRows
        };
    }

    private async Task<List<EnrollmentBulkRowDto>> BuildBulkRowsAsync(EnrollmentBulkPreviewRequest request)
    {
        var studentIds = request.StudentIds.Where(id => id != Guid.Empty).Distinct().ToList();
        var rows = new List<EnrollmentBulkRowDto>();
        if (studentIds.Count == 0)
            return rows;

        if (request.OriginYearId == request.DestYearId)
        {
            return studentIds.Select(id => new EnrollmentBulkRowDto
            {
                StudentId = id,
                Eligible = false,
                Reason = "El año de origen y el de destino deben ser distintos."
            }).ToList();
        }

        var destYear = await _context.AcademicYears.AsNoTracking()
            .FirstOrDefaultAsync(y => y.Id == request.DestYearId);
        var originYear = await _context.AcademicYears.AsNoTracking()
            .FirstOrDefaultAsync(y => y.Id == request.OriginYearId);
        if (destYear == null || originYear == null)
        {
            return studentIds.Select(id => new EnrollmentBulkRowDto
            {
                StudentId = id,
                Eligible = false,
                Reason = "Año lectivo de origen o destino no encontrado."
            }).ToList();
        }

        var destYearError = EnrollmentPlacementRules.ValidateDestinationYear(
            destYear.SchoolId, request.SchoolId, destYear.ClosedAt);
        var originSchoolError = originYear.SchoolId != request.SchoolId
            ? "El año de origen no pertenece al colegio."
            : null;

        var students = await _context.Users.AsNoTracking()
            .Where(u => studentIds.Contains(u.Id))
            .ToListAsync();
        var studentMap = students.ToDictionary(s => s.Id);

        var originAssignments = await _context.StudentAssignments.AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentId) && a.AcademicYearId == request.OriginYearId)
            .ToListAsync();
        var destAssignments = await _context.StudentAssignments.AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentId) && a.AcademicYearId == request.DestYearId && a.IsActive)
            .ToListAsync();

        var originByStudent = originAssignments
            .GroupBy(a => a.StudentId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.IsActive).ThenByDescending(a => a.CreatedAt).First());
        var destByStudent = destAssignments
            .GroupBy(a => a.StudentId)
            .ToDictionary(g => g.Key, g => g.First());

        var gradeIds = originAssignments.Select(a => a.GradeId).Distinct().ToList();
        var groupIds = originAssignments.Select(a => a.GroupId).Distinct().ToList();
        var grades = await _context.GradeLevels.AsNoTracking()
            .Where(g => g.SchoolId == request.SchoolId || gradeIds.Contains(g.Id))
            .ToListAsync();
        var gradeById = grades.ToDictionary(g => g.Id);
        var gradeByName = grades
            .Where(g => g.SchoolId == request.SchoolId || g.SchoolId == null)
            .GroupBy(g => g.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var groups = await _context.Groups.AsNoTracking()
            .Include(g => g.ShiftNavigation)
            .Where(g => g.Id == request.PromoteGroupId || g.Id == request.RepeatGroupId || groupIds.Contains(g.Id))
            .ToListAsync();
        var groupById = groups.ToDictionary(g => g.Id);
        groupById.TryGetValue(request.PromoteGroupId, out var promoteGroup);
        groupById.TryGetValue(request.RepeatGroupId, out var repeatGroup);

        var failedMap = await CountFailedSubjectsAsync(request.SchoolId, request.OriginYearId, studentIds);
        var rehabByStudent = await RehabDecisionsForEligibleAsync(request, studentIds, studentMap, originByStudent, destByStudent, destYearError, originSchoolError);

        foreach (var studentId in studentIds)
        {
            studentMap.TryGetValue(studentId, out var student);
            var fullName = student == null ? studentId.ToString() : $"{student.LastName}, {student.Name}".Trim(' ', ',');
            var document = student?.DocumentId ?? "";

            if (destYearError != null)
            {
                rows.Add(Excluded(studentId, fullName, document, destYearError));
                continue;
            }
            if (originSchoolError != null)
            {
                rows.Add(Excluded(studentId, fullName, document, originSchoolError));
                continue;
            }
            if (student == null)
            {
                rows.Add(Excluded(studentId, fullName, document, "Estudiante no encontrado."));
                continue;
            }
            var scope = EnrollmentPlacementRules.ValidateStudentScope(student.SchoolId, request.SchoolId, student.Role);
            if (scope != null)
            {
                rows.Add(Excluded(studentId, fullName, document, scope));
                continue;
            }

            originByStudent.TryGetValue(studentId, out var origin);
            if (origin == null)
            {
                rows.Add(Excluded(studentId, fullName, document, "Sin matrícula en el año de origen."));
                continue;
            }
            if (!origin.IsActive)
            {
                gradeById.TryGetValue(origin.GradeId, out var og);
                groupById.TryGetValue(origin.GroupId, out var opg);
                rows.Add(new EnrollmentBulkRowDto
                {
                    StudentId = studentId,
                    FullName = fullName,
                    DocumentId = document,
                    OriginGradeName = og?.Name ?? "",
                    OriginGroupName = opg?.Name ?? "",
                    Outcome = "Excluido",
                    Eligible = false,
                    Reason = "Estudiante retirado en el año de origen."
                });
                continue;
            }
            if (destByStudent.ContainsKey(studentId))
            {
                gradeById.TryGetValue(origin.GradeId, out var og2);
                groupById.TryGetValue(origin.GroupId, out var opg2);
                rows.Add(new EnrollmentBulkRowDto
                {
                    StudentId = studentId,
                    FullName = fullName,
                    DocumentId = document,
                    OriginGradeName = og2?.Name ?? "",
                    OriginGroupName = opg2?.Name ?? "",
                    Outcome = "Excluido",
                    Eligible = false,
                    Reason = "Ya matriculado en el año de destino."
                });
                continue;
            }

            gradeById.TryGetValue(origin.GradeId, out var originGrade);
            groupById.TryGetValue(origin.GroupId, out var originGroup);
            failedMap.TryGetValue(studentId, out var failedSubjects);
            var promotes = EnrollmentAcademicRules.Promotes(failedSubjects);
            RehabEnrollmentDecision? rehabDecision = null;
            if (rehabByStudent.TryGetValue(studentId, out var decided))
            {
                rehabDecision = decided;
                if (rehabDecision.Applies && rehabDecision.Block)
                {
                    rows.Add(Excluded(studentId, fullName, document, rehabDecision.Message ?? "Rehabilitación académica pendiente."));
                    continue;
                }
                if (rehabDecision.Applies)
                    promotes = rehabDecision.Promotes;
            }
            var decisionApplies = rehabDecision is { Applies: true };
            string destGradeName;
            if (promotes)
            {
                destGradeName = EnrollmentAcademicRules.NextGradeName(originGrade?.Name) ?? "";
                if (string.IsNullOrEmpty(destGradeName))
                {
                    rows.Add(new EnrollmentBulkRowDto
                    {
                        StudentId = studentId,
                        FullName = fullName,
                        DocumentId = document,
                        OriginGradeName = originGrade?.Name ?? "",
                        OriginGroupName = originGroup?.Name ?? "",
                        FailedSubjects = failedSubjects,
                        Outcome = "Excluido",
                        Eligible = false,
                        Reason = EnrollmentAcademicRules.IsLastGrade(originGrade?.Name)
                            ? "Último grado del catálogo: no hay grado de promoción."
                            : "No se pudo determinar el grado de promoción."
                    });
                    continue;
                }
            }
            else
            {
                destGradeName = originGrade?.Name ?? "";
            }

            if (!gradeByName.TryGetValue(destGradeName, out var destGrade))
            {
                rows.Add(new EnrollmentBulkRowDto
                {
                    StudentId = studentId,
                    FullName = fullName,
                    DocumentId = document,
                    OriginGradeName = originGrade?.Name ?? "",
                    OriginGroupName = originGroup?.Name ?? "",
                    FailedSubjects = failedSubjects,
                    Outcome = "Excluido",
                    Eligible = false,
                    Reason = $"No existe el grado de destino {destGradeName} en el catálogo."
                });
                continue;
            }

            var destGroup = promotes ? promoteGroup : repeatGroup;
            if (destGroup == null)
            {
                rows.Add(new EnrollmentBulkRowDto
                {
                    StudentId = studentId,
                    FullName = fullName,
                    DocumentId = document,
                    OriginGradeName = originGrade?.Name ?? "",
                    OriginGroupName = originGroup?.Name ?? "",
                    FailedSubjects = failedSubjects,
                    DestGradeId = destGrade.Id,
                    DestGradeName = destGrade.Name,
                    Outcome = EnrollmentAcademicRules.OutcomeLabel(failedSubjects),
                    Eligible = false,
                    Reason = "Debe indicar grupo de destino para promoción y para repitencia."
                });
                continue;
            }

            var catalogError = EnrollmentPlacementRules.ValidateCatalogScope(
                destGrade.SchoolId, destGroup.SchoolId, destGroup.ShiftNavigation?.SchoolId,
                request.SchoolId, destGrade.Id, destGroup.Id);
            if (catalogError != null)
            {
                rows.Add(new EnrollmentBulkRowDto
                {
                    StudentId = studentId,
                    FullName = fullName,
                    DocumentId = document,
                    OriginGradeName = originGrade?.Name ?? "",
                    OriginGroupName = originGroup?.Name ?? "",
                    FailedSubjects = failedSubjects,
                    DestGradeId = destGrade.Id,
                    DestGradeName = destGrade.Name,
                    Outcome = EnrollmentAcademicRules.OutcomeLabel(failedSubjects),
                    Eligible = false,
                    Reason = catalogError
                });
                continue;
            }

            if (!EnrollmentAcademicRules.GroupMatchesGrade(destGroup.Grade, destGrade.Name))
            {
                rows.Add(new EnrollmentBulkRowDto
                {
                    StudentId = studentId,
                    FullName = fullName,
                    DocumentId = document,
                    OriginGradeName = originGrade?.Name ?? "",
                    OriginGroupName = originGroup?.Name ?? "",
                    FailedSubjects = failedSubjects,
                    DestGradeId = destGrade.Id,
                    DestGradeName = destGrade.Name,
                    DestGroupId = destGroup.Id,
                    DestGroupName = destGroup.Name,
                    Outcome = EnrollmentAcademicRules.OutcomeLabel(failedSubjects),
                    Eligible = false,
                    Reason = "Grupo o jornada inválidos para el grado de destino."
                });
                continue;
            }

            rows.Add(new EnrollmentBulkRowDto
            {
                StudentId = studentId,
                FullName = fullName,
                DocumentId = document,
                OriginGradeName = originGrade?.Name ?? "",
                OriginGroupName = originGroup?.Name ?? "",
                FailedSubjects = failedSubjects,
                Outcome = decisionApplies
                    ? (promotes
                        ? (string.IsNullOrWhiteSpace(rehabDecision?.CarriedSubjects) ? "Promoción" : "Promoción con pendientes")
                        : "Repitencia")
                    : EnrollmentAcademicRules.OutcomeLabel(failedSubjects),
                DestGradeId = destGrade.Id,
                DestGradeName = destGrade.Name,
                DestGroupId = destGroup.Id,
                DestGroupName = destGroup.Name,
                DestShiftId = destGroup.ShiftId,
                DestShiftName = destGroup.ShiftNavigation?.Name ?? destGroup.Shift ?? "",
                Eligible = true,
                Reason = decisionApplies
                    ? RehabEnrollmentReason(rehabDecision)
                    : promotes
                        ? $"Promociona ({failedSubjects} materias reprobadas)."
                        : $"Repite ({failedSubjects} materias reprobadas, máximo {EnrollmentAcademicRules.MaxFailedSubjectsToPromote})."
            });
        }

        return rows;
    }

    private Task<Dictionary<Guid, int>> CountFailedSubjectsAsync(Guid schoolId, Guid academicYearId, List<Guid> studentIds) =>
        EnrollmentFailedSubjectQuery.CountFailedAsync(
            _context.StudentActivityScores.AsNoTracking(), schoolId, academicYearId, studentIds);

    private async Task<Dictionary<Guid, RehabEnrollmentDecision>> RehabDecisionsForEligibleAsync(
        EnrollmentBulkPreviewRequest request,
        List<Guid> studentIds,
        Dictionary<Guid, User> studentMap,
        Dictionary<Guid, StudentAssignment> originByStudent,
        Dictionary<Guid, StudentAssignment> destByStudent,
        string? destYearError,
        string? originSchoolError)
    {
        if (_rehabilitation == null || destYearError != null || originSchoolError != null)
            return new Dictionary<Guid, RehabEnrollmentDecision>();

        var eligible = new List<Guid>();
        foreach (var studentId in studentIds)
        {
            if (!studentMap.TryGetValue(studentId, out var student))
                continue;
            if (EnrollmentPlacementRules.ValidateStudentScope(student.SchoolId, request.SchoolId, student.Role) != null)
                continue;
            if (!originByStudent.TryGetValue(studentId, out var origin) || !origin.IsActive)
                continue;
            if (destByStudent.ContainsKey(studentId))
                continue;
            eligible.Add(studentId);
        }

        if (eligible.Count == 0)
            return new Dictionary<Guid, RehabEnrollmentDecision>();

        var decisions = await _rehabilitation.DecideManyAsync(request.SchoolId, request.OriginYearId, eligible);
        return decisions.ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    private async Task<string?> RenewalRehabErrorAsync(Guid schoolId, Guid studentId, Guid destinationYearId, string destinationGrade)
    {
        var origins = await _context.StudentAssignments.AsNoTracking()
            .Include(a => a.Grade)
            .Include(a => a.AcademicYear)
            .Where(a => a.StudentId == studentId && a.IsActive && a.AcademicYearId != destinationYearId && a.AcademicYear != null && a.AcademicYear.SchoolId == schoolId)
            .ToListAsync();
        foreach (var origin in origins)
        {
            var decision = await _rehabilitation!.DecideAsync(schoolId, origin.AcademicYearId!.Value, studentId);
            if (!decision.Applies)
                continue;
            if (decision.Block)
                return decision.Message ?? "La rehabilitación académica no permite renovar.";
            if (!decision.Promotes && !string.Equals(destinationGrade.Trim(), origin.Grade?.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
                return "Repitencia. No promociona al grado siguiente.";
            if (decision.Promotes)
            {
                var next = EnrollmentAcademicRules.NextGradeName(origin.Grade?.Name);
                if (!string.IsNullOrEmpty(next) && !string.Equals(destinationGrade.Trim(), next.Trim(), StringComparison.OrdinalIgnoreCase))
                    return $"La promoción corresponde al grado {next}.";
            }
            return null;
        }
        return null;
    }

    private static string RehabEnrollmentReason(RehabEnrollmentDecision? decision)
    {
        if (decision == null)
            return "";
        if (!string.IsNullOrWhiteSpace(decision.Message))
            return decision.Message;
        return decision.Promotes switch
        {
            true => "Promoción.",
            false => "Repitencia. No promociona al grado siguiente."
        };
    }

    private static EnrollmentBulkRowDto Excluded(Guid studentId, string name, string document, string reason) =>
        new()
        {
            StudentId = studentId,
            FullName = name,
            DocumentId = document,
            Outcome = "Excluido",
            Eligible = false,
            Reason = reason
        };

    private static EnrollmentBulkRowDto CloneBulkRow(
        EnrollmentBulkRowDto row, bool success, bool skipped, string reason, Guid? assignmentId) =>
        new()
        {
            StudentId = row.StudentId,
            FullName = row.FullName,
            DocumentId = row.DocumentId,
            OriginGradeName = row.OriginGradeName,
            OriginGroupName = row.OriginGroupName,
            FailedSubjects = row.FailedSubjects,
            Outcome = row.Outcome,
            DestGradeId = row.DestGradeId,
            DestGradeName = row.DestGradeName,
            DestGroupId = row.DestGroupId,
            DestGroupName = row.DestGroupName,
            DestShiftId = row.DestShiftId,
            DestShiftName = row.DestShiftName,
            Eligible = row.Eligible,
            Reason = reason,
            Success = success,
            SkippedDuplicate = skipped,
            AssignmentId = assignmentId
        };

    private static string EventLabel(string eventType) => eventType switch
    {
        "Withdraw" => "Retiro",
        "ChangePlacement" => "Cambio de grupo o jornada",
        "BulkPromote" => "Promoción masiva",
        "BulkRepeat" => "Repitencia masiva",
        "BulkRenewal" => "Renovación masiva",
        _ => eventType
    };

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
