using System.Data;
using Microsoft.EntityFrameworkCore;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Services.Implementations;

public class RehabilitationService : IRehabilitationService, IRehabilitationGate
{
    private readonly SchoolDbContext _context;

    public RehabilitationService(SchoolDbContext context) => _context = context;

    public Task<RehabilitationPolicy?> ActivePolicyAsync(Guid schoolId, Guid academicYearId) =>
        _context.RehabilitationPolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.SchoolId == schoolId && p.AcademicYearId == academicYearId && p.Status == RehabilitationRulesStatus.Active);

    public async Task<RehabilitationEditor> EditorAsync(Guid schoolId, Guid academicYearId)
    {
        var year = await OwnYear(schoolId, academicYearId);
        var policies = await _context.RehabilitationPolicies.AsNoTracking()
            .Where(p => p.SchoolId == schoolId && p.AcademicYearId == academicYearId)
            .OrderByDescending(p => p.Version)
            .ToListAsync();
        var grades = await _context.GradeLevels.AsNoTracking()
            .Where(g => g.SchoolId == schoolId)
            .Select(g => g.Name)
            .ToListAsync();
        var shifts = await _context.Shifts.AsNoTracking()
            .Where(s => s.SchoolId == schoolId)
            .Select(s => s.Name)
            .ToListAsync();
        var audits = await _context.RehabilitationAudits.AsNoTracking()
            .Where(a => a.SchoolId == schoolId)
            .OrderByDescending(a => a.At)
            .Take(30)
            .ToListAsync();
        return new RehabilitationEditor
        {
            AcademicYearId = year.Id,
            YearName = year.Name,
            Active = policies.FirstOrDefault(p => p.Status == RehabilitationRulesStatus.Active),
            Draft = policies.FirstOrDefault(p => p.Status == RehabilitationRulesStatus.Draft),
            Grades = grades.Distinct().OrderBy(n => n).ToList(),
            Shifts = shifts.Distinct().OrderBy(n => n).ToList(),
            Audits = audits
        };
    }

    public async Task<RehabilitationPolicy> SaveDraftAsync(Guid schoolId, Guid actorId, RehabDraft draft)
    {
        ValidateDraft(draft);
        await OwnYear(schoolId, draft.AcademicYearId);
        var latest = await _context.RehabilitationPolicies
            .Where(p => p.SchoolId == schoolId && p.AcademicYearId == draft.AcademicYearId)
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync();
        var existingDraft = await _context.RehabilitationPolicies
            .FirstOrDefaultAsync(p => p.SchoolId == schoolId && p.AcademicYearId == draft.AcademicYearId && p.Status == RehabilitationRulesStatus.Draft);
        var entity = existingDraft ?? new RehabilitationPolicy
        {
            Id = Guid.NewGuid(),
            SchoolId = schoolId,
            AcademicYearId = draft.AcademicYearId,
            Version = (latest?.Version ?? 0) + 1,
            Status = RehabilitationRulesStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId
        };
        Copy(draft, entity);
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = actorId;
        if (existingDraft == null)
            _context.RehabilitationPolicies.Add(entity);
        await Audit(schoolId, actorId, entity.Id, null, "Guardar borrador", $"Versión {entity.Version}. Conteos {entity.EligibleCounts}.");
        await _context.SaveChangesAsync();
        return entity;
    }

    public async Task ActivateAsync(Guid schoolId, Guid actorId, Guid policyId)
    {
        var policy = await _context.RehabilitationPolicies.FirstOrDefaultAsync(p => p.Id == policyId && p.SchoolId == schoolId)
            ?? throw new InvalidOperationException("La política no pertenece a este colegio.");
        if (policy.Status != RehabilitationRulesStatus.Draft)
            throw new InvalidOperationException("Solo un borrador puede activarse.");
        var current = await _context.RehabilitationPolicies
            .Where(p => p.SchoolId == schoolId && p.AcademicYearId == policy.AcademicYearId && p.Status == RehabilitationRulesStatus.Active)
            .ToListAsync();
        await using var tx = await _context.Database.BeginTransactionAsync();
        foreach (var old in current)
        {
            old.Status = RehabilitationRulesStatus.Retired;
            old.UpdatedAt = DateTime.UtcNow;
            old.UpdatedBy = actorId;
        }
        if (current.Count > 0)
            await _context.SaveChangesAsync();
        policy.Status = RehabilitationRulesStatus.Active;
        policy.ActivatedAt = DateTime.UtcNow;
        policy.ActivatedBy = actorId;
        policy.UpdatedAt = DateTime.UtcNow;
        policy.UpdatedBy = actorId;
        await Audit(schoolId, actorId, policy.Id, null, "Activar política", $"Versión {policy.Version} activa. Los expedientes abiertos conservan su versión.");
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task<IReadOnlyList<RehabStudentRow>> PreviewAsync(Guid schoolId, Guid academicYearId)
    {
        await OwnYear(schoolId, academicYearId);
        var active = await ActivePolicyAsync(schoolId, academicYearId);
        var students = await LoadRoster(schoolId, academicYearId);
        var cases = await _context.RehabilitationCases.AsNoTracking()
            .Where(c => c.SchoolId == schoolId && c.AcademicYearId == academicYearId)
            .ToListAsync();
        var rows = new List<RehabStudentRow>();
        foreach (var student in students)
        {
            var existing = cases.FirstOrDefault(c => c.StudentId == student.StudentId);
            var opening = active == null
                ? DescribeInactive(student)
                : RehabilitationRules.Open(ToRule(active), student.Grade, student.Shift, student.Subjects, student.Transferred);
            rows.Add(new RehabStudentRow
            {
                StudentId = student.StudentId,
                Name = student.Name,
                Grade = student.Grade,
                Shift = student.Shift,
                Outcome = existing?.Status ?? opening.Outcome,
                Failed = existing?.FailedCount ?? opening.FailedCount,
                Reason = existing?.Reason ?? opening.Reason,
                CaseId = existing?.Id,
                CaseStatus = existing?.Status,
                PolicyVersion = existing?.PolicyVersion ?? active?.Version
            });
        }
        return rows;
    }

    public async Task<Guid> OpenAsync(Guid schoolId, Guid actorId, Guid academicYearId, Guid studentId)
    {
        var active = await ActivePolicyAsync(schoolId, academicYearId)
            ?? throw new InvalidOperationException("No hay una política activa para este año.");
        var roster = (await LoadRoster(schoolId, academicYearId, [studentId])).FirstOrDefault(s => s.StudentId == studentId)
            ?? throw new InvalidOperationException("El estudiante no tiene matrícula en este colegio y año.");
        var opening = RehabilitationRules.Open(ToRule(active), roster.Grade, roster.Shift, roster.Subjects, roster.Transferred);
        if (opening.Outcome != RehabilitationRules.Pending
            && opening.Outcome != RehabilitationRules.Review
            && opening.Outcome != RehabilitationRules.Repeat
            && opening.Outcome != RehabilitationRules.PromotionBlocked)
            throw new InvalidOperationException(opening.Reason);

        var existing = await _context.RehabilitationCases
            .FirstOrDefaultAsync(c => c.SchoolId == schoolId && c.AcademicYearId == academicYearId && c.StudentId == studentId);
        if (existing != null)
            return existing.Id;

        var now = DateTime.UtcNow;
        var rehabCase = new RehabilitationCase
        {
            Id = Guid.NewGuid(),
            SchoolId = schoolId,
            AcademicYearId = academicYearId,
            StudentId = studentId,
            PolicyId = active.Id,
            PolicyVersion = active.Version,
            Status = opening.Outcome,
            FailedCount = opening.FailedCount,
            StateVersion = 1,
            Reason = opening.Reason,
            Transferred = roster.Transferred,
            CreatedAt = now,
            CreatedBy = actorId
        };
        if (opening.Outcome != RehabilitationRules.Pending)
        {
            rehabCase.ClosedAt = now;
            rehabCase.ClosedBy = actorId;
        }
        _context.RehabilitationCases.Add(rehabCase);
        foreach (var subject in opening.FailedSubjects)
        {
            _context.RehabilitationSubjectLines.Add(new RehabilitationSubjectLine
            {
                Id = Guid.NewGuid(),
                CaseId = rehabCase.Id,
                SubjectName = string.IsNullOrWhiteSpace(subject.Origin) ? subject.Name : $"{subject.Name} · {subject.Origin}",
                OriginalGrade = subject.Annual,
                Passed = false,
                Carried = false
            });
        }
        await Audit(schoolId, actorId, active.Id, rehabCase.Id, "Abrir expediente", $"Versión {active.Version}. {opening.Outcome}. {opening.Reason}");
        await _context.SaveChangesAsync();
        return rehabCase.Id;
    }

    public async Task<RehabCaseView?> CaseAsync(Guid schoolId, Guid caseId)
    {
        var rehabCase = await _context.RehabilitationCases.AsNoTracking()
            .Include(c => c.Subjects).ThenInclude(s => s.Attempts).ThenInclude(a => a.Corrections)
            .Include(c => c.Student)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.SchoolId == schoolId);
        if (rehabCase == null)
            return null;
        var bulletin = rehabCase.Transferred
            ? await DescribeBulletinAsync(schoolId, rehabCase.AcademicYearId, rehabCase.StudentId)
            : new BulletinReading(false, null);
        var evidence = rehabCase.Transferred ? await EvidenceAsync(rehabCase) : [];
        var validations = rehabCase.Transferred ? await ValidationRowsAsync(rehabCase) : [];
        return new RehabCaseView
        {
            Case = rehabCase,
            StudentName = rehabCase.Student == null ? "" : $"{rehabCase.Student.LastName}, {rehabCase.Student.Name}",
            BulletinBlocked = bulletin.Blocked,
            BulletinDetail = bulletin.Detail,
            Evidence = evidence,
            Validations = validations,
            Pending = PendingOf(evidence, validations)
        };
    }

    private async Task<IReadOnlyList<BulletinEvidenceRow>> EvidenceAsync(RehabilitationCase item)
    {
        var rows = await ScoresOf(item.SchoolId, item.AcademicYearId, item.StudentId);
        return rows
            .Where(row => row.SubjectId != null)
            .GroupBy(row => new
            {
                Subject = row.SubjectName ?? "Materia",
                Trimester = row.Trimester ?? "",
                Group = string.IsNullOrWhiteSpace(row.GroupName) ? "sin grupo" : row.GroupName!
            })
            .Select(group => new BulletinEvidenceRow
            {
                Subject = group.Key.Subject,
                Trimester = group.Key.Trimester,
                Group = group.Key.Group,
                Grade = RehabRosterMath.BulletinSlots(group).Select(slot => slot.Final).FirstOrDefault()?.ToString("0.0") ?? "sin nota",
                ActivityTypes = string.Join(", ", group.Select(row => row.ActivityType).Where(type => !string.IsNullOrWhiteSpace(type)).Distinct())
            })
            .OrderBy(row => row.Subject).ThenBy(row => row.Trimester).ThenBy(row => row.Group)
            .ToList();
    }

    private async Task<IReadOnlyList<BulletinValidationRow>> ValidationRowsAsync(RehabilitationCase item)
    {
        var rows = await _context.TrimesterOfficialValidations.AsNoTracking()
            .Where(row => row.SchoolId == item.SchoolId && row.AcademicYearId == item.AcademicYearId && row.StudentId == item.StudentId)
            .OrderBy(row => row.SubjectName).ThenBy(row => row.Trimester)
            .ToListAsync();
        var actorIds = rows.Select(row => row.ActorId).Distinct().ToList();
        var actors = await _context.Users.AsNoTracking()
            .Where(user => actorIds.Contains(user.Id))
            .Select(user => new { user.Id, user.Name, user.LastName, user.Role })
            .ToListAsync();
        return rows.Select(row =>
        {
            var actor = actors.FirstOrDefault(user => user.Id == row.ActorId);
            return new BulletinValidationRow
            {
                Subject = row.SubjectName,
                Trimester = row.Trimester,
                OriginGroup = row.OriginGroupName ?? "",
                DestinationGroup = row.DestinationGroupName ?? "",
                OriginGrade = row.OriginGrade?.ToString("0.0") ?? "sin nota",
                DestinationGrade = row.DestinationGrade?.ToString("0.0") ?? "sin nota",
                OfficialGrade = row.OfficialGrade.ToString("0.0"),
                Actor = actor == null ? row.ActorId.ToString() : $"{actor.Name} {actor.LastName} ({actor.Role})".Trim(),
                ValidatedAt = row.ValidatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                Reason = row.Reason
            };
        }).ToList();
    }

    private static IReadOnlyList<BulletinPendingRow> PendingOf(
        IReadOnlyList<BulletinEvidenceRow> evidence, IReadOnlyList<BulletinValidationRow> validations)
    {
        return evidence
            .GroupBy(row => RehabRosterMath.ValidationKey(row.Subject, row.Trimester))
            .Where(group => group.Select(row => row.Group).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            .Where(group => !validations.Any(row => RehabRosterMath.ValidationKey(row.Subject, row.Trimester) == group.Key))
            .Select(group =>
            {
                var ordered = group.OrderBy(row => row.Group, StringComparer.OrdinalIgnoreCase).ToList();
                return new BulletinPendingRow
                {
                    Subject = ordered[0].Subject,
                    Trimester = ordered[0].Trimester,
                    OriginGroup = ordered[0].Group,
                    DestinationGroup = ordered[^1].Group,
                    OriginGrade = ordered[0].Grade,
                    DestinationGrade = ordered[^1].Grade
                };
            })
            .ToList();
    }

    public async Task ValidateTrimesterAsync(
        Guid schoolId, Guid actorId, Guid caseId, string subjectName, string trimester, decimal officialGrade, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("La validación exige un motivo.");
        var rehabCase = await _context.RehabilitationCases
            .FirstOrDefaultAsync(c => c.Id == caseId && c.SchoolId == schoolId)
            ?? throw new InvalidOperationException("El expediente no pertenece a este colegio.");
        if (!rehabCase.Transferred)
            throw new InvalidOperationException("El estudiante no tiene un traslado en este año.");
        var rows = await ScoresOf(schoolId, rehabCase.AcademicYearId, rehabCase.StudentId);
        var slots = rows.Where(s => string.Equals(s.SubjectName, subjectName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(s.Trimester, trimester, StringComparison.OrdinalIgnoreCase))
            .GroupBy(s => s.GroupId ?? Guid.Empty)
            .Select(g => g.ToList())
            .ToList();
        if (slots.Count < 2)
            throw new InvalidOperationException("Ese trimestre no tiene notas en dos grupos. No hay nada que validar.");
        var assignmentOrder = await _context.StudentAssignments.AsNoTracking()
            .Where(a => a.StudentId == rehabCase.StudentId && a.AcademicYearId == rehabCase.AcademicYearId)
            .OrderBy(a => a.CreatedAt)
            .Select(a => a.GroupId)
            .ToListAsync();
        var origin = slots.OrderBy(s => assignmentOrder.IndexOf(s[0].GroupId ?? Guid.Empty)).First();
        var destination = slots.OrderByDescending(s => assignmentOrder.IndexOf(s[0].GroupId ?? Guid.Empty)).First();
        var truncated = RehabilitationRules.TruncateOneDecimal(officialGrade);
        var existing = await _context.TrimesterOfficialValidations.FirstOrDefaultAsync(v =>
            v.SchoolId == schoolId
            && v.AcademicYearId == rehabCase.AcademicYearId
            && v.StudentId == rehabCase.StudentId
            && v.SubjectName == subjectName
            && v.Trimester == trimester);
        var row = existing ?? new TrimesterOfficialValidation
        {
            Id = Guid.NewGuid(),
            SchoolId = schoolId,
            AcademicYearId = rehabCase.AcademicYearId,
            StudentId = rehabCase.StudentId,
            SubjectName = subjectName.Trim(),
            Trimester = trimester.Trim()
        };
        row.OriginGroupId = origin[0].GroupId;
        row.DestinationGroupId = destination[0].GroupId;
        row.OriginGroupName = origin[0].GroupName ?? "";
        row.DestinationGroupName = destination[0].GroupName ?? "";
        row.OriginGrade = RehabRosterMath.BulletinSlots(origin).FirstOrDefault().Final;
        row.DestinationGrade = RehabRosterMath.BulletinSlots(destination).FirstOrDefault().Final;
        row.OfficialGrade = truncated;
        row.ActorId = actorId;
        row.ValidatedAt = DateTime.UtcNow;
        row.Reason = reason.Trim();
        if (existing == null)
            _context.TrimesterOfficialValidations.Add(row);
        await Audit(schoolId, actorId, rehabCase.PolicyId, rehabCase.Id, "Validar trimestre",
            $"{row.SubjectName} {row.Trimester}: origen {row.OriginGroupName} {row.OriginGrade:0.0}, destino {row.DestinationGroupName} {row.DestinationGrade:0.0}, oficial {truncated:0.0}. {row.Reason}");
        await _context.SaveChangesAsync();
        if (rehabCase.Status == RehabilitationRules.Review)
            await ApplyOfficialYearAsync(schoolId, actorId, rehabCase, requireComplete: false);
    }

    public async Task RecordOfficialYearAsync(Guid schoolId, Guid actorId, Guid caseId, int expectedVersion)
    {
        var rehabCase = await _context.RehabilitationCases
            .FirstOrDefaultAsync(c => c.Id == caseId && c.SchoolId == schoolId)
            ?? throw new InvalidOperationException("El expediente no pertenece a este colegio.");
        if (rehabCase.StateVersion != expectedVersion)
            throw new InvalidOperationException("Otro usuario ya modificó este expediente. Recargue antes de registrar la nota anual.");
        if (rehabCase.Status != RehabilitationRules.Review)
            throw new InvalidOperationException("El expediente ya tiene un resultado.");
        await ApplyOfficialYearAsync(schoolId, actorId, rehabCase, requireComplete: true);
    }

    private async Task ApplyOfficialYearAsync(Guid schoolId, Guid actorId, RehabilitationCase rehabCase, bool requireComplete)
    {
        var policy = await _context.RehabilitationPolicies
            .FirstOrDefaultAsync(p => p.Id == rehabCase.PolicyId && p.SchoolId == schoolId);
        if (policy?.AnnualBasis != RehabilitationRules.AnnualOfficial)
        {
            if (requireComplete)
                throw new InvalidOperationException("La política del expediente no calcula la nota anual con tres trimestres oficiales.");
            return;
        }
        var bulletin = await DescribeBulletinAsync(schoolId, rehabCase.AcademicYearId, rehabCase.StudentId);
        if (bulletin.Blocked)
        {
            if (requireComplete)
                throw new InvalidOperationException(bulletin.Detail ?? RehabilitationRules.BulletinBlockedReason);
            return;
        }
        var roster = (await LoadRoster(schoolId, rehabCase.AcademicYearId, [rehabCase.StudentId]))
            .FirstOrDefault(student => student.StudentId == rehabCase.StudentId);
        if (roster == null)
            throw new InvalidOperationException("El estudiante no tiene matrícula en este colegio y año.");
        var opening = RehabilitationRules.Open(ToRule(policy, true), roster.Grade, roster.Shift, roster.Subjects, roster.Transferred);
        if (opening.Outcome == RehabilitationRules.Review)
        {
            rehabCase.Reason = opening.Reason;
            rehabCase.StateVersion++;
            await Audit(schoolId, actorId, policy.Id, rehabCase.Id, "Cierre anual detenido", opening.Reason);
            await _context.SaveChangesAsync();
            if (requireComplete)
                throw new InvalidOperationException(opening.Reason);
            return;
        }
        var lines = await _context.RehabilitationSubjectLines.Where(line => line.CaseId == rehabCase.Id).ToListAsync();
        var annuals = new List<string>();
        foreach (var subject in roster.Subjects.Where(subject => subject.Annual is not null && string.IsNullOrWhiteSpace(subject.Gap)))
        {
            var line = lines.FirstOrDefault(item =>
                item.SubjectName.Equals(subject.Name, StringComparison.OrdinalIgnoreCase)
                || item.SubjectName.StartsWith(subject.Name + " ·", StringComparison.OrdinalIgnoreCase));
            if (line == null)
            {
                line = new RehabilitationSubjectLine
                {
                    Id = Guid.NewGuid(),
                    CaseId = rehabCase.Id,
                    SubjectName = subject.Name
                };
                _context.RehabilitationSubjectLines.Add(line);
                lines.Add(line);
            }
            line.OfficialGrade = subject.Annual;
            line.Passed = subject.Annual >= policy.PassingGrade;
            annuals.Add($"{subject.Name} {subject.Annual:0.0}");
        }
        rehabCase.Status = opening.Outcome;
        rehabCase.FailedCount = opening.FailedCount;
        rehabCase.Reason = $"Nota anual {string.Join(", ", annuals)}. {opening.Reason} Los parciales de ambos grupos se conservan.";
        if (opening.Outcome == RehabilitationRules.Pending)
        {
            rehabCase.ClosedAt = null;
            rehabCase.ClosedBy = null;
        }
        else
        {
            rehabCase.ClosedAt = DateTime.UtcNow;
            rehabCase.ClosedBy = actorId;
        }
        rehabCase.StateVersion++;
        await Audit(schoolId, actorId, policy.Id, rehabCase.Id, "Registrar nota anual", rehabCase.Reason);
        await _context.SaveChangesAsync();
    }

    public async Task RecordAttemptAsync(Guid schoolId, Guid actorId, Guid subjectLineId, decimal score, int expectedVersion)
    {
        await Mutate(schoolId, actorId, subjectLineId, expectedVersion, async (rehabCase, line, policy) =>
        {
            var used = line.Attempts.Count;
            if (used >= policy.AttemptsPerSubject)
                throw new InvalidOperationException("No quedan oportunidades para esta materia.");
            EnsureWindow(policy, used + 1);
            var truncated = RehabilitationRules.TruncateOneDecimal(score);
            _context.RehabilitationAttempts.Add(new RehabilitationAttempt
            {
                Id = Guid.NewGuid(),
                SubjectLineId = line.Id,
                AttemptNumber = used + 1,
                Score = truncated,
                RecordedAt = DateTime.UtcNow,
                RecordedBy = actorId
            });
            await Audit(schoolId, actorId, policy.Id, rehabCase.Id, "Registrar intento", $"{line.SubjectName} intento {used + 1}: {truncated:0.0}");
        });
    }

    public async Task CorrectAttemptAsync(Guid schoolId, Guid actorId, Guid attemptId, decimal score, string reason, int expectedVersion)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("La corrección exige un motivo.");
        var attempt = await _context.RehabilitationAttempts.Include(a => a.SubjectLine)
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new InvalidOperationException("El intento no existe.");
        await Mutate(schoolId, actorId, attempt.SubjectLineId, expectedVersion, async (rehabCase, line, policy) =>
        {
            var previous = attempt.Score;
            var truncated = RehabilitationRules.TruncateOneDecimal(score);
            attempt.Score = truncated;
            _context.RehabilitationCorrections.Add(new RehabilitationCorrection
            {
                Id = Guid.NewGuid(),
                AttemptId = attempt.Id,
                PreviousScore = previous,
                NewScore = truncated,
                ActorId = actorId,
                At = DateTime.UtcNow,
                Reason = reason.Trim()
            });
            await Audit(schoolId, actorId, policy.Id, rehabCase.Id, "Corregir intento", $"{line.SubjectName}: {previous:0.0} → {truncated:0.0}. {reason.Trim()}");
        });
    }

    public async Task CloseAsync(Guid schoolId, Guid actorId, Guid caseId, int expectedVersion)
    {
        var rehabCase = await LoadMutable(schoolId, caseId);
        if (rehabCase.StateVersion != expectedVersion)
            throw new InvalidOperationException("Otro usuario ya modificó este expediente. Recargue antes de cerrar.");
        if (rehabCase.Status != RehabilitationRules.Pending && rehabCase.Status != RehabilitationRules.AnotherAttempt)
            throw new InvalidOperationException("El expediente ya tiene un resultado.");
        var policy = await _context.RehabilitationPolicies.FirstAsync(p => p.Id == rehabCase.PolicyId && p.SchoolId == schoolId);
        var progress = rehabCase.Subjects.Select(s => new RehabSubjectProgress
        {
            Name = s.SubjectName,
            Original = s.OriginalGrade,
            Attempts = s.Attempts.OrderBy(a => a.AttemptNumber).Select(a => a.Score).ToList()
        }).ToList();
        var blockBulletin = rehabCase.Transferred && await BulletinStillBlockedAsync(schoolId, rehabCase);
        var closed = RehabilitationRules.Close(ToRule(policy, true), progress, rehabCase.Transferred, PanamaToday(), blockBulletin);
        if (!closed.Completed)
        {
            rehabCase.Reason = closed.Reason;
            rehabCase.StateVersion++;
            await Audit(schoolId, actorId, policy.Id, rehabCase.Id, "Cierre detenido", closed.Reason);
            await SaveCase(rehabCase);
            return;
        }
        if (closed.Outcome == RehabilitationRules.AnotherAttempt)
        {
            rehabCase.Status = RehabilitationRules.AnotherAttempt;
            rehabCase.Reason = closed.Reason;
        }
        else
        {
            rehabCase.Status = closed.Outcome;
            rehabCase.Reason = closed.Reason;
            rehabCase.ClosedAt = DateTime.UtcNow;
            rehabCase.ClosedBy = actorId;
        }
        foreach (var line in rehabCase.Subjects)
        {
            var match = closed.Subjects.First(s => s.Name == line.SubjectName);
            line.OfficialGrade = match.Official;
            line.Passed = match.Passed;
            line.Carried = match.Carried && closed.Outcome == RehabilitationRules.PromotedPending;
        }
        rehabCase.StateVersion++;
        await Audit(schoolId, actorId, policy.Id, rehabCase.Id, "Cerrar expediente", closed.Outcome + ". " + closed.Reason);
        await SaveCase(rehabCase);
    }

    public async Task<IReadOnlyList<RehabGradeReportRow>> GradeReportAsync(Guid schoolId, Guid academicYearId)
    {
        await OwnYear(schoolId, academicYearId);
        var cases = await _context.RehabilitationCases.AsNoTracking()
            .Include(c => c.Student)
            .Include(c => c.Policy)
            .Include(c => c.Subjects).ThenInclude(s => s.Attempts)
            .Where(c => c.SchoolId == schoolId && c.AcademicYearId == academicYearId)
            .ToListAsync();
        return cases.SelectMany(c => c.Subjects.Select(s => new RehabGradeReportRow
        {
            Student = c.Student == null ? "" : $"{c.Student.LastName}, {c.Student.Name}",
            Subject = s.SubjectName,
            Original = s.OriginalGrade?.ToString("0.0"),
            Attempts = string.Join(", ", s.Attempts.OrderBy(a => a.AttemptNumber).Select(a => $"{a.AttemptNumber}:{a.Score:0.0}")),
            Official = s.OfficialGrade?.ToString("0.0"),
            Mode = c.Policy?.OfficialMode ?? "",
            Status = c.Status,
            Transferred = c.Transferred
        })).ToList();
    }

    public async Task<RehabEnrollmentDecision> DecideAsync(Guid schoolId, Guid academicYearId, Guid studentId)
    {
        var decisions = await DecideManyAsync(schoolId, academicYearId, [studentId]);
        return decisions.TryGetValue(studentId, out var decision)
            ? decision
            : new RehabEnrollmentDecision(false, false, false, null);
    }

    public async Task<IReadOnlyDictionary<Guid, RehabEnrollmentDecision>> DecideManyAsync(
        Guid schoolId, Guid academicYearId, IReadOnlyCollection<Guid> studentIds)
    {
        var ids = studentIds.Where(id => id != Guid.Empty).Distinct().ToList();
        var result = ids.ToDictionary(id => id, _ => new RehabEnrollmentDecision(false, false, false, null));
        if (ids.Count == 0)
            return result;

        var active = await ActivePolicyAsync(schoolId, academicYearId);
        var cases = await _context.RehabilitationCases.AsNoTracking()
            .Where(c => c.SchoolId == schoolId && c.AcademicYearId == academicYearId && ids.Contains(c.StudentId))
            .ToListAsync();
        var pendingCaseIds = cases
            .Where(c => c.Status == RehabilitationRules.PromotedPending)
            .Select(c => c.Id)
            .ToList();
        var carriedByCase = pendingCaseIds.Count == 0
            ? new Dictionary<Guid, List<string>>()
            : (await _context.RehabilitationSubjectLines.AsNoTracking()
                .Where(s => pendingCaseIds.Contains(s.CaseId) && s.Carried)
                .Select(s => new { s.CaseId, s.SubjectName })
                .ToListAsync())
                .GroupBy(s => s.CaseId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.SubjectName).ToList());

        var covered = new HashSet<Guid>();
        foreach (var existing in cases)
        {
            covered.Add(existing.StudentId);
            result[existing.StudentId] = DecisionFromCase(existing, carriedByCase);
        }

        var missing = ids.Where(id => !covered.Contains(id)).ToList();
        if (active == null || missing.Count == 0)
            return result;

        var roster = await LoadRoster(schoolId, academicYearId, missing);
        var byStudent = roster.ToDictionary(s => s.StudentId);
        foreach (var studentId in missing)
        {
            if (!byStudent.TryGetValue(studentId, out var student))
                continue;
            var opening = RehabilitationRules.Open(ToRule(active), student.Grade, student.Shift, student.Subjects, student.Transferred);
            result[studentId] = DecisionFromOpening(opening);
        }
        return result;
    }

    private async Task Mutate(Guid schoolId, Guid actorId, Guid subjectLineId, int expectedVersion, Func<RehabilitationCase, RehabilitationSubjectLine, RehabilitationPolicy, Task> action)
    {
        var line = await _context.RehabilitationSubjectLines.Include(s => s.Attempts)
            .FirstOrDefaultAsync(s => s.Id == subjectLineId)
            ?? throw new InvalidOperationException("La materia no existe.");
        var rehabCase = await LoadMutable(schoolId, line.CaseId);
        if (rehabCase.StateVersion != expectedVersion)
            throw new InvalidOperationException("Otro usuario ya modificó este expediente.");
        if (rehabCase.ClosedAt != null)
            throw new InvalidOperationException("El expediente está cerrado.");
        var policy = await _context.RehabilitationPolicies.FirstAsync(p => p.Id == rehabCase.PolicyId && p.SchoolId == schoolId);
        await action(rehabCase, line, policy);
        rehabCase.StateVersion++;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("Otro usuario guardó este expediente al mismo tiempo.");
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("ux_rehab_attempt_number") == true)
        {
            throw new InvalidOperationException("Ese intento ya fue registrado.");
        }
    }

    private async Task<RehabilitationCase> LoadMutable(Guid schoolId, Guid caseId) =>
        await _context.RehabilitationCases
            .Include(c => c.Subjects).ThenInclude(s => s.Attempts)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.SchoolId == schoolId)
        ?? throw new InvalidOperationException("El expediente no pertenece a este colegio.");

    private static RehabOpening DescribeInactive(RosterStudent student)
    {
        var incomplete = student.Subjects.Any(s => s.Annual is null);
        var reason = incomplete
            ? "No hay política activa. Hay materias sin nota; no se clasifican como aprobadas."
            : "No hay política activa. Sigue el flujo regular.";
        return new RehabOpening(RehabilitationRules.Regular, 0, reason, [], student.Transferred);
    }

    private static RehabEnrollmentDecision DecisionFromCase(
        RehabilitationCase existing, IReadOnlyDictionary<Guid, List<string>> carriedByCase)
    {
        var decision = FromStatus(existing.Status, existing.Reason);
        if (existing.Status != RehabilitationRules.PromotedPending)
            return decision;
        var names = carriedByCase.TryGetValue(existing.Id, out var carriedNames)
            ? carriedNames
            : [];
        var carried = string.Join(", ", names);
        var message = string.IsNullOrWhiteSpace(carried)
            ? existing.Reason
            : $"{existing.Reason} Pasan al siguiente año: {carried}.";
        return decision with { Message = message, CarriedSubjects = carried };
    }

    private static RehabEnrollmentDecision DecisionFromOpening(RehabOpening opening)
    {
        if (opening.Outcome == RehabilitationRules.Regular || opening.Outcome == RehabilitationRules.OutOfScope)
            return new RehabEnrollmentDecision(false, false, false, null);
        if (opening.Outcome == RehabilitationRules.Pending)
            return new RehabEnrollmentDecision(true, false, true, "Hay una política de rehabilitación activa. Tres materias reprobadas no promocionan hasta cerrar el expediente.");
        return FromStatus(opening.Outcome, opening.Reason);
    }

    private static RehabEnrollmentDecision FromStatus(string status, string? reason) => status switch
    {
        RehabilitationRules.Promoted or RehabilitationRules.PromotedPending or RehabilitationRules.Regular
            => new RehabEnrollmentDecision(true, true, false, reason),
        RehabilitationRules.Pending or RehabilitationRules.AnotherAttempt or RehabilitationRules.Review
            or RehabilitationRules.CoursePending or RehabilitationRules.PromotionBlocked
            => new RehabEnrollmentDecision(true, false, true, reason),
        RehabilitationRules.Repeat => new RehabEnrollmentDecision(true, false, false, reason ?? "Repitencia. No promociona al grado siguiente."),
        _ => new RehabEnrollmentDecision(false, false, false, null)
    };

    private async Task SaveCase(RehabilitationCase rehabCase)
    {
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("Otro usuario cerró este expediente al mismo tiempo.");
        }
    }

    private static DateOnly PanamaToday()
    {
        try
        {
            return SchoolClock.LocalToday(TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("America/Panama"));
        }
        catch (TimeZoneNotFoundException)
        {
            return DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5));
        }
    }

    private async Task<AcademicYear> OwnYear(Guid schoolId, Guid yearId) =>
        await _context.AcademicYears.FirstOrDefaultAsync(y => y.Id == yearId && y.SchoolId == schoolId)
        ?? throw new InvalidOperationException("El año lectivo no pertenece a este colegio.");

    private async Task<List<RosterStudent>> LoadRoster(
        Guid schoolId, Guid academicYearId, IReadOnlyCollection<Guid>? onlyStudents = null)
    {
        var only = onlyStudents?.Where(id => id != Guid.Empty).Distinct().ToList();
        if (only is { Count: 0 })
            return [];

        var assignmentQuery = _context.StudentAssignments.AsNoTracking()
            .Where(a => a.AcademicYearId == academicYearId
                && a.AcademicYear != null
                && a.AcademicYear.SchoolId == schoolId
                && a.Student.SchoolId == schoolId);
        if (only != null)
            assignmentQuery = assignmentQuery.Where(a => only.Contains(a.StudentId));

        var assignments = await assignmentQuery
            .Select(a => new RosterAssignmentRow(
                a.StudentId,
                a.IsActive,
                a.CreatedAt,
                a.GroupId,
                a.Grade != null ? a.Grade.Name : "",
                a.Group == null
                    ? ""
                    : a.Group.ShiftNavigation != null
                        ? (a.Group.ShiftNavigation.Name ?? "")
                        : (a.Group.Shift ?? "")))
            .ToListAsync();
        var byStudent = assignments.GroupBy(a => a.StudentId).ToList();
        var ids = byStudent.Select(g => g.Key).ToList();
        var users = await _context.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id) && u.SchoolId == schoolId)
            .Select(u => new { u.Id, u.LastName, u.Name })
            .ToListAsync();
        var scores = ids.Count == 0
            ? []
            : await RehabRosterQueries.ProjectedScores(
                _context.StudentActivityScores.AsNoTracking(), schoolId, academicYearId, ids).ToListAsync();
        var scoresByStudent = scores.GroupBy(s => s.StudentId).ToDictionary(g => g.Key, g => g.ToList());
        var active = await ActivePolicyAsync(schoolId, academicYearId);
        var official = active?.AnnualBasis == RehabilitationRules.AnnualOfficial;
        var trimesters = official
            ? await _context.Trimesters.AsNoTracking()
                .Where(t => t.AcademicYearId == academicYearId && (t.SchoolId == schoolId || t.SchoolId == null) && t.IsActive)
                .OrderBy(t => t.Order)
                .Select(t => t.Name)
                .ToListAsync()
            : [];
        var validations = official
            ? await ValidationMapAsync(schoolId, academicYearId, ids)
            : new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var priors = official ? await PriorObligationsAsync(schoolId, academicYearId, ids) : new Dictionary<Guid, List<RehabSubjectInput>>();
        var usersById = users.ToDictionary(u => u.Id);
        var rows = new List<RosterStudent>();
        foreach (var group in byStudent)
        {
            if (!usersById.TryGetValue(group.Key, out var user))
                continue;
            var current = group.OrderByDescending(a => a.IsActive).ThenByDescending(a => a.CreatedAt).First();
            var studentScores = scoresByStudent.TryGetValue(group.Key, out var own) ? own : [];
            var studentKey = group.Key.ToString();
            var studentValidations = validations
                .Where(pair => pair.Key.StartsWith(studentKey + "|", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(pair => pair.Key[(studentKey.Length + 1)..], pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            var subjects = official
                ? RehabRosterMath.BuildOfficialSubjects(studentScores, trimesters, studentValidations)
                : RehabRosterMath.BuildFromProjection(studentScores);
            if (priors.TryGetValue(group.Key, out var older))
                subjects.AddRange(older);
            rows.Add(new RosterStudent(
                group.Key,
                $"{user.LastName}, {user.Name}",
                current.GradeName ?? "",
                current.ShiftName ?? "",
                group.Select(a => a.GroupId).Distinct().Count() > 1,
                subjects));
        }
        return rows;
    }

    private async Task<Dictionary<string, decimal>> ValidationMapAsync(Guid schoolId, Guid academicYearId, IReadOnlyCollection<Guid> studentIds)
    {
        var rows = await _context.TrimesterOfficialValidations.AsNoTracking()
            .Where(v => v.SchoolId == schoolId && v.AcademicYearId == academicYearId && studentIds.Contains(v.StudentId))
            .Select(v => new { v.StudentId, v.SubjectName, v.Trimester, v.OfficialGrade })
            .ToListAsync();
        return rows.ToDictionary(
            v => v.StudentId + "|" + RehabRosterMath.ValidationKey(v.SubjectName, v.Trimester),
            v => v.OfficialGrade,
            StringComparer.OrdinalIgnoreCase);
    }

    private async Task<Dictionary<Guid, List<RehabSubjectInput>>> PriorObligationsAsync(
        Guid schoolId, Guid academicYearId, IReadOnlyCollection<Guid> studentIds)
    {
        var lines = await (
            from line in _context.RehabilitationSubjectLines.AsNoTracking()
            join rehabCase in _context.RehabilitationCases.AsNoTracking() on line.CaseId equals rehabCase.Id
            join year in _context.AcademicYears.AsNoTracking() on rehabCase.AcademicYearId equals year.Id
            where studentIds.Contains(rehabCase.StudentId)
                && rehabCase.SchoolId == schoolId
                && rehabCase.AcademicYearId != academicYearId
                && !line.Passed
                && (line.Carried || rehabCase.Status == RehabilitationRules.CoursePending || rehabCase.Status == RehabilitationRules.PromotionBlocked)
            select new { rehabCase.StudentId, rehabCase.AcademicYearId, line.SubjectName, YearName = year.Name }
        ).ToListAsync();
        if (lines.Count == 0)
            return new Dictionary<Guid, List<RehabSubjectInput>>();
        var yearIds = lines.Select(l => l.AcademicYearId).Distinct().ToList();
        var grades = await _context.StudentAssignments.AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentId) && a.AcademicYearId != null && yearIds.Contains(a.AcademicYearId.Value))
            .Select(a => new { a.StudentId, a.AcademicYearId, Grade = a.Grade != null ? a.Grade.Name : "" })
            .ToListAsync();
        var result = new Dictionary<Guid, List<RehabSubjectInput>>();
        foreach (var line in lines)
        {
            var grade = grades.FirstOrDefault(g => g.StudentId == line.StudentId && g.AcademicYearId == line.AcademicYearId)?.Grade;
            var origin = string.Join(" ", new[] { grade, line.YearName }.Where(p => !string.IsNullOrWhiteSpace(p)));
            if (!result.TryGetValue(line.StudentId, out var list))
            {
                list = [];
                result[line.StudentId] = list;
            }
            list.Add(new RehabSubjectInput(line.SubjectName, null, null, origin, true));
        }
        return result;
    }

    private async Task<List<RehabRosterScore>> ScoresOf(Guid schoolId, Guid academicYearId, Guid studentId) =>
        await RehabRosterQueries.ProjectedScores(
            _context.StudentActivityScores.AsNoTracking(), schoolId, academicYearId, [studentId]).ToListAsync();

    private async Task<bool> BulletinStillBlockedAsync(Guid schoolId, RehabilitationCase rehabCase)
    {
        if (rehabCase.Policy?.AnnualBasis != RehabilitationRules.AnnualOfficial)
        {
            var policy = await _context.RehabilitationPolicies.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == rehabCase.PolicyId);
            if (policy?.AnnualBasis != RehabilitationRules.AnnualOfficial)
                return true;
        }
        var reading = await DescribeBulletinAsync(schoolId, rehabCase.AcademicYearId, rehabCase.StudentId);
        return reading.Blocked;
    }

    private async Task<BulletinReading> DescribeBulletinAsync(Guid schoolId, Guid academicYearId, Guid studentId)
    {
        var rows = await ScoresOf(schoolId, academicYearId, studentId);
        var slots = RehabRosterMath.BulletinSlots(rows);
        if (slots.Count == 0)
            return new BulletinReading(true, RehabilitationRules.BulletinBlockedReason + " No hay una nota trimestral oficial respaldada en el grupo de origen ni en el de destino.");
        var validations = await _context.TrimesterOfficialValidations.AsNoTracking()
            .Where(v => v.SchoolId == schoolId && v.AcademicYearId == academicYearId && v.StudentId == studentId)
            .Select(v => new TransferBulletinRules.Validation(v.Trimester, v.OfficialGrade))
            .ToListAsync();
        var blocked = new List<string>();
        var annuals = new List<string>();
        foreach (var subject in rows.Where(s => s.SubjectId != null).GroupBy(s => s.SubjectId))
        {
            var name = subject.Select(s => s.SubjectName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "Materia";
            var reading = TransferBulletinRules.Resolve(name, RehabRosterMath.BulletinSlots(subject), validations);
            if (reading.Blocked && reading.Reason != null)
                blocked.Add(reading.Reason);
            else if (reading.Officials.Count == 3)
            {
                var annual = RehabilitationRules.AnnualFromThreeOfficial(
                    reading.Officials[0], reading.Officials[1], reading.Officials[2], out _);
                if (annual is decimal value)
                    annuals.Add($"{name} {value:0.0}");
            }
        }
        if (blocked.Count == 0)
        {
            var saved = await _context.TrimesterOfficialValidations.AsNoTracking()
                .Where(row => row.SchoolId == schoolId && row.AcademicYearId == academicYearId && row.StudentId == studentId)
                .OrderBy(row => row.SubjectName).ThenBy(row => row.Trimester)
                .Select(row => row.SubjectName + " " + row.Trimester + ": nota oficial " + row.OfficialGrade.ToString("0.0"))
                .ToListAsync();
            var detail = "Cada trimestre oficial usa un solo grupo, o Dirección ya validó la nota. No se promediaron parciales.";
            if (saved.Count > 0)
                detail += " " + string.Join(". ", saved) + ".";
            if (annuals.Count > 0)
                detail += " Nota anual " + string.Join(", ", annuals) + ".";
            return new BulletinReading(false, detail);
        }
        return new BulletinReading(true, string.Join(" ", blocked.Distinct()));
    }

    private sealed record BulletinReading(bool Blocked, string? Detail);

    private static void ValidateDraft(RehabDraft draft)
    {
        if (RehabilitationRules.ParseCounts(draft.EligibleCounts).Count == 0)
            throw new InvalidOperationException("Indique al menos un conteo admitido, por ejemplo 1, 2 o 3.");
        if (draft.AttemptsPerSubject < 1 || draft.AttemptsPerSubject > 4)
            throw new InvalidOperationException("Cada materia admite entre 1 y 4 oportunidades.");
        if (draft.PassingGrade < 1 || draft.PassingGrade > 5)
            throw new InvalidOperationException("La nota mínima debe estar entre 1.0 y 5.0.");
        if (draft.PartialMode == RehabilitationRules.PartialPromote && draft.MaxPendingToPromote < 1)
            throw new InvalidOperationException("Indique cuántas materias pendientes permiten la promoción.");
        if (draft.OfficialMode == RehabilitationRules.OfficialCapped && draft.PublishedCap is null)
            throw new InvalidOperationException("El tope de la nota publicada es obligatorio en esa opción.");
        draft.EligibleCounts = RehabilitationRules.NormalizeCounts(RehabilitationRules.ParseCounts(draft.EligibleCounts));
        draft.PassingGrade = RehabilitationRules.TruncateOneDecimal(draft.PassingGrade);
        if (draft.PublishedCap is decimal cap)
            draft.PublishedCap = RehabilitationRules.TruncateOneDecimal(cap);
    }

    private static void EnsureWindow(RehabilitationPolicy policy, int attemptNumber)
    {
        if (string.IsNullOrWhiteSpace(policy.AttemptWindowsJson))
            return;
        var today = PanamaToday();
        foreach (var piece in policy.AttemptWindowsJson.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = piece.Split('|');
            if (parts.Length != 3 || !int.TryParse(parts[0], out var number) || number != attemptNumber)
                continue;
            if (!DateOnly.TryParse(parts[1], out var from) || !DateOnly.TryParse(parts[2], out var to))
                throw new InvalidOperationException("La ventana de la oportunidad no es válida.");
            if (today < from || today > to)
                throw new InvalidOperationException($"La oportunidad {attemptNumber} solo se registra del {from:dd/MM/yyyy} al {to:dd/MM/yyyy}.");
        }
    }

    private static void Copy(RehabDraft draft, RehabilitationPolicy entity)
    {
        entity.EligibleCounts = draft.EligibleCounts;
        entity.OutOfRangeOutcome = draft.OutOfRangeOutcome is RehabilitationRules.OutReview or RehabilitationRules.OutBlocked
            ? draft.OutOfRangeOutcome
            : RehabilitationRules.OutRepeat;
        entity.AllGrades = draft.AllGrades;
        entity.GradeNames = draft.AllGrades ? null : draft.GradeNames;
        entity.AllShifts = draft.AllShifts;
        entity.ShiftNames = draft.AllShifts ? null : draft.ShiftNames;
        entity.AttemptsPerSubject = draft.AttemptsPerSubject;
        entity.AttemptWindowsJson = string.IsNullOrWhiteSpace(draft.AttemptWindowsJson) ? null : draft.AttemptWindowsJson.Trim();
        entity.PartialMode = draft.PartialMode is RehabilitationRules.PartialPromote or RehabilitationRules.PartialRetry or RehabilitationRules.PartialCourse
            ? draft.PartialMode
            : RehabilitationRules.PartialRepeat;
        entity.MaxPendingToPromote = draft.MaxPendingToPromote;
        entity.CarryPending = draft.CarryPending;
        entity.PassingGrade = draft.PassingGrade;
        entity.OfficialMode = draft.OfficialMode;
        entity.PublishedCap = draft.OfficialMode == RehabilitationRules.OfficialCapped ? draft.PublishedCap : null;
        entity.AnnualBasis = draft.AnnualBasis is RehabilitationRules.AnnualSynthetic or RehabilitationRules.AnnualOfficial
            ? draft.AnnualBasis
            : RehabilitationRules.AnnualPending;
        entity.MissingRecordOutcome = draft.MissingRecordOutcome is RehabilitationRules.OutRepeat or RehabilitationRules.OutReview
            ? draft.MissingRecordOutcome
            : null;
    }

    private static RehabPolicy ToRule(RehabilitationPolicy policy, bool forceActive = false) => new()
    {
        IsActive = forceActive || policy.Status == RehabilitationRulesStatus.Active,
        EligibleCounts = policy.EligibleCounts,
        OutOfRangeOutcome = policy.OutOfRangeOutcome,
        AllGrades = policy.AllGrades,
        GradeNames = policy.GradeNames,
        AllShifts = policy.AllShifts,
        ShiftNames = policy.ShiftNames,
        AttemptsPerSubject = policy.AttemptsPerSubject,
        PartialMode = policy.PartialMode,
        MaxPendingToPromote = policy.MaxPendingToPromote,
        CarryPending = policy.CarryPending,
        PassingGrade = policy.PassingGrade,
        OfficialMode = policy.OfficialMode,
        PublishedCap = policy.PublishedCap,
        AttemptWindows = policy.AttemptWindowsJson,
        MissingRecordOutcome = policy.MissingRecordOutcome,
        AnnualBasis = policy.AnnualBasis
    };

    private async Task Audit(Guid schoolId, Guid actorId, Guid? policyId, Guid? caseId, string action, string detail)
    {
        _context.RehabilitationAudits.Add(new RehabilitationAudit
        {
            Id = Guid.NewGuid(),
            SchoolId = schoolId,
            PolicyId = policyId,
            CaseId = caseId,
            ActorId = actorId,
            At = DateTime.UtcNow,
            Action = action,
            Detail = detail
        });
        await Task.CompletedTask;
    }

    private sealed record RosterAssignmentRow(
        Guid StudentId, bool IsActive, DateTime? CreatedAt, Guid GroupId, string? GradeName, string? ShiftName);

    private sealed record RosterStudent(Guid StudentId, string Name, string Grade, string Shift, bool Transferred, List<RehabSubjectInput> Subjects);
}
