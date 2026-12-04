using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class ReminderServiceTests
    {
        [Theory]
        [InlineData(7, "Maintenance coming up in 7 days")]
        [InlineData(1, "Maintenance due tomorrow")]
        [InlineData(0, "Maintenance due today")]
        public async Task GenerateClaimsOnlyTheMatchingStageForEligibleOwnedTasks(int days, string title)
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            var now = new DateTime(2026, 12, 4, 12, 0, 0);
            var due = now.Date.AddDays(days).AddHours(17);
            var task = new MaintenanceTask { OwnerId = "alice", MotorcycleId = 1, Title = "Eligible", DueDate = due };
            context.MaintenanceTasks.AddRange(task,
                new MaintenanceTask { OwnerId = "alice", MotorcycleId = 1, Title = "Completed", DueDate = due, IsCompleted = true },
                new MaintenanceTask { OwnerId = "alice", MotorcycleId = 3, Title = "Archived", DueDate = due },
                new MaintenanceTask { OwnerId = "bob", MotorcycleId = 2, Title = "Foreign", DueDate = due },
                new MaintenanceTask { OwnerId = "alice", MotorcycleId = 2, Title = "Foreign motorcycle", DueDate = due },
                new MaintenanceTask { OwnerId = "alice", MotorcycleId = 1, Title = "Outside reminder stages", DueDate = now.AddDays(2) });
            await context.SaveChangesAsync();

            var service = new ReminderService(context);
            await service.GenerateAsync("alice", now, CancellationToken.None);
            await service.GenerateAsync("alice", now, CancellationToken.None);

            var message = Assert.Single(await context.Messages.AsNoTracking().ToListAsync());
            Assert.Equal(task.Id, message.MaintenanceTaskId);
            Assert.Equal("alice", message.OwnerId);
            Assert.Equal(title, message.Title);

            var saved = await context.MaintenanceTasks.AsNoTracking().SingleAsync(t => t.Id == task.Id);
            Assert.Equal(days == 7, saved.SevenDayReminderSent);
            Assert.Equal(days == 1, saved.OneDayReminderSent);
            Assert.Equal(days == 0, saved.DueDateReminderSent);
        }
    }
}
