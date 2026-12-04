using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class MaintenanceTaskServiceTests
    {
        [Fact]
        public async Task EditResetsReminderStagesOnlyWhenTheDueDateChanges()
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            var service = new MaintenanceTaskService(context);
            var task = new MaintenanceTask
            {
                OwnerId = "alice",
                MotorcycleId = 1,
                Title = "Check chain",
                DueDate = DateTime.Today.AddDays(7),
                SevenDayReminderSent = true,
                OneDayReminderSent = true,
                DueDateReminderSent = true
            };
            context.MaintenanceTasks.Add(task);
            await context.SaveChangesAsync();

            var input = new MaintenanceTask
            {
                MotorcycleId = 1,
                Title = task.Title,
                DueDate = task.DueDate,
                IsCompleted = true
            };
            Assert.Null(await service.SaveAsync("bob", task.Id, input));
            Assert.False(await service.DeleteAsync("bob", task.Id));

            Assert.Empty((await service.SaveAsync("alice", task.Id, input))!);
            var saved = (await service.FindAsync("alice", task.Id))!;
            Assert.True(saved.IsCompleted);
            Assert.True(saved.SevenDayReminderSent);
            Assert.True(saved.OneDayReminderSent);
            Assert.True(saved.DueDateReminderSent);

            input.DueDate = DateTime.Today.AddDays(8);
            input.IsCompleted = false;
            Assert.Empty((await service.SaveAsync("alice", task.Id, input))!);
            saved = (await service.FindAsync("alice", task.Id))!;
            Assert.Equal(input.DueDate, saved.DueDate);
            Assert.False(saved.IsCompleted);
            Assert.False(saved.SevenDayReminderSent);
            Assert.False(saved.OneDayReminderSent);
            Assert.False(saved.DueDateReminderSent);
        }

        [Fact]
        public async Task SaveRejectsPastDatesAndMileageBelowTheOwnedMotorcycle()
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            var service = new MaintenanceTaskService(context);
            var input = new MaintenanceTask
            {
                MotorcycleId = 1,
                Title = "Check chain",
                DueDate = DateTime.Today.AddDays(-1),
                DueMileage = 4999
            };

            var errors = await service.SaveAsync("alice", null, input);
            Assert.Equal(new[] { "DueDate", "DueMileage" }, errors!.Select(e => e.Field));

            input.MotorcycleId = 2;
            input.DueDate = DateTime.Today;
            Assert.Equal("MotorcycleId", Assert.Single((await service.SaveAsync("alice", null, input))!).Field);
            Assert.Empty(await context.MaintenanceTasks.ToListAsync());

            input.MotorcycleId = 1;
            input.DueMileage = 5000;
            Assert.Empty((await service.SaveAsync("alice", null, input))!);
            Assert.Equal(5000, Assert.Single((await service.ListAsync("alice", new())).Items).DueMileage);
        }
    }
}
