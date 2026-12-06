using SchoolManager.Models;

namespace SchoolManager.Services.Interfaces;

public interface IAcademicYearService
{
    Task<AcademicYear?> GetActiveAcademicYearAsync(Guid? schoolId = null);
    Task<AcademicYear?> GetAcademicYearByIdAsync(Guid id);
    Task<List<AcademicYear>> GetAllBySchoolAsync(Guid schoolId);
    Task<AcademicYear> CreateAsync(AcademicYear academicYear);
    Task<AcademicYear> UpdateAsync(AcademicYear academicYear);
    Task<AcademicYear> CreatePlannedAsync(Guid schoolId, string name, DateTime startDate, DateTime endDate, string? description, Guid? userId);
    Task ActivateAsync(Guid schoolId, Guid yearId, Guid? userId);
    Task CloseAsync(Guid schoolId, Guid yearId, Guid? userId);
    Task<bool> BelongsToSchoolAsync(Guid yearId, Guid schoolId);

    /// <summary>
    /// Garantiza que la escuela tenga al menos un año académico activo.
    /// Si no tiene ninguno, crea uno por defecto para el año actual (1 ene - 31 dic).
    /// </summary>
    Task EnsureDefaultAcademicYearForSchoolAsync(Guid schoolId);
}

