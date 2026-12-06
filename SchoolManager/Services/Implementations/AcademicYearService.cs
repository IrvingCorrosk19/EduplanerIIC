using Microsoft.EntityFrameworkCore;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;
using Npgsql;

namespace SchoolManager.Services.Implementations;

public class AcademicYearService : IAcademicYearService
{
    private readonly SchoolDbContext _context;
    private readonly ICurrentUserService _currentUserService;

    public AcademicYearService(SchoolDbContext context, ICurrentUserService currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<AcademicYear?> GetActiveAcademicYearAsync(Guid? schoolId = null)
    {
        try
        {
            Guid targetSchoolId;

            if (schoolId.HasValue)
            {
                targetSchoolId = schoolId.Value;
            }
            else
            {
                var currentUserSchool = await _currentUserService.GetCurrentUserSchoolAsync();
                if (currentUserSchool == null)
                    return null;
                
                targetSchoolId = currentUserSchool.Id;
            }

            return await _context.AcademicYears
                .Where(ay => ay.SchoolId == targetSchoolId
                    && ay.IsActive
                    && ay.ClosedAt == null)
                .OrderByDescending(ay => ay.StartDate)
                .ThenByDescending(ay => ay.CreatedAt)
                .FirstOrDefaultAsync();
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01") // Table does not exist
        {
            // La tabla academic_years aún no existe, retornar null (compatibilidad hacia atrás)
            return null;
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pgEx && pgEx.SqlState == "42P01")
        {
            // La tabla academic_years aún no existe, retornar null (compatibilidad hacia atrás)
            return null;
        }
    }

    public async Task<AcademicYear?> GetAcademicYearByIdAsync(Guid id)
    {
        try
        {
            return await _context.AcademicYears
                .Include(ay => ay.School)
                .FirstOrDefaultAsync(ay => ay.Id == id);
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            return null;
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (ex.InnerException is PostgresException pgEx && pgEx.SqlState == "42P01")
        {
            return null;
        }
    }

    public async Task<List<AcademicYear>> GetAllBySchoolAsync(Guid schoolId)
    {
        try
        {
            return await _context.AcademicYears
                .Where(ay => ay.SchoolId == schoolId)
                .OrderByDescending(ay => ay.StartDate)
                .ToListAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            return new List<AcademicYear>();
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (ex.InnerException is PostgresException pgEx && pgEx.SqlState == "42P01")
        {
            return new List<AcademicYear>();
        }
    }

    public async Task<AcademicYear> CreateAsync(AcademicYear academicYear)
    {
        academicYear.Id = Guid.NewGuid();
        academicYear.CreatedAt = DateTime.UtcNow;
        academicYear.Name = AcademicYearRules.NormalizeName(academicYear.Name);

        _context.AcademicYears.Add(academicYear);
        await _context.SaveChangesAsync();

        return academicYear;
    }

    public async Task<AcademicYear> UpdateAsync(AcademicYear academicYear)
    {
        academicYear.UpdatedAt = DateTime.UtcNow;

        _context.AcademicYears.Update(academicYear);
        await _context.SaveChangesAsync();

        return academicYear;
    }

    public async Task<bool> BelongsToSchoolAsync(Guid yearId, Guid schoolId)
    {
        return await _context.AcademicYears.AnyAsync(ay => ay.Id == yearId && ay.SchoolId == schoolId);
    }

    public async Task<AcademicYear> CreatePlannedAsync(
        Guid schoolId,
        string name,
        DateTime startDate,
        DateTime endDate,
        string? description,
        Guid? userId)
    {
        name = AcademicYearRules.NormalizeName(name);
        if (string.IsNullOrEmpty(name))
            throw new InvalidOperationException("El nombre del año lectivo es obligatorio.");
        if (!AcademicYearRules.DatesAreValid(startDate, endDate))
            throw new InvalidOperationException("La fecha de fin debe ser posterior a la fecha de inicio.");

        var existing = await GetAllBySchoolAsync(schoolId);
        if (AcademicYearRules.NameConflicts(name, null, existing.Select(y => (y.Id, y.Name))))
            throw new InvalidOperationException("Ya existe un año lectivo con ese nombre en el colegio.");

        var start = DateTime.SpecifyKind(startDate.Date, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(endDate.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);

        var year = new AcademicYear
        {
            SchoolId = schoolId,
            Name = name,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            StartDate = start,
            EndDate = end,
            IsActive = false,
            ClosedAt = null,
            CreatedBy = userId
        };

        return await CreateAsync(year);
    }

    public async Task ActivateAsync(Guid schoolId, Guid yearId, Guid? userId)
    {
        var years = await _context.AcademicYears
            .Where(ay => ay.SchoolId == schoolId)
            .ToListAsync();

        var target = years.FirstOrDefault(y => y.Id == yearId)
            ?? throw new InvalidOperationException("El año lectivo no pertenece al colegio.");

        foreach (var year in years)
        {
            if (year.Id == target.Id)
            {
                year.IsActive = true;
                year.ClosedAt = null;
                year.UpdatedAt = DateTime.UtcNow;
                year.UpdatedBy = userId;
            }
            else if (year.IsActive)
            {
                year.IsActive = false;
                year.UpdatedAt = DateTime.UtcNow;
                year.UpdatedBy = userId;
            }
        }

        await _context.SaveChangesAsync();
    }

    public async Task CloseAsync(Guid schoolId, Guid yearId, Guid? userId)
    {
        var year = await _context.AcademicYears
            .FirstOrDefaultAsync(ay => ay.Id == yearId && ay.SchoolId == schoolId)
            ?? throw new InvalidOperationException("El año lectivo no pertenece al colegio.");

        if (year.ClosedAt.HasValue)
            throw new InvalidOperationException("El año lectivo ya está cerrado.");

        year.IsActive = false;
        year.ClosedAt = DateTime.UtcNow;
        year.UpdatedAt = DateTime.UtcNow;
        year.UpdatedBy = userId;
        await _context.SaveChangesAsync();
    }

    public async Task EnsureDefaultAcademicYearForSchoolAsync(Guid schoolId)
    {
        try
        {
            var existing = await GetAllBySchoolAsync(schoolId);
            if (existing.Count > 0)
                return;

            var year = DateTime.UtcNow.Year;
            var defaultYear = new AcademicYear
            {
                SchoolId = schoolId,
                Name = year.ToString(),
                StartDate = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                EndDate = new DateTime(year, 12, 31, 23, 59, 59, DateTimeKind.Utc),
                IsActive = true
            };
            await CreateAsync(defaultYear);
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            // Tabla academic_years no existe; no romper flujo de creación de escuela
        }
        catch (Exception)
        {
            throw; // Re-lanzar para que el llamador decida (transacción puede hacer rollback)
        }
    }
}

