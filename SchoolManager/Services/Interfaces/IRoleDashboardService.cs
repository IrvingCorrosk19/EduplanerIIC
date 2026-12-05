using SchoolManager.ViewModels;

namespace SchoolManager.Services.Interfaces;

public interface IRoleDashboardService
{
    Task<RoleDashboardViewModel> GetAsync();
}
