using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public interface IMessageService
    {
        Task<PagedList<Message>> ListAsync(string userId, bool? read = null, int? page = null);

        Task<bool> MarkAsReadAsync(string userId, int id);

        Task<bool> DismissAsync(string userId, int id);

        Task<bool> DeleteAsync(string userId, int id);

        Task DeleteAllAsync(string userId);
    }
}
