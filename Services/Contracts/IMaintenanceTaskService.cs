using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public interface IMaintenanceTaskService
    {
        Task<PagedList<MaintenanceTask>> ListAsync(string userId, MaintenanceTaskFilters filters, int? page = null);

        Task<MaintenanceTask?> FindAsync(string userId, int id);

        Task<Message?> FindReminderAsync(string userId, int taskId);

        Task<IReadOnlyList<ServiceFormError>?> SaveAsync(
            string userId, int? id, MaintenanceTask input, bool validateOnly = false);

        Task<bool> DeleteAsync(string userId, int id);
    }
}
