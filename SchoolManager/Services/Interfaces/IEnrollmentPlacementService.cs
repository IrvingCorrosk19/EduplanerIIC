using SchoolManager.Dtos;

namespace SchoolManager.Services.Interfaces;

public interface IEnrollmentPlacementService
{
    Task<EnrollmentPlacementResult> PlaceAsync(EnrollmentPlacementRequest request);
    Task<EnrollmentPlacementResult> WithdrawAsync(EnrollmentWithdrawRequest request);
    Task<EnrollmentBulkPreviewDto> PreviewBulkAsync(EnrollmentBulkPreviewRequest request);
    Task<EnrollmentBulkConfirmResult> ConfirmBulkAsync(EnrollmentBulkPreviewRequest request, string previewToken, Guid? operatorUserId);
    Task<List<EnrollmentRowDto>> ListAsync(Guid schoolId, Guid? academicYearId, Guid? gradeId, Guid? groupId, Guid? shiftId, string? search);
    Task<EnrollmentDetailDto?> GetDetailAsync(Guid schoolId, Guid studentId);
    Task<List<object>> GetGroupOptionsAsync(Guid schoolId, Guid? gradeId);
}
