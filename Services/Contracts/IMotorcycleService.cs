using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public interface IMotorcycleService
    {
        Task<PagedList<Motorcycle>> ListAsync(string userId, string? search = null, int? page = null);

        Task<List<MotorcycleOption>> OptionsAsync(string userId, bool includeArchived = false);

        Task<Motorcycle?> FindAsync(string userId, int id);

        Task CreateAsync(string userId, Motorcycle input);

        Task<MotorcycleChange> EditAsync(string userId, int id, Motorcycle input, bool validateOnly = false);

        Task<(MotorcycleChange Change, Motorcycle? Motorcycle)> UpdateMileageAsync(
            string userId, int id, int? mileage, bool validateOnly = false);

        Task<MotorcycleChange> ArchiveAsync(string userId, int id);
    }
}
