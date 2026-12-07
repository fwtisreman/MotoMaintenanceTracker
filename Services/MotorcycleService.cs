using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public enum MotorcycleChange
    {
        Valid,
        Saved,
        NotFound,
        InvalidMileage,
        DecreasedMileage,
        Conflict
    }

    public record MotorcycleOption(int Id, string Name, int Mileage);

    public class MotorcycleService : IMotorcycleService
    {
        private readonly ApplicationDbContext _context;

        public MotorcycleService(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task<PagedList<Motorcycle>> ListAsync(string userId, string? search = null, int? page = null)
        {
            var query = ActiveMotorcycles(userId).AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                query = query.Where(m => (m.Brand + " " + m.Model).ToLower().Contains(term));
            }

            return PagedQuery.LoadAsync(query.OrderBy(m => m.Id), page);
        }

        public Task<List<MotorcycleOption>> OptionsAsync(string userId, bool includeArchived = false)
        {
            var query = includeArchived ? _context.MotorcyclesFor(userId) : ActiveMotorcycles(userId);
            return query.OrderBy(m => m.Id)
                .Select(m => new MotorcycleOption(m.Id,
                    m.Brand + " " + m.Model + (m.IsDeleted ? " (archived)" : ""), m.Mileage))
                .ToListAsync();
        }

        public Task<Motorcycle?> FindAsync(string userId, int id)
        {
            return ActiveMotorcycles(userId).FirstOrDefaultAsync(m => m.Id == id);
        }

        public async Task CreateAsync(string userId, Motorcycle input)
        {
            var motorcycle = new Motorcycle { OwnerId = userId };
            CopyEditableFields(motorcycle, input);
            _context.Motorcycles.Add(motorcycle);
            await _context.SaveChangesAsync();
        }

        public async Task<MotorcycleChange> EditAsync(string userId, int id, Motorcycle input, bool validateOnly = false)
        {
            var motorcycle = await FindAsync(userId, id);
            if (motorcycle == null)
                return MotorcycleChange.NotFound;

            var validation = CheckMileage(motorcycle, input.Mileage);
            if (validation != MotorcycleChange.Valid || validateOnly)
                return validation;

            CopyEditableFields(motorcycle, input);
            return await SaveAsync(motorcycle);
        }

        public async Task<(MotorcycleChange Change, Motorcycle? Motorcycle)> UpdateMileageAsync(
            string userId, int id, int? mileage, bool validateOnly = false)
        {
            var motorcycle = await FindAsync(userId, id);
            if (motorcycle == null)
                return (MotorcycleChange.NotFound, null);

            var validation = CheckMileage(motorcycle, mileage);
            if (validation != MotorcycleChange.Valid || validateOnly)
                return (validation, motorcycle);

            motorcycle.Mileage = mileage!.Value;
            return (await SaveAsync(motorcycle), motorcycle);
        }

        public async Task<MotorcycleChange> ArchiveAsync(string userId, int id)
        {
            var motorcycle = await FindAsync(userId, id);
            if (motorcycle == null)
                return MotorcycleChange.NotFound;

            motorcycle.IsDeleted = true;
            return await SaveAsync(motorcycle);
        }

        private IQueryable<Motorcycle> ActiveMotorcycles(string userId)
        {
            return _context.MotorcyclesFor(userId).Where(m => !m.IsDeleted);
        }

        private static MotorcycleChange CheckMileage(Motorcycle motorcycle, int? mileage)
        {
            if (mileage is < 0 or > 1000000 || mileage == null)
                return MotorcycleChange.InvalidMileage;
            if (mileage < motorcycle.Mileage)
                return MotorcycleChange.DecreasedMileage;

            return MotorcycleChange.Valid;
        }

        private static void CopyEditableFields(Motorcycle motorcycle, Motorcycle input)
        {
            motorcycle.Brand = input.Brand;
            motorcycle.Model = input.Model;
            motorcycle.Year = input.Year;
            motorcycle.Mileage = input.Mileage;
        }

        private async Task<MotorcycleChange> SaveAsync(Motorcycle motorcycle)
        {
            try
            {
                await _context.SaveChangesAsync();
                return MotorcycleChange.Saved;
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.Entry(motorcycle).State = EntityState.Detached;
                return MotorcycleChange.Conflict;
            }
        }
    }
}
