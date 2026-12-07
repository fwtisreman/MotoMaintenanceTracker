using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public class MaintenanceTaskService : IMaintenanceTaskService
    {
        private readonly ApplicationDbContext _context;

        public MaintenanceTaskService(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task<PagedList<MaintenanceTask>> ListAsync(string userId, MaintenanceTaskFilters filters, int? page = null)
        {
            var query = _context.MaintenanceTasksFor(userId).AsNoTracking()
                .Where(t => t.Motorcycle == null || !t.Motorcycle.IsDeleted);
            if (filters.MotorcycleId > 0)
                query = query.Where(t => t.MotorcycleId == filters.MotorcycleId);
            if (filters.Completed.HasValue)
                query = query.Where(t => t.IsCompleted == filters.Completed.Value);

            var today = DateTime.Today;
            if (filters.Due == "overdue")
                query = query.Where(t => !t.IsCompleted && t.DueDate < today);
            else if (filters.Due == "upcoming")
                query = query.Where(t => !t.IsCompleted && t.DueDate >= today);

            return PagedQuery.LoadAsync(query.Include(t => t.Motorcycle).OrderBy(t => t.Id), page);
        }

        public Task<MaintenanceTask?> FindAsync(string userId, int id)
        {
            return _context.MaintenanceTasksFor(userId).AsNoTracking()
                .Include(t => t.Motorcycle)
                .FirstOrDefaultAsync(t => t.Id == id);
        }

        public Task<Message?> FindReminderAsync(string userId, int taskId)
        {
            return _context.MessagesFor(userId).AsNoTracking()
                .Where(m => m.MaintenanceTaskId == taskId)
                .OrderBy(m => m.Id)
                .FirstOrDefaultAsync();
        }

        // A null result means the record being edited could not be found in the user's scope.
        public async Task<IReadOnlyList<ServiceFormError>?> SaveAsync(
            string userId, int? id, MaintenanceTask input, bool validateOnly = false)
        {
            var task = id.HasValue
                ? await _context.MaintenanceTasksFor(userId).FirstOrDefaultAsync(t => t.Id == id)
                : new MaintenanceTask { OwnerId = userId };
            if (task == null)
                return null;

            var errors = await ValidateAsync(userId, input);
            if (errors.Count != 0 || validateOnly)
                return errors;

            if (id.HasValue && task.DueDate != input.DueDate)
            {
                task.SevenDayReminderSent = false;
                task.OneDayReminderSent = false;
                task.DueDateReminderSent = false;

                // Persist the reset even if a refresh claimed a stage after this task was loaded.
                _context.Entry(task).Property(t => t.SevenDayReminderSent).IsModified = true;
                _context.Entry(task).Property(t => t.OneDayReminderSent).IsModified = true;
                _context.Entry(task).Property(t => t.DueDateReminderSent).IsModified = true;
            }

            task.MotorcycleId = input.MotorcycleId;
            task.Title = input.Title;
            task.Description = input.Description;
            task.DueDate = input.DueDate;
            task.DueMileage = input.DueMileage;
            task.IsCompleted = input.IsCompleted;

            if (!id.HasValue)
                _context.MaintenanceTasks.Add(task);

            await _context.SaveChangesAsync();
            return errors;
        }

        public async Task<bool> DeleteAsync(string userId, int id)
        {
            var task = await _context.MaintenanceTasksFor(userId).FirstOrDefaultAsync(t => t.Id == id);
            if (task == null)
                return false;

            _context.MaintenanceTasks.Remove(task);
            await _context.SaveChangesAsync();
            return true;
        }

        private async Task<List<ServiceFormError>> ValidateAsync(string userId, MaintenanceTask task)
        {
            var errors = new List<ServiceFormError>();
            if (task.DueDate.HasValue && task.DueDate.Value.Date < DateTime.Today)
                errors.Add(new(nameof(task.DueDate), "Due date cannot be in the past."));

            var motorcycle = await _context.MotorcyclesFor(userId).AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == task.MotorcycleId && !m.IsDeleted);

            if (motorcycle == null)
                errors.Add(new(nameof(task.MotorcycleId), "Please select an active motorcycle."));
            else if (task.DueMileage.HasValue && task.DueMileage.Value < motorcycle.Mileage)
                errors.Add(new(nameof(task.DueMileage),
                    $"Due mileage cannot be lower than the current mileage ({motorcycle.Mileage:N0} km)."));

            return errors;
        }
    }
}
