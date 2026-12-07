using MotoMaintenanceTracker.Areas.Admin.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public interface IAdminDashboardService
    {
        Task<DashboardViewModel> GetAsync();
    }
}
