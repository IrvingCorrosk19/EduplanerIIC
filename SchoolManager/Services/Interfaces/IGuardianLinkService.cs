using SchoolManager.Dtos;

namespace SchoolManager.Services.Interfaces;

public interface IGuardianLinkService
{
    Task<List<GuardianStudentLinkDto>> ListAsync(Guid schoolId, bool includeInactive = false);
    Task<List<GuardianStudentOptionDto>> ListLinkedStudentsAsync(Guid schoolId, Guid guardianUserId);
    Task<bool> IsLinkedAsync(Guid schoolId, Guid guardianUserId, Guid studentUserId);
    Task<(bool Success, string Message, Guid? Id)> LinkAsync(Guid schoolId, Guid guardianUserId, Guid studentUserId, Guid operatorUserId);
    Task<(bool Success, string Message)> UnlinkAsync(Guid schoolId, Guid linkId, Guid operatorUserId, string? reason);
}
