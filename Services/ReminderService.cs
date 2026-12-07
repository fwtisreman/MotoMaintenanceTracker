using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Services
{
    public class ReminderService : IReminderService
    {
        private readonly ApplicationDbContext _context;

        public ReminderService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task GenerateAsync(string userId, DateTime now, CancellationToken cancellationToken)
        {
            var today = now.Date;
            var tomorrow = today.AddDays(1);
            var nextWeek = today.AddDays(7);
            var activeTasks = _context.MaintenanceTasksFor(userId)
                .Where(t => !t.IsCompleted && t.DueDate != null &&
                    t.Motorcycle != null && !t.Motorcycle.IsDeleted);

            var tasks = await activeTasks.AsNoTracking()
                .Include(t => t.Motorcycle)
                .Where(t => (t.DueDate!.Value.Date == today && !t.DueDateReminderSent) ||
                    (t.DueDate.Value.Date == tomorrow && !t.OneDayReminderSent) ||
                    (t.DueDate.Value.Date == nextWeek && !t.SevenDayReminderSent))
                .OrderBy(t => t.Id)
                .ToListAsync(cancellationToken);

            if (tasks.Count == 0)
                return;

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            foreach (var task in tasks)
            {
                var dueDate = task.DueDate!.Value.Date;
                var daysUntilDue = (dueDate - today).Days;
                var current = activeTasks.Where(t => t.Id == task.Id &&
                    t.DueDate == task.DueDate && t.MotorcycleId == task.MotorcycleId);

                // Claim the stage in the database before inserting the message.
                var claimed = daysUntilDue switch
                {
                    7 => await current.Where(t => !t.SevenDayReminderSent)
                        .ExecuteUpdateAsync(t => t.SetProperty(m => m.SevenDayReminderSent, true), cancellationToken),
                    1 => await current.Where(t => !t.OneDayReminderSent)
                        .ExecuteUpdateAsync(t => t.SetProperty(m => m.OneDayReminderSent, true), cancellationToken),
                    _ => await current.Where(t => !t.DueDateReminderSent)
                        .ExecuteUpdateAsync(t => t.SetProperty(m => m.DueDateReminderSent, true), cancellationToken)
                };

                if (claimed == 0)
                    continue;

                var title = daysUntilDue switch
                {
                    7 => "Maintenance coming up in 7 days",
                    1 => "Maintenance due tomorrow",
                    _ => "Maintenance due today"
                };

                var motorcycleName = $"{task.Motorcycle!.Brand} {task.Motorcycle.Model}";
                _context.Messages.Add(new Message
                {
                    OwnerId = userId,
                    Title = title,
                    Content = $"{task.Title} for {motorcycleName} is due on {dueDate:dd MMM yyyy}.",
                    Type = "Maintenance",
                    MaintenanceTaskId = task.Id,
                    CreatedAt = now
                });
            }

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
