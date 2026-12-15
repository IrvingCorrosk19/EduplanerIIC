using Microsoft.EntityFrameworkCore;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;
using SchoolManager.ViewModels;

namespace SchoolManager.Services.Implementations;

public class PrematriculationService : IPrematriculationService
{
    private readonly SchoolDbContext _context;
    private readonly ILogger<PrematriculationService> _logger;
    private readonly IEmailService? _emailService;
    private readonly IMessagingService? _messagingService;
    private readonly IAcademicYearService _academicYearService;
    private readonly IEnrollmentPlacementService _enrollmentPlacementService;
    private readonly IRehabilitationGate? _rehabilitation;
    private const decimal NOTA_MINIMA_APROBACION = 3.0m;

    public PrematriculationService(
        SchoolDbContext context,
        ILogger<PrematriculationService> logger,
        IAcademicYearService academicYearService,
        IEnrollmentPlacementService enrollmentPlacementService,
        IEmailService? emailService = null,
        IMessagingService? messagingService = null,
        IRehabilitationGate? rehabilitation = null)
    {
        _context = context;
        _logger = logger;
        _academicYearService = academicYearService;
        _rehabilitation = rehabilitation;
        _enrollmentPlacementService = enrollmentPlacementService;
        _emailService = emailService;
        _messagingService = messagingService;
    }

    public async Task<Prematriculation?> GetByIdAsync(Guid id)
    {
        return await _context.Prematriculations
            .Include(p => p.Student)
            .Include(p => p.Parent)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .Include(p => p.PrematriculationPeriod)
            .Include(p => p.Payments)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<Prematriculation?> GetByCodeAsync(string code)
    {
        return await _context.Prematriculations
            .Include(p => p.Student)
            .Include(p => p.Parent)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .Include(p => p.PrematriculationPeriod)
            .Include(p => p.Payments)
            .FirstOrDefaultAsync(p => p.PrematriculationCode == code);
    }

    public async Task<List<PrematriculationDto>> GetByStudentAsync(Guid studentId)
    {
        return await _context.Prematriculations
            .Where(p => p.StudentId == studentId)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .Include(p => p.Parent)
            .Include(p => p.Payments)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PrematriculationDto
            {
                Id = p.Id,
                SchoolId = p.SchoolId,
                StudentId = p.StudentId,
                StudentName = $"{p.Student.Name} {p.Student.LastName}",
                StudentDocumentId = p.Student.DocumentId ?? "",
                ParentId = p.ParentId,
                ParentName = p.Parent != null ? $"{p.Parent.Name} {p.Parent.LastName}" : null,
                GradeId = p.GradeId,
                GradeName = p.Grade != null ? p.Grade.Name : null,
                GroupId = p.GroupId,
                GroupName = p.Group != null ? p.Group.Name : null,
                PrematriculationPeriodId = p.PrematriculationPeriodId,
                Status = p.Status,
                FailedSubjectsCount = p.FailedSubjectsCount,
                AcademicConditionValid = p.AcademicConditionValid,
                RejectionReason = p.RejectionReason,
                PrematriculationCode = p.PrematriculationCode,
                CreatedAt = p.CreatedAt,
                PaymentDate = p.PaymentDate,
                MatriculationDate = p.MatriculationDate,
                Payments = p.Payments.Select(pay => new PaymentDto
                {
                    Id = pay.Id,
                    Amount = pay.Amount,
                    ReceiptNumber = pay.ReceiptNumber,
                    PaymentStatus = pay.PaymentStatus,
                    PaymentDate = pay.PaymentDate,
                    CreatedAt = pay.CreatedAt
                }).ToList()
            })
            .ToListAsync();
    }

