using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Areas.Admin.ViewModels;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public enum CategoryChange
    {
        Saved,
        NotFound,
        InvalidName,
        DuplicateName,
        InUse
    }

    public class ServiceCategoryService : IServiceCategoryService
    {
        private readonly ApplicationDbContext _context;

        public ServiceCategoryService(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task<List<ServiceCategory>> OptionsAsync()
        {
            return _context.ServiceCategories.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        }

        public Task<PagedList<ServiceCategoryListItemViewModel>> ListAsync(string? search = null, int? page = null)
        {
            var query = CategoryUsage();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                query = query.Where(c => c.Name.ToLower().Contains(term));
            }

            return PagedQuery.LoadAsync(query.OrderBy(c => c.Name).ThenBy(c => c.Id), page);
        }

        public Task<ServiceCategoryListItemViewModel?> FindUsageAsync(int id)
        {
            return CategoryUsage().SingleOrDefaultAsync(c => c.Id == id);
        }

        public Task<string?> FindNameAsync(int id)
        {
            return _context.ServiceCategories.Where(c => c.Id == id)
                .Select(c => c.Name)
                .FirstOrDefaultAsync();
        }

        public async Task<CategoryChange> SaveAsync(int? id, string? name)
        {
            var category = id.HasValue ? await _context.ServiceCategories.FindAsync(id.Value) : new ServiceCategory();
            if (category == null)
                return CategoryChange.NotFound;

            if (string.IsNullOrWhiteSpace(name) || name.Length > ServiceCategory.NameMaxLength ||
                name.Contains('\r') || name.Contains('\n'))
                return CategoryChange.InvalidName;

            name = name.Trim();
            if (await NameExistsAsync(category.Id, name))
                return CategoryChange.DuplicateName;

            category.Name = name;
            if (!id.HasValue)
                _context.ServiceCategories.Add(category);

            try
            {
                await _context.SaveChangesAsync();
                return CategoryChange.Saved;
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.Entry(category).State = EntityState.Detached;
                return CategoryChange.NotFound;
            }
            catch (DbUpdateException)
            {
                // The unique index covers a concurrent save that claims this name.
                if (!await NameExistsAsync(category.Id, name))
                    throw;

                _context.Entry(category).State = EntityState.Detached;
                return CategoryChange.DuplicateName;
            }
        }

        public async Task<CategoryChange> DeleteAsync(int id)
        {
            var category = await _context.ServiceCategories.FindAsync(id);
            if (category == null)
                return CategoryChange.NotFound;

            if (await IsReferencedAsync(id))
                return CategoryChange.InUse;

            _context.ServiceCategories.Remove(category);
            try
            {
                await _context.SaveChangesAsync();
                return CategoryChange.Saved;
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.Entry(category).State = EntityState.Detached;
                return CategoryChange.NotFound;
            }
            catch (DbUpdateException)
            {
                // The foreign key covers records that start referencing the category during the delete.
                if (!await IsReferencedAsync(id))
                    throw;

                _context.Entry(category).State = EntityState.Detached;
                return CategoryChange.InUse;
            }
        }

        private IQueryable<ServiceCategoryListItemViewModel> CategoryUsage()
        {
            return _context.ServiceCategories.Select(c => new ServiceCategoryListItemViewModel
            {
                Id = c.Id,
                Name = c.Name,
                RecordCount = _context.ServiceRecords.Count(r => r.ServiceCategoryId == c.Id)
            });
        }

        private Task<bool> NameExistsAsync(int id, string name)
        {
            return _context.ServiceCategories.AnyAsync(c => c.Id != id && c.Name == name);
        }

        private Task<bool> IsReferencedAsync(int id)
        {
            return _context.ServiceRecords.AnyAsync(r => r.ServiceCategoryId == id);
        }
    }
}
