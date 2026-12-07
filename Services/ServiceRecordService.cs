using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public class ServiceRecordService : IServiceRecordService
    {
        private readonly ApplicationDbContext _context;

        public ServiceRecordService(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task<PagedList<ServiceRecord>> ListAsync(string userId, ServiceRecordFilters filters, int? page = null)
        {
            var query = _context.ServiceRecordsFor(userId).AsNoTracking();
            if (filters.MotorcycleId > 0)
                query = query.Where(s => s.MotorcycleId == filters.MotorcycleId);
            if (filters.ServiceCategoryId > 0)
                query = query.Where(s => s.ServiceCategoryId == filters.ServiceCategoryId);
            if (filters.FromDate.HasValue)
            {
                var start = filters.FromDate.Value.ToDateTime(TimeOnly.MinValue);
                query = query.Where(s => s.ServiceDate >= start);
            }

            if (filters.ToDate.HasValue)
            {
                var end = filters.ToDate.Value.ToDateTime(TimeOnly.MaxValue);
                query = query.Where(s => s.ServiceDate <= end);
            }

            if (!string.IsNullOrWhiteSpace(filters.Search))
            {
                var term = filters.Search.Trim().ToLowerInvariant();
                query = query.Where(s => s.ServiceType.ToLower().Contains(term) ||
                    (s.Notes != null && s.Notes.ToLower().Contains(term)));
            }

            return PagedQuery.LoadAsync(query
                .Include(s => s.Motorcycle)
                .Include(s => s.ServiceCategory)
                .OrderBy(s => s.Id), page);
        }

        public Task<ServiceRecord?> FindAsync(string userId, int id)
        {
            return _context.ServiceRecordsFor(userId).AsNoTracking()
                .Include(r => r.Motorcycle)
                .Include(r => r.ServiceCategory)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        // A null result means the record being edited could not be found in the user's scope.
        public async Task<IReadOnlyList<ServiceFormError>?> SaveAsync(
            string userId, int? id, ServiceRecord input, bool validateOnly = false)
        {
            var record = id.HasValue
                ? await _context.ServiceRecordsFor(userId).FirstOrDefaultAsync(r => r.Id == id)
                : new ServiceRecord();
            if (record == null)
                return null;

            var errors = await ValidateAsync(userId, input);
            if (errors.Count != 0 || validateOnly)
                return errors;

            record.MotorcycleId = input.MotorcycleId;
            record.ServiceCategoryId = input.ServiceCategoryId;
            record.ServiceType = input.ServiceType;
            record.ServiceDate = input.ServiceDate;
            record.Mileage = input.Mileage;
            record.Cost = input.Cost;
            record.Notes = input.Notes;

            if (!id.HasValue)
                _context.ServiceRecords.Add(record);

            await _context.SaveChangesAsync();
            return errors;
        }

        public async Task<bool> DeleteAsync(string userId, int id)
        {
            var record = await _context.ServiceRecordsFor(userId).FirstOrDefaultAsync(r => r.Id == id);
            if (record == null)
                return false;

            _context.ServiceRecords.Remove(record);
            await _context.SaveChangesAsync();
            return true;
        }

        private async Task<List<ServiceFormError>> ValidateAsync(string userId, ServiceRecord record)
        {
            var errors = new List<ServiceFormError>();
            if (record.ServiceDate == default)
                errors.Add(new(nameof(record.ServiceDate), "Enter the service date."));
            else if (record.ServiceDate.Date > DateTime.Today)
                errors.Add(new(nameof(record.ServiceDate), "Service date cannot be in the future."));

            if (!await _context.MotorcyclesFor(userId).AnyAsync(m => m.Id == record.MotorcycleId && !m.IsDeleted))
                errors.Add(new(nameof(record.MotorcycleId), "Please select a valid motorcycle."));

            if (record.ServiceCategoryId is int categoryId &&
                !await _context.ServiceCategories.AnyAsync(c => c.Id == categoryId))
                errors.Add(new(nameof(record.ServiceCategoryId), "Please select a valid service category."));

            return errors;
        }
    }
}
