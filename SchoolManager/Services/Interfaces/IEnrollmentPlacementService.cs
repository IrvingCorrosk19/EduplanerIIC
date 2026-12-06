using SchoolManager.Dtos;

namespace SchoolManager.Services.Interfaces;

public interface IEnrollmentPlacementService
{
    Task<EnrollmentPlacementResult> PlaceAsync(EnrollmentPlacementRequest request);
    Task<List<EnrollmentRowDto>> ListAsync(Guid schoolId, Guid? academicYearId, Guid? gradeId, Guid? groupId, Guid? shiftId, string? search);
    Task<EnrollmentDetailDto?> GetDetailAsync(Guid schoolId, Guid studentId);
    Task<List<object>> GetGroupOptionsAsync(Guid schoolId, Guid? gradeId);
}
