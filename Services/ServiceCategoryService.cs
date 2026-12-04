using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Services
{
    public class ServiceCategoryService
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

        public async Task<bool> TrySaveAsync(ServiceCategory category, string name)
        {
            name = name.Trim();
            if (await NameExistsAsync(category.Id, name))
                return false;

            category.Name = name;
            if (category.Id == 0)
                _context.ServiceCategories.Add(category);

            try
            {
                await _context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                // The unique index also covers another administrator saving the name after the check.
                if (await NameExistsAsync(category.Id, name))
                    return false;

                throw;
            }
        }

        public async Task<bool> TryDeleteAsync(ServiceCategory category)
        {
            if (await IsReferencedAsync(category.Id))
                return false;

            _context.ServiceCategories.Remove(category);
            try
            {
                await _context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                // A service record can start using the category after the check. The foreign key protects it.
                if (await IsReferencedAsync(category.Id))
                    return false;

                throw;
            }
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
