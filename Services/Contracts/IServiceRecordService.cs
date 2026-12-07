using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public interface IServiceRecordService
    {
        Task<PagedList<ServiceRecord>> ListAsync(string userId, ServiceRecordFilters filters, int? page = null);

        Task<ServiceRecord?> FindAsync(string userId, int id);

        Task<IReadOnlyList<ServiceFormError>?> SaveAsync(
            string userId, int? id, ServiceRecord input, bool validateOnly = false);

        Task<bool> DeleteAsync(string userId, int id);
    }
}