    public async Task<List<PrematriculationDto>> GetByParentAsync(Guid parentId)
    {
        return await _context.Prematriculations
            .Where(p => p.ParentId == parentId)
            .Include(p => p.Student)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .Include(p => p.Payments)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PrematriculationDto
            {
                Id = p.Id,
                SchoolId = p.SchoolId,
                StudentId = p.StudentId,
                StudentName = $"{p.Student.Name} {p.Student.LastName}",
                StudentDocumentId = p.Student.DocumentId ?? "",
                GradeId = p.GradeId,
                GradeName = p.Grade != null ? p.Grade.Name : null,
                GroupId = p.GroupId,
                GroupName = p.Group != null ? p.Group.Name : null,
                PrematriculationPeriodId = p.PrematriculationPeriodId,
                Status = p.Status,
                FailedSubjectsCount = p.FailedSubjectsCount,
                AcademicConditionValid = p.AcademicConditionValid,
                PrematriculationCode = p.PrematriculationCode,
                CreatedAt = p.CreatedAt,
                PaymentDate = p.PaymentDate,
                MatriculationDate = p.MatriculationDate
            })
            .ToListAsync();
    }

    public async Task<List<PrematriculationDto>> GetByGroupAsync(Guid groupId)
    {
        return await _context.Prematriculations
            .Where(p => p.GroupId == groupId && (p.Status == "Prematriculado" || p.Status == "Matriculado"))
            .Include(p => p.Student)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .OrderBy(p => p.Student.Name)
            .Select(p => new PrematriculationDto
            {
                Id = p.Id,
                StudentId = p.StudentId,
                StudentName = $"{p.Student.Name} {p.Student.LastName}",
                StudentDocumentId = p.Student.DocumentId ?? "",
                Status = p.Status,
                PrematriculationCode = p.PrematriculationCode
            })
            .ToListAsync();
    }

    public async Task<List<PrematriculationDto>> GetByPeriodAsync(Guid periodId)
    {
        return await _context.Prematriculations
            .Where(p => p.PrematriculationPeriodId == periodId)
            .Include(p => p.Student)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .Include(p => p.Parent)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PrematriculationDto
            {
                Id = p.Id,
                StudentId = p.StudentId,
                StudentName = $"{p.Student.Name} {p.Student.LastName}",
                Status = p.Status,
                PrematriculationCode = p.PrematriculationCode,
                CreatedAt = p.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<List<AvailableGroupsDto>> GetAvailableGroupsAsync(Guid schoolId, Guid? gradeId)
    {
        var query = _context.Groups.Where(g => g.SchoolId == schoolId);
        
        if (gradeId.HasValue)
        {
            // Filtrar por grado si se especifica
            query = query.Where(g => _context.SubjectAssignments
                .Any(sa => sa.GroupId == g.Id && sa.GradeLevelId == gradeId.Value));
        }

        var groups = await query.ToListAsync();

        var result = new List<AvailableGroupsDto>();

        // Obtener todas las prematrículas que reservan cupos de una vez para mejorar rendimiento
        var groupIds = groups.Select(g => g.Id).ToList();
        var reservedPrematriculations = await _context.Prematriculations
            .Where(p => groupIds.Contains(p.GroupId ?? Guid.Empty) 
                && (p.Status == "Prematriculado" || p.Status == "Pagado" || p.Status == "Matriculado"))
            .GroupBy(p => p.GroupId)
            .ToDictionaryAsync(g => g.Key ?? Guid.Empty, g => g.Count());

        // MEJORADO: Contar estudiantes activos directamente desde la BD sin Include
        // Esto evita problemas cuando academic_year_id aún no existe
        var activeStudentCounts = await _context.StudentAssignments
            .Where(sa => groupIds.Contains(sa.GroupId) && sa.IsActive)
            .GroupBy(sa => sa.GroupId)
            .ToDictionaryAsync(g => g.Key, g => g.Count());

        foreach (var group in groups)
        {
            // Contar estudiantes activos desde el diccionario
            var currentStudents = activeStudentCounts.ContainsKey(group.Id) 
                ? activeStudentCounts[group.Id] 
                : 0;

            // Contar prematrículas que reservan cupos para este grupo
            var reservedSpots = reservedPrematriculations.ContainsKey(group.Id) 
                ? reservedPrematriculations[group.Id] 
                : 0;

            var totalOccupied = currentStudents + reservedSpots;
            var maxCapacity = group.MaxCapacity ?? int.MaxValue;
            var availableSpots = maxCapacity - totalOccupied;
            
            result.Add(new AvailableGroupsDto
            {
                GroupId = group.Id,
                GroupName = group.Name,
                GradeName = group.Grade,
                Shift = group.Shift, // Incluir jornada del grupo
                CurrentStudents = currentStudents,
                MaxCapacity = maxCapacity,
                AvailableSpots = Math.Max(0, availableSpots),
                IsAvailable = availableSpots > 0
            });
        }

        return result.OrderBy(g => g.GroupName).ToList();
    }

    public async Task<int> GetFailedSubjectsCountAsync(Guid studentId)
    {
        // Obtener todas las calificaciones del estudiante
        var scores = await _context.StudentActivityScores
            .Include(s => s.Activity)
            .Where(s => s.StudentId == studentId && s.Activity != null)
            .ToListAsync();

        if (!scores.Any())
            return 0;

        // Agrupar por materia y calcular promedio
        var materias = scores
            .Where(s => s.Activity!.SubjectId.HasValue)
            .GroupBy(s => s.Activity!.SubjectId!.Value)
            .Select(g => new
            {
                SubjectId = g.Key,
                PromedioMateria = g.Average(s => (decimal)(s.Score ?? 0))
            })
            .ToList();

        // Contar materias reprobadas (promedio < 3.0)
        return materias.Count(m => m.PromedioMateria < NOTA_MINIMA_APROBACION);
    }

    public async Task<Prematriculation> CreatePrematriculationAsync(PrematriculationCreateDto dto, Guid? parentId)
    {
        var period = await _context.PrematriculationPeriods
            .Include(p => p.AcademicYear)
            .FirstOrDefaultAsync(p => p.Id == dto.PrematriculationPeriodId)
            ?? throw new Exception("Período de prematrícula no encontrado");

        var now = DateTime.UtcNow;
        if (!PrematriculationWorkflow.PeriodAcceptsRequests(period.IsActive, period.StartDate, period.EndDate, now))
            throw new Exception("El período de prematrícula no está disponible");

        var student = await _context.Users.FirstOrDefaultAsync(u => u.Id == dto.StudentId)
            ?? throw new Exception("Estudiante no encontrado");
        if (!GuardianLinkRules.IsStudentRole(student.Role))
            throw new Exception("El usuario seleccionado no es un estudiante.");
        var schoolId = student.SchoolId ?? throw new Exception("Estudiante no tiene escuela asignada");
        if (period.SchoolId != schoolId)
            throw new Exception("El estudiante no pertenece a la escuela del período");

        if (dto.GradeId == Guid.Empty || dto.GroupId == Guid.Empty)
            throw new Exception("Debe indicar grado y grupo del catálogo.");

        var grade = await _context.GradeLevels.FirstOrDefaultAsync(g => g.Id == dto.GradeId);
        var group = await _context.Groups.Include(g => g.ShiftNavigation)
            .FirstOrDefaultAsync(g => g.Id == dto.GroupId);
        if (grade == null || group == null)
            throw new Exception("Grado o grupo no válido.");
        var catalogError = EnrollmentPlacementRules.ValidateCatalogScope(
            grade.SchoolId, group.SchoolId, group.ShiftNavigation?.SchoolId, schoolId, dto.GradeId, dto.GroupId);
        if (catalogError != null)
            throw new Exception(catalogError);
        if (!string.IsNullOrWhiteSpace(group.Grade) &&
            !string.Equals(group.Grade.Trim(), grade.Name.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new Exception("El grupo no corresponde al grado seleccionado.");

        var existingPrematriculation = await _context.Prematriculations
            .Where(p => p.StudentId == dto.StudentId
                && p.PrematriculationPeriodId == dto.PrematriculationPeriodId
                && p.Status != PrematriculationWorkflow.Cancelado
                && p.Status != PrematriculationWorkflow.Rechazado)
            .FirstOrDefaultAsync();
        if (existingPrematriculation != null)
            throw new Exception($"El estudiante ya tiene una prematrícula activa para este período con estado: {existingPrematriculation.Status}");

        var isNewStudent = await IsNewStudentAsync(dto.StudentId);
        if (isNewStudent)
        {
            var hasDocuments = await ValidateRequiredDocumentsAsync(dto.StudentId);
            if (!hasDocuments)
                throw new Exception("El estudiante de nuevo ingreso debe tener documentos completos (cédula, fecha de nacimiento, nombre completo y contacto)");
        }

        int failedSubjects = 0;
        bool academicConditionValid = true;
        if (!isNewStudent)
        {
            failedSubjects = await GetFailedSubjectsCountAsync(dto.StudentId);
            var rehab = _rehabilitation == null || period.AcademicYearId is not Guid rehabYear
                ? null
                : await _rehabilitation.DecideAsync(schoolId, rehabYear, dto.StudentId);
            if (rehab is { Applies: true, Block: true })
                throw new Exception(rehab.Message ?? "La rehabilitación académica no permite esta prematrícula.");
            if (rehab is { Applies: true, Promotes: false })
            {
                var currentGrade = await _context.StudentAssignments.AsNoTracking()
                    .Include(a => a.Grade)
                    .Where(a => a.StudentId == dto.StudentId && a.IsActive && a.AcademicYearId == period.AcademicYearId)
                    .Select(a => a.Grade!.Name)
                    .FirstOrDefaultAsync();
                if (!string.IsNullOrWhiteSpace(currentGrade) &&
                    !string.Equals(currentGrade.Trim(), grade.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Repitencia. No promociona al grado siguiente.");
                academicConditionValid = true;
            }
            else if (rehab is { Applies: true, Promotes: true })
            {
                academicConditionValid = true;
            }
            else
                academicConditionValid = failedSubjects <= 3;
            if (!academicConditionValid)
                throw new Exception($"El estudiante no puede participar en la prematrícula por exceder el límite de materias reprobadas ({failedSubjects} materias reprobadas, máximo permitido: 3)");
        }

        var hasCapacity = await CheckGroupCapacityAsync(dto.GroupId);
        if (!hasCapacity)
            throw new Exception("El grupo seleccionado no tiene cupos disponibles");

        var prematriculation = new Prematriculation
        {
            Id = Guid.NewGuid(),
            SchoolId = schoolId,
            StudentId = dto.StudentId,
            ParentId = parentId,
            GradeId = dto.GradeId,
            GroupId = dto.GroupId,
            PrematriculationPeriodId = dto.PrematriculationPeriodId,
            Status = PrematriculationWorkflow.Prematriculado,
            FailedSubjectsCount = failedSubjects,
            AcademicConditionValid = academicConditionValid,
            PrematriculationCode = await GeneratePrematriculationCodeAsync(),
            CreatedAt = DateTime.UtcNow
        };
        _context.Prematriculations.Add(prematriculation);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pg && pg.SqlState == "23505")
        {
            throw new Exception("El estudiante ya tiene una prematrícula activa para este período.");
        }

        _context.PrematriculationHistories.Add(new PrematriculationHistory
        {
            Id = Guid.NewGuid(),
            PrematriculationId = prematriculation.Id,
            PreviousStatus = PrematriculationWorkflow.Pendiente,
            NewStatus = PrematriculationWorkflow.Prematriculado,
            ChangedBy = parentId,
            ChangedAt = DateTime.UtcNow,
            AdditionalInfo = "Solicitud enviada"
        });
        await _context.SaveChangesAsync();
        return prematriculation;
    }

    public async Task<Prematriculation> AutoAssignGroupAsync(Guid prematriculationId)
    {
        var prematriculation = await _context.Prematriculations
            .Include(p => p.Grade)
            .Include(p => p.PrematriculationPeriod)
            .Include(p => p.Student)
            .FirstOrDefaultAsync(p => p.Id == prematriculationId);

        if (prematriculation == null || !prematriculation.GradeId.HasValue)
            throw new Exception("Prematrícula o grado no válido");

        // Obtener grupos disponibles para el grado
        var availableGroups = await GetAvailableGroupsAsync(
            prematriculation.SchoolId, 
            prematriculation.GradeId);

        // Filtrar solo los que tienen cupos
        var groupsWithCapacity = availableGroups
            .Where(g => g.IsAvailable)
            .ToList();

        if (!groupsWithCapacity.Any())
            throw new Exception("No hay grupos disponibles con cupos para asignar");

        // Si el período tiene asignación automática por jornada y el estudiante tiene jornada
        var period = prematriculation.PrematriculationPeriod;
        var studentShift = prematriculation.Student?.Shift;

        if (period.AutoAssignByShift && !string.IsNullOrEmpty(studentShift))
        {
            // Obtener grupos con la misma jornada directamente de la base de datos
            var groupsWithSameShiftIds = await _context.Groups
                .Where(g => g.SchoolId == prematriculation.SchoolId && 
                           !string.IsNullOrEmpty(g.Shift) &&
                           g.Shift.ToLower() == studentShift.ToLower())
                .Select(g => g.Id)
                .ToListAsync();

            // Filtrar grupos disponibles que tienen la misma jornada
            var groupsWithSameShift = groupsWithCapacity
                .Where(g => groupsWithSameShiftIds.Contains(g.GroupId))
                .OrderBy(g => g.CurrentStudents)
                .ToList();

            if (groupsWithSameShift.Any())
            {
                var assignedGroupSameShift = groupsWithSameShift.First();
                prematriculation.GroupId = assignedGroupSameShift.GroupId;
                prematriculation.UpdatedAt = DateTime.UtcNow;

                _context.Prematriculations.Update(prematriculation);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Grupo {GroupId} (jornada {Shift}) asignado automáticamente a prematrícula {PrematriculationId} manteniendo la jornada del estudiante", 
                    assignedGroupSameShift.GroupId, studentShift, prematriculationId);

                return prematriculation;
            }
            else
            {
                _logger.LogWarning("No hay grupos disponibles con la jornada {Shift} del estudiante, se asignará cualquier grupo disponible", 
                    studentShift);
            }
        }

        // Si no hay grupos con la misma jornada o no se requiere asignación por jornada,
        // asignar el grupo con menos estudiantes
        var assignedGroupAny = groupsWithCapacity
            .OrderBy(g => g.CurrentStudents)
            .First();
        
        prematriculation.GroupId = assignedGroupAny.GroupId;
        prematriculation.UpdatedAt = DateTime.UtcNow;

        _context.Prematriculations.Update(prematriculation);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Grupo {GroupId} asignado automáticamente a prematrícula {PrematriculationId}", 
            assignedGroupAny.GroupId, prematriculationId);

        return prematriculation;
    }

    public async Task<bool> ValidateAcademicConditionAsync(Guid studentId)
    {
        // Si es estudiante nuevo, no requiere validación de condición académica
        var isNewStudent = await IsNewStudentAsync(studentId);
        if (isNewStudent)
            return true;
        
        var failedSubjects = await GetFailedSubjectsCountAsync(studentId);
        return failedSubjects <= 3;
    }

    public async Task<List<PrematriculationDto>> ListInboxAsync(
        Guid schoolId, Guid? yearId, Guid? periodId, string? status, string? search)
    {
        var query = _context.Prematriculations
            .Include(p => p.Student)
            .Include(p => p.Grade)
            .Include(p => p.Group).ThenInclude(g => g!.ShiftNavigation)
            .Include(p => p.PrematriculationPeriod).ThenInclude(pe => pe.AcademicYear)
            .Include(p => p.Parent)
            .Where(p => p.SchoolId == schoolId);

        if (periodId.HasValue)
            query = query.Where(p => p.PrematriculationPeriodId == periodId.Value);
        if (yearId.HasValue)
            query = query.Where(p => p.PrematriculationPeriod.AcademicYearId == yearId.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(p => p.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            query = query.Where(p =>
                (p.Student.Name + " " + p.Student.LastName).ToLower().Contains(q)
                || (p.Student.DocumentId ?? "").ToLower().Contains(q)
                || (p.PrematriculationCode ?? "").ToLower().Contains(q));
        }

        var rows = await query.OrderByDescending(p => p.CreatedAt).ToListAsync();
        return rows.Select(MapDto).ToList();
    }

    public async Task<PrematriculationDto?> GetDetailDtoAsync(Guid schoolId, Guid id)
    {
        var row = await _context.Prematriculations
            .Include(p => p.Student)
            .Include(p => p.Grade)
            .Include(p => p.Group).ThenInclude(g => g!.ShiftNavigation)
            .Include(p => p.PrematriculationPeriod).ThenInclude(pe => pe.AcademicYear)
            .Include(p => p.Parent)
            .Include(p => p.Payments)
            .FirstOrDefaultAsync(p => p.Id == id && p.SchoolId == schoolId);
        return row == null ? null : MapDto(row);
    }

    public async Task<Prematriculation> ApprovePrematriculationAsync(Guid prematriculationId, Guid approvedBy)
    {
        var prematriculation = await _context.Prematriculations
            .FirstOrDefaultAsync(p => p.Id == prematriculationId)
            ?? throw new Exception("Prematrícula no encontrada");
        if (!PrematriculationWorkflow.CanApprove(prematriculation.Status))
            throw new Exception("La solicitud no puede aprobarse en su estado actual.");

        var previous = prematriculation.Status;
        prematriculation.Status = PrematriculationWorkflow.Aprobado;
        prematriculation.ApprovedBy = approvedBy;
        prematriculation.ApprovedAt = DateTime.UtcNow;
        prematriculation.UpdatedAt = DateTime.UtcNow;
        _context.PrematriculationHistories.Add(new PrematriculationHistory
        {
            Id = Guid.NewGuid(),
            PrematriculationId = prematriculation.Id,
            PreviousStatus = previous,
            NewStatus = PrematriculationWorkflow.Aprobado,
            ChangedBy = approvedBy,
            ChangedAt = DateTime.UtcNow,
            AdditionalInfo = "Solicitud aprobada. La matrícula se confirma de forma manual."
        });
        await _context.SaveChangesAsync();
        return prematriculation;
    }

    public async Task<Prematriculation> ConfirmMatriculationAsync(Guid prematriculationId, Guid? confirmedBy = null)
    {
        var prematriculation = await _context.Prematriculations
            .Include(p => p.Payments)
            .Include(p => p.Student)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .Include(p => p.PrematriculationPeriod)
            .FirstOrDefaultAsync(p => p.Id == prematriculationId)
            ?? throw new Exception("Prematrícula no encontrada");

        if (prematriculation.Status == PrematriculationWorkflow.Matriculado)
            return prematriculation;
        if (!PrematriculationWorkflow.CanConfirm(prematriculation.Status))
            throw new Exception("Solo se confirma una solicitud aprobada. El pago no sustituye la confirmación.");

        var period = prematriculation.PrematriculationPeriod
            ?? await _context.PrematriculationPeriods.FirstOrDefaultAsync(p => p.Id == prematriculation.PrematriculationPeriodId)
            ?? throw new Exception("Período de prematrícula no encontrado");
        if (!period.AcademicYearId.HasValue)
            throw new Exception("El período no tiene año lectivo de destino.");

        var destYear = await _context.AcademicYears.FirstOrDefaultAsync(y => y.Id == period.AcademicYearId.Value)
            ?? throw new Exception("El año lectivo de destino no existe.");
        if (destYear.SchoolId != prematriculation.SchoolId)
            throw new Exception("El año lectivo no pertenece al colegio.");
        if (destYear.ClosedAt.HasValue)
            throw new Exception("No se puede confirmar la matrícula en un año lectivo cerrado.");

        if (!prematriculation.GradeId.HasValue || !prematriculation.GroupId.HasValue)
            throw new Exception("La solicitud debe tener grado y grupo del catálogo.");

        var grade = await _context.GradeLevels.FirstOrDefaultAsync(g => g.Id == prematriculation.GradeId.Value);
        var group = await _context.Groups.Include(g => g.ShiftNavigation)
            .FirstOrDefaultAsync(g => g.Id == prematriculation.GroupId.Value);
        if (grade == null || group == null)
            throw new Exception("Grado o grupo no válido.");
        var catalogError = EnrollmentPlacementRules.ValidateCatalogScope(
            grade.SchoolId, group.SchoolId, group.ShiftNavigation?.SchoolId,
            prematriculation.SchoolId, grade.Id, group.Id);
        if (catalogError != null)
            throw new Exception(catalogError);

        var requiredAmount = period.RequiredAmount > 0 ? period.RequiredAmount : 0;
        var totalPaid = prematriculation.Payments
            .Where(p => p.PaymentStatus == "Confirmado")
            .Sum(p => p.Amount);
        if (!PrematriculationWorkflow.PaymentMeetsRequirement(requiredAmount, totalPaid))
            throw new Exception($"El pago no está completo. Monto requerido: {requiredAmount:C}, pagado: {totalPaid:C}.");

        var previousStatus = prematriculation.Status;
        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;
        try
        {
            var hasOtherYear = await _context.StudentAssignments.AnyAsync(sa =>
                sa.StudentId == prematriculation.StudentId
                && sa.IsActive
                && sa.AcademicYearId != destYear.Id);

            var placement = await _enrollmentPlacementService.PlaceAsync(new EnrollmentPlacementRequest
            {
                SchoolId = prematriculation.SchoolId,
                StudentId = prematriculation.StudentId,
                AcademicYearId = destYear.Id,
                GradeId = prematriculation.GradeId.Value,
                GroupId = prematriculation.GroupId.Value,
                ShiftId = group.ShiftId,
                Operation = hasOtherYear ? EnrollmentOperation.Renewal : EnrollmentOperation.NewIntake,
                OperatorUserId = confirmedBy
            });

            Guid? assignmentId = placement.AssignmentId;
            if (!placement.Success)
            {
                if (placement.DuplicateRejected)
                {
                    var existing = await _context.StudentAssignments
                        .Where(sa => sa.StudentId == prematriculation.StudentId
                            && sa.AcademicYearId == destYear.Id
                            && sa.IsActive)
                        .OrderByDescending(sa => sa.CreatedAt)
                        .FirstOrDefaultAsync();
                    if (existing == null)
                        throw new Exception(placement.Message);
                    assignmentId = existing.Id;
                }
                else
                {
                    throw new Exception(placement.Message);
                }
            }

            prematriculation.Status = PrematriculationWorkflow.Matriculado;
            prematriculation.MatriculationDate = DateTime.UtcNow;
            prematriculation.UpdatedAt = DateTime.UtcNow;
            prematriculation.StudentAssignmentId = assignmentId;
            if (confirmedBy.HasValue)
                prematriculation.ConfirmedBy = confirmedBy.Value;

            _context.PrematriculationHistories.Add(new PrematriculationHistory
            {
                Id = Guid.NewGuid(),
                PrematriculationId = prematriculation.Id,
                PreviousStatus = previousStatus,
                NewStatus = PrematriculationWorkflow.Matriculado,
                ChangedBy = confirmedBy,
                ChangedAt = DateTime.UtcNow,
                AdditionalInfo = $"Matrícula confirmada. Grado: {grade.Name}, Grupo: {group.Name}, Año: {destYear.Name}"
            });
            await _context.SaveChangesAsync();
            if (tx != null)
                await tx.CommitAsync();
        }
        catch
        {
            if (tx != null)
                await tx.RollbackAsync();
            throw;
        }

        return prematriculation;
    }

    private static PrematriculationDto MapDto(Prematriculation p) => new()
    {
        Id = p.Id,
        SchoolId = p.SchoolId,
        StudentId = p.StudentId,
        StudentName = p.Student == null ? "" : $"{p.Student.Name} {p.Student.LastName}".Trim(),
        StudentDocumentId = p.Student?.DocumentId ?? "",
        ParentId = p.ParentId,
        ParentName = p.Parent == null ? null : $"{p.Parent.Name} {p.Parent.LastName}".Trim(),
        GradeId = p.GradeId,
        GradeName = p.Grade?.Name,
        GroupId = p.GroupId,
        GroupName = p.Group?.Name,
        ShiftId = p.Group?.ShiftId,
        ShiftName = p.Group?.ShiftNavigation?.Name ?? p.Group?.Shift ?? "",
        PrematriculationPeriodId = p.PrematriculationPeriodId,
        PeriodLabel = p.PrematriculationPeriod == null
            ? ""
            : $"{p.PrematriculationPeriod.StartDate:dd/MM/yyyy} – {p.PrematriculationPeriod.EndDate:dd/MM/yyyy}",
        AcademicYearId = p.PrematriculationPeriod?.AcademicYearId,
        AcademicYearName = p.PrematriculationPeriod?.AcademicYear?.Name ?? "",
        StudentAssignmentId = p.StudentAssignmentId,
        Status = p.Status,
        FailedSubjectsCount = p.FailedSubjectsCount,
        AcademicConditionValid = p.AcademicConditionValid,
        RejectionReason = p.RejectionReason,
        PrematriculationCode = p.PrematriculationCode,
        CreatedAt = p.CreatedAt,
        PaymentDate = p.PaymentDate,
        MatriculationDate = p.MatriculationDate,
        Payments = p.Payments?.Select(pay => new PaymentDto
        {
            Id = pay.Id,
            Amount = pay.Amount,
            ReceiptNumber = pay.ReceiptNumber,
            PaymentStatus = pay.PaymentStatus,
            PaymentDate = pay.PaymentDate,
            CreatedAt = pay.CreatedAt
        }).ToList()
    };

    public async Task<bool> CheckGroupCapacityAsync(Guid groupId, Guid? excludePrematriculationId = null)
    {
        var group = await _context.Groups.FindAsync(groupId);
        if (group == null)
            return false;

        // Contar estudiantes activos (con IsActive = true)
        var currentStudents = await _context.StudentAssignments
            .CountAsync(sa => sa.GroupId == groupId && sa.IsActive);

        // Contar prematrículas que reservan cupos (excluyendo la actual si se especifica)
        var reservedSpots = await _context.Prematriculations
            .CountAsync(p => p.GroupId == groupId
                && (excludePrematriculationId == null || p.Id != excludePrematriculationId.Value)
                && (p.Status == PrematriculationWorkflow.Prematriculado
                    || p.Status == PrematriculationWorkflow.Aprobado
                    || p.Status == PrematriculationWorkflow.Pagado
                    || p.Status == PrematriculationWorkflow.Matriculado));

        var totalOccupied = currentStudents + reservedSpots;
        var maxCapacity = group.MaxCapacity ?? int.MaxValue;
        return totalOccupied < maxCapacity;
    }

    public async Task<string> GeneratePrematriculationCodeAsync()
    {
        string code;
        bool isUnique = false;
        
        do
        {
            // Generar código: PRE-YYYYMMDD-HHMMSS-RANDOM
            var now = DateTime.UtcNow;
            var random = new Random().Next(1000, 9999);
            code = $"PRE-{now:yyyyMMdd}-{now:HHmmss}-{random}";
            
            isUnique = !await _context.Prematriculations
                .AnyAsync(p => p.PrematriculationCode == code);
        } while (!isUnique);

        return code;
    }

    public async Task<bool> IsNewStudentAsync(Guid studentId)
    {
        // Un estudiante es "nuevo" si no tiene:
        // 1. StudentAssignments previos (asignaciones a grupos)
        // 2. StudentActivityScores previos (calificaciones)
        var hasAssignments = await _context.StudentAssignments
            .AnyAsync(sa => sa.StudentId == studentId);
        
        var hasScores = await _context.StudentActivityScores
            .AnyAsync(sas => sas.StudentId == studentId);
        
        return !hasAssignments && !hasScores;
    }

    public async Task<bool> ValidateRequiredDocumentsAsync(Guid studentId)
    {
        var student = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == studentId);
        
        if (student == null)
            return false;
        
        // Validar documentos obligatorios
        var hasDocumentId = !string.IsNullOrEmpty(student.DocumentId);
        var hasDateOfBirth = student.DateOfBirth.HasValue;
        var hasName = !string.IsNullOrEmpty(student.Name) && !string.IsNullOrEmpty(student.LastName);
        
        // Para estudiantes nuevos, también validar información de contacto
        var hasContact = !string.IsNullOrEmpty(student.CellphonePrimary) || 
                         !string.IsNullOrEmpty(student.Email);
        
        return hasDocumentId && hasDateOfBirth && hasName && hasContact;
    }

    public async Task<bool> ValidateAgeForGradeAsync(Guid? gradeId, DateTime? dateOfBirth)
    {
        if (!dateOfBirth.HasValue || !gradeId.HasValue)
            return true; // Si no hay fecha de nacimiento o grado, no se puede validar
        
        var grade = await _context.GradeLevels
            .FirstOrDefaultAsync(g => g.Id == gradeId.Value);
        
        if (grade == null)
            return false;
        
        // Función helper para extraer número del grado
        int? ExtractGradeNumber(string? gradeName)
        {
            if (string.IsNullOrEmpty(gradeName))
                return null;
            
            var match = System.Text.RegularExpressions.Regex.Match(gradeName, @"(\d+)");
            if (match.Success && int.TryParse(match.Value, out int gradeNum))
                return gradeNum;
            
            return null;
        }
        
        var gradeNum = ExtractGradeNumber(grade.Name);
        if (!gradeNum.HasValue)
            return true; // Si no se puede extraer el número, no se puede validar
        
        // Calcular edad del estudiante
        var age = DateTime.UtcNow.Year - dateOfBirth.Value.Year;
        if (dateOfBirth.Value.Date > DateTime.UtcNow.AddYears(-age))
            age--; // Ajustar si aún no ha cumplido años
        
        // Calcular edad esperada para el grado
        // Fórmula: Edad esperada = Grado + 5 (ej: 1° = 6 años, 2° = 7 años, etc.)
        var expectedAge = gradeNum.Value + 5;
        
        // Permitir 2 años de diferencia (para estudiantes que repiten o avanzan rápido)
        var ageDifference = Math.Abs(age - expectedAge);
        
        // Para grados 1-5 (primaria): permitir 1-2 años de diferencia
        // Para grados 6-11 (secundaria): permitir hasta 3 años de diferencia
        var maxDifference = gradeNum.Value <= 5 ? 2 : 3;
        
        return ageDifference <= maxDifference;
    }

    public async Task<bool> ValidateParentRequiredAsync(Guid studentId)
    {
        var student = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == studentId);
        
        if (student == null || !student.DateOfBirth.HasValue)
            return true; // Si no hay estudiante o fecha de nacimiento, no se puede validar
        
        // Calcular edad
        var age = DateTime.UtcNow.Year - student.DateOfBirth.Value.Year;
        if (student.DateOfBirth.Value.Date > DateTime.UtcNow.AddYears(-age))
            age--; // Ajustar si aún no ha cumplido años
        
        // Si es menor de 18 años, requiere acudiente
        if (age < 18)
        {
            // Verificar en la tabla Students (si existe)
            var hasParentInStudents = await _context.Students
                .AnyAsync(s => s.Id == studentId && s.ParentId.HasValue);
            
            // Si no está en Students, verificar en prematrículas activas
            if (!hasParentInStudents)
            {
                var hasParentInPrematriculation = await _context.Prematriculations
                    .AnyAsync(p => p.StudentId == studentId && p.ParentId.HasValue);
                
                return hasParentInPrematriculation;
            }
            
            return true;
        }
        
        // Mayor de 18 años no requiere acudiente
        return true;
    }

    public async Task<Prematriculation> RejectPrematriculationAsync(Guid prematriculationId, string reason, Guid? rejectedBy = null)
    {
        var prematriculation = await _context.Prematriculations
            .Include(p => p.Student)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .FirstOrDefaultAsync(p => p.Id == prematriculationId);

        if (prematriculation == null)
            throw new Exception("Prematrícula no encontrada");

        // Validar que el estado permita el rechazo
        if (!PrematriculationWorkflow.CanReject(prematriculation.Status))
            throw new Exception("La solicitud no puede rechazarse en su estado actual.");

        // Registrar historial de cambio de estado
        var previousStatus = prematriculation.Status;
        var history = new PrematriculationHistory
        {
            Id = Guid.NewGuid(),
            PrematriculationId = prematriculationId,
            PreviousStatus = previousStatus,
            NewStatus = "Rechazado",
            ChangedAt = DateTime.UtcNow,
            Reason = reason,
            AdditionalInfo = $"Prematrícula rechazada. Motivo: {reason}"
        };

        // Registrar usuario que rechaza (si se proporciona)
        if (rejectedBy.HasValue)
        {
            prematriculation.RejectedBy = rejectedBy.Value;
            history.ChangedBy = rejectedBy.Value;
        }

        _context.PrematriculationHistories.Add(history);

        // Actualizar estado a Rechazado
        prematriculation.Status = "Rechazado";
        prematriculation.RejectionReason = reason;
        prematriculation.UpdatedAt = DateTime.UtcNow;

        _context.Prematriculations.Update(prematriculation);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Prematrícula {PrematriculationId} rechazada. Motivo: {Reason}", prematriculationId, reason);

        // Enviar notificación (email y mensaje) si está disponible
        if (_emailService != null || _messagingService != null)
        {
            try
            {
                var recipientId = prematriculation.ParentId ?? prematriculation.StudentId;
                
                if (_messagingService != null)
                {
                    var adminUser = await _context.Users
                        .Where(u => (u.Role.ToLower() == "admin" || u.Role.ToLower() == "superadmin") 
                            && u.SchoolId == prematriculation.SchoolId)
                        .FirstOrDefaultAsync();

                    if (adminUser != null)
                    {
                        var studentName = prematriculation.Student != null ? 
                            $"{prematriculation.Student.Name} {prematriculation.Student.LastName}" : "Estudiante";

                        var messageModel = new SchoolManager.ViewModels.SendMessageViewModel
                        {
                            RecipientType = "Individual",
                            RecipientId = recipientId,
                            Subject = "❌ Prematrícula Rechazada",
                            Content = $"<p>La prematrícula del estudiante <strong>{studentName}</strong> ha sido rechazada.</p><p><strong>Motivo:</strong> {reason}</p>"
                        };

                        await _messagingService.SendMessageAsync(messageModel, adminUser.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al enviar notificación de rechazo para prematrícula {PrematriculationId}", prematriculationId);
            }
        }

        return prematriculation;
    }

    public async Task<Prematriculation> CancelPrematriculationAsync(Guid prematriculationId, string? reason = null, Guid? cancelledBy = null)
    {
        var prematriculation = await _context.Prematriculations
            .Include(p => p.Student)
            .Include(p => p.Grade)
            .Include(p => p.Group)
            .FirstOrDefaultAsync(p => p.Id == prematriculationId);

        if (prematriculation == null)
            throw new Exception("Prematrícula no encontrada");

        // Validar que el estado permita la cancelación
        if (!PrematriculationWorkflow.CanCancel(prematriculation.Status))
            throw new Exception("La solicitud no puede cancelarse en su estado actual.");

        // Registrar historial de cambio de estado
        var previousStatus = prematriculation.Status;
        var history = new PrematriculationHistory
        {
            Id = Guid.NewGuid(),
            PrematriculationId = prematriculationId,
            PreviousStatus = previousStatus,
            NewStatus = "Cancelado",
            ChangedAt = DateTime.UtcNow,
            Reason = reason ?? "Cancelada por el usuario",
            AdditionalInfo = $"Prematrícula cancelada. Motivo: {reason ?? "No especificado"}"
        };

        // Registrar usuario que cancela (si se proporciona)
        if (cancelledBy.HasValue)
        {
            prematriculation.CancelledBy = cancelledBy.Value;
            history.ChangedBy = cancelledBy.Value;
        }

        _context.PrematriculationHistories.Add(history);

        // Actualizar estado a Cancelado
        prematriculation.Status = "Cancelado";
        prematriculation.UpdatedAt = DateTime.UtcNow;

        // Si tiene grupo asignado, liberar el cupo (al cancelar, se libera el cupo reservado)
        _context.Prematriculations.Update(prematriculation);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Prematrícula {PrematriculationId} cancelada. Motivo: {Reason}", prematriculationId, reason ?? "No especificado");

        // Enviar notificación (email y mensaje) si está disponible
        if (_emailService != null || _messagingService != null)
        {
            try
            {
                var recipientId = prematriculation.ParentId ?? prematriculation.StudentId;
                
                if (_messagingService != null)
                {
                    var adminUser = await _context.Users
                        .Where(u => (u.Role.ToLower() == "admin" || u.Role.ToLower() == "superadmin") 
                            && u.SchoolId == prematriculation.SchoolId)
                        .FirstOrDefaultAsync();

                    if (adminUser != null)
                    {
                        var studentName = prematriculation.Student != null ? 
                            $"{prematriculation.Student.Name} {prematriculation.Student.LastName}" : "Estudiante";

                        var messageModel = new SchoolManager.ViewModels.SendMessageViewModel
                        {
                            RecipientType = "Individual",
                            RecipientId = recipientId,
                            Subject = "🚫 Prematrícula Cancelada",
                            Content = $"<p>La prematrícula del estudiante <strong>{studentName}</strong> ha sido cancelada.</p><p><strong>Motivo:</strong> {reason ?? "No especificado"}</p>"
                        };

                        await _messagingService.SendMessageAsync(messageModel, adminUser.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al enviar notificación de cancelación para prematrícula {PrematriculationId}", prematriculationId);
            }
        }

        return prematriculation;
    }
}
