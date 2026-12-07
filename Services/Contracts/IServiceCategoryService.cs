using MotoMaintenanceTracker.Areas.Admin.ViewModels;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public interface IServiceCategoryService
    {
        Task<List<ServiceCategory>> OptionsAsync();

        Task<PagedList<ServiceCategoryListItemViewModel>> ListAsync(string? search = null, int? page = null);

        Task<ServiceCategoryListItemViewModel?> FindUsageAsync(int id);

        Task<string?> FindNameAsync(int id);

        Task<CategoryChange> SaveAsync(int? id, string? name);

        Task<CategoryChange> DeleteAsync(int id);
    }
}
