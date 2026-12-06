using Microsoft.EntityFrameworkCore;
using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Services.Implementations;

public class PrematriculationPeriodService : IPrematriculationPeriodService
{
    private readonly SchoolDbContext _context;
    private readonly ILogger<PrematriculationPeriodService> _logger;

    public PrematriculationPeriodService(
        SchoolDbContext context,
        ILogger<PrematriculationPeriodService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<PrematriculationPeriod?> GetActivePeriodAsync(Guid schoolId)
    {
        var now = DateTime.UtcNow;
        return await _context.PrematriculationPeriods
            .Where(p => p.SchoolId == schoolId
                && p.IsActive
                && p.StartDate <= now
                && p.EndDate >= now)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync();
    }

    public async Task<PrematriculationPeriod?> GetByIdAsync(Guid id)
    {
        return await _context.PrematriculationPeriods
            .Include(p => p.School)
            .Include(p => p.AcademicYear)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<List<PrematriculationPeriodDto>> GetAllAsync(Guid schoolId)
    {
        var now = DateTime.UtcNow;
        var periods = await _context.PrematriculationPeriods
            .Include(p => p.AcademicYear)
            .Where(p => p.SchoolId == schoolId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return periods.Select(p => Map(p, now)).ToList();
    }

    public async Task<PrematriculationPeriod> CreateAsync(PrematriculationPeriod period, Guid createdBy)
    {
        await ValidatePeriodAsync(period, null);
        period.Id = period.Id == Guid.Empty ? Guid.NewGuid() : period.Id;
        period.CreatedBy = createdBy;
        period.CreatedAt = DateTime.UtcNow;
        _context.PrematriculationPeriods.Add(period);
        await _context.SaveChangesAsync();
        _logger.LogInformation("Período de prematrícula creado: {PeriodId}", period.Id);
        return period;
    }

    public async Task<PrematriculationPeriod> UpdateAsync(PrematriculationPeriod period, Guid updatedBy)
    {
        await ValidatePeriodAsync(period, period.Id);
        period.UpdatedAt = DateTime.UtcNow;
        period.UpdatedBy = updatedBy;
        await _context.SaveChangesAsync();
        return period;
    }

    public async Task OpenAsync(Guid schoolId, Guid periodId, Guid userId)
    {
        var period = await RequireSchoolPeriod(schoolId, periodId);
        period.IsActive = true;
        period.UpdatedAt = DateTime.UtcNow;
        period.UpdatedBy = userId;
        await _context.SaveChangesAsync();
    }

    public async Task CloseAsync(Guid schoolId, Guid periodId, Guid userId)
    {
        var period = await RequireSchoolPeriod(schoolId, periodId);
        period.IsActive = false;
        period.UpdatedAt = DateTime.UtcNow;
        period.UpdatedBy = userId;
        await _context.SaveChangesAsync();
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var period = await _context.PrematriculationPeriods.FindAsync(id);
        if (period == null)
            return false;

        var hasPrematriculations = await _context.Prematriculations
            .AnyAsync(p => p.PrematriculationPeriodId == id);
        if (hasPrematriculations)
            return false;

        _context.PrematriculationPeriods.Remove(period);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> IsPeriodActiveAsync(Guid periodId)
    {
        var now = DateTime.UtcNow;
        return await _context.PrematriculationPeriods
            .AnyAsync(p => p.Id == periodId
                && p.IsActive
                && p.StartDate <= now
                && p.EndDate >= now);
    }

    private async Task<PrematriculationPeriod> RequireSchoolPeriod(Guid schoolId, Guid periodId)
    {
        return await _context.PrematriculationPeriods
            .FirstOrDefaultAsync(p => p.Id == periodId && p.SchoolId == schoolId)
            ?? throw new InvalidOperationException("El período no pertenece al colegio.");
    }

    private async Task ValidatePeriodAsync(PrematriculationPeriod period, Guid? existingId)
    {
        if (!AcademicYearRules.DatesAreValid(period.StartDate, period.EndDate))
            throw new InvalidOperationException("La fecha de fin debe ser posterior a la de inicio.");
        if (!period.AcademicYearId.HasValue)
            throw new InvalidOperationException("Debe indicar el año lectivo de destino.");

        var year = await _context.AcademicYears
            .FirstOrDefaultAsync(y => y.Id == period.AcademicYearId.Value)
            ?? throw new InvalidOperationException("El año lectivo no existe.");
        if (year.SchoolId != period.SchoolId)
            throw new InvalidOperationException("El año lectivo no pertenece al colegio.");
    }

    private static PrematriculationPeriodDto Map(PrematriculationPeriod p, DateTime now)
    {
        var inWindow = p.StartDate <= now && p.EndDate >= now;
        var open = PrematriculationWorkflow.PeriodAcceptsRequests(p.IsActive, p.StartDate, p.EndDate, now);
        return new PrematriculationPeriodDto
        {
            Id = p.Id,
            SchoolId = p.SchoolId,
            AcademicYearId = p.AcademicYearId,
            AcademicYearName = p.AcademicYear?.Name ?? "",
            StartDate = p.StartDate,
            EndDate = p.EndDate,
            IsActive = p.IsActive,
            MaxCapacityPerGroup = p.MaxCapacityPerGroup,
            AutoAssignByShift = p.AutoAssignByShift,
            RequiredAmount = p.RequiredAmount,
            CreatedAt = p.CreatedAt,
            IsPeriodActive = open,
            Status = open ? "Abierto" : p.IsActive ? "Fuera de fechas" : "Cerrado"
        };
    }
}
