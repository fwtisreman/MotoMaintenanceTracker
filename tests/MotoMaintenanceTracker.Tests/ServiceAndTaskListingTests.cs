using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using Xunit;
using static MotoMaintenanceTracker.Tests.AccountAndOwnershipTests;
using static MotoMaintenanceTracker.Tests.MotorcycleListingTests;

namespace MotoMaintenanceTracker.Tests
{
    public class ServiceAndTaskListingTests
    {
        [Fact]
        public async Task ServiceFiltersCombineAndPreserveInclusiveDatesAcrossPages()
        {
            using var app = new TestApp();
            using var rider = app.NewClient();
            using var other = app.NewClient();
            await Register(rider, "rider@example.com");
            await Register(other, "other@example.com");
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await SeedMotorcycles(context);
            var night = new DateTime(2025, 1, 15, 23, 45, 0);
            context.ServiceRecords.AddRange(Enumerable.Range(1, 12).Reverse().Select(i => new ServiceRecord
            {
                Id = i, MotorcycleId = 1, ServiceCategoryId = 1, ServiceDate = night,
                ServiceType = $"Scheduled service {i:D2}", Notes = "Oil inspection"
            }));
            context.ServiceRecords.AddRange(
                NewRecord(13, 1, null, night, "Legacy oil flush"),
                NewRecord(14, 2, 1, night, "Other bike oil"),
                NewRecord(15, 3, 1, night, "Archived oil history"),
                NewRecord(16, 1, 1, night.AddDays(-1), "Before range oil"),
                NewRecord(17, 1, 1, night.AddDays(1), "After range oil"),
                NewRecord(18, 1, 1, night, "Air filter"),
                NewRecord(19, 1, 2, night, "Different category oil"),
                NewRecord(20, 4, 1, night, "Foreign oil"));
            await context.SaveChangesAsync();

            const string path = "/ServiceRecords";
            const string combined = path + "?search=OiL&motorcycleId=1&serviceCategoryId=1&fromDate=2025-01-15&toDate=2025-01-15";
            var first = await rider.GetStringAsync(combined);
            Assert.Contains("12 results", first);
            Assert.Contains("Scheduled service 01", first);
            Assert.Contains("Scheduled service 10", first);
            Assert.DoesNotContain("Scheduled service 11", first);
            Assert.DoesNotContain("Foreign bike", first);
            Assert.Contains("Archived bike (archived)", first);

            var next = Link(first, "Next");
            foreach (var filter in combined.Split('?')[1].Split('&'))
                Assert.Contains(filter, next);
            var last = await rider.GetStringAsync(next);
            Assert.Contains("Scheduled service 11", last);
            Assert.Contains("Scheduled service 12", last);
            Assert.DoesNotContain("Scheduled service 01", last);
            Assert.Contains("19 results", await rider.GetStringAsync(Link(first, "Clear filters")));

            Assert.Contains("Legacy oil flush", await rider.GetStringAsync(path + "?search=legacy"));
            Assert.Contains("Archived oil history", await rider.GetStringAsync(path + "?motorcycleId=3"));
            Assert.Contains("Different category oil", await rider.GetStringAsync(path + "?serviceCategoryId=2"));
            Assert.Contains("Before range oil", await rider.GetStringAsync(path + "?toDate=2025-01-14"));
            Assert.Contains("After range oil", await rider.GetStringAsync(path + "?fromDate=2025-01-16"));
            Assert.Contains("0 results", await rider.GetStringAsync(path + "?motorcycleId=4"));
            Assert.Contains("Foreign oil", await other.GetStringAsync(path + "?search=oil"));

            var reversed = await rider.GetStringAsync(path + "?fromDate=2025-01-16&toDate=2025-01-15");
            Assert.Contains("0 results", reversed);
            Assert.Contains("start date must be on or before", reversed);
            Assert.Contains("19 results", await rider.GetStringAsync(
                path + "?motorcycleId=invalid&serviceCategoryId=-1&fromDate=2025-02-30&page=invalid"));
        }

        [Fact]
        public async Task TaskFiltersRespectCompletionDueDatesAndMotorcycleOwnership()
        {
            using var app = new TestApp();
            using var rider = app.NewClient();
            using var other = app.NewClient();
            await Register(rider, "rider@example.com");
            await Register(other, "other@example.com");
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var (ownerId, otherId) = await SeedMotorcycles(context);
            var today = DateTime.Today;
            var yesterday = today.AddDays(-1);
            context.MaintenanceTasks.AddRange(Enumerable.Range(1, 12).Reverse().Select(i =>
                NewTask(i, ownerId, 1, yesterday, $"Overdue task {i:D2}")));
            context.MaintenanceTasks.AddRange(
                NewTask(13, ownerId, 2, yesterday, "Other bike task"),
                NewTask(14, ownerId, 3, yesterday, "Archived task"),
                NewTask(15, otherId, 4, yesterday, "Foreign task"),
                NewTask(16, ownerId, 4, yesterday, "Task linked to foreign bike"),
                NewTask(17, ownerId, 1, today, "Task due today"),
                NewTask(18, ownerId, 1, today.AddDays(1), "Future task"),
                NewTask(19, ownerId, 1, yesterday, "Completed task", completed: true),
                NewTask(20, ownerId, null, null, "Unscheduled task"));
            await context.SaveChangesAsync();

            const string path = "/MaintenanceTasks";
            const string combined = path + "?motorcycleId=1&completed=false&due=overdue";
            var first = await rider.GetStringAsync(combined);
            Assert.Contains("12 results", first);
            Assert.Contains("Overdue task 01", first);
            Assert.Contains("Overdue task 10", first);
            Assert.DoesNotContain("Overdue task 11", first);
            Assert.DoesNotContain("Archived bike", first);
            Assert.DoesNotContain("Foreign bike", first);
            var next = Link(first, "Next");
            foreach (var filter in combined.Split('?')[1].Split('&'))
                Assert.Contains(filter, next);
            var last = await rider.GetStringAsync(next);
            Assert.Contains("Overdue task 11", last);
            Assert.Contains("Overdue task 12", last);
            Assert.DoesNotContain("Overdue task 01", last);

            Assert.Contains("Other bike task", await rider.GetStringAsync(path + "?motorcycleId=2"));
            Assert.Contains("Completed task", await rider.GetStringAsync(path + "?completed=true"));
            Assert.Contains("16 results", await rider.GetStringAsync(path + "?completed=false"));
            Assert.Contains("13 results", await rider.GetStringAsync(path + "?due=overdue"));
            var upcoming = await rider.GetStringAsync(path + "?due=upcoming");
            Assert.Contains("2 results", upcoming);
            Assert.Contains("Task due today", upcoming);
            Assert.Contains("Future task", upcoming);
            Assert.DoesNotContain("Unscheduled task", upcoming);
            Assert.Contains("0 results", await rider.GetStringAsync(path + "?completed=true&due=overdue"));
            Assert.Contains("0 results", await rider.GetStringAsync(path + "?motorcycleId=4"));
            Assert.Contains("Foreign task", await other.GetStringAsync(path + "?due=overdue"));
            Assert.Contains("17 results", await rider.GetStringAsync(
                path + "?motorcycleId=-1&completed=invalid&due=invalid&page=invalid"));
        }

        private static async Task<(string OwnerId, string OtherId)> SeedMotorcycles(ApplicationDbContext context)
        {
            var ownerId = (await context.Users.SingleAsync(u => u.Email == "rider@example.com")).Id;
            var otherId = (await context.Users.SingleAsync(u => u.Email == "other@example.com")).Id;
            context.Motorcycles.AddRange(
                new Motorcycle { Id = 1, OwnerId = ownerId, Brand = "Honda", Model = "Main bike" },
                new Motorcycle { Id = 2, OwnerId = ownerId, Brand = "Yamaha", Model = "Second bike" },
                new Motorcycle { Id = 3, OwnerId = ownerId, Brand = "Suzuki", Model = "Archived bike", IsDeleted = true },
                new Motorcycle { Id = 4, OwnerId = otherId, Brand = "Yamaha", Model = "Foreign bike" });
            await context.SaveChangesAsync();
            return (ownerId, otherId);
        }

        private static ServiceRecord NewRecord(int id, int motorcycleId, int? categoryId, DateTime date, string type)
        {
            return new ServiceRecord
            {
                Id = id, MotorcycleId = motorcycleId, ServiceCategoryId = categoryId, ServiceDate = date, ServiceType = type
            };
        }

        private static MaintenanceTask NewTask(int id, string ownerId, int? motorcycleId, DateTime? date,
            string title, bool completed = false)
        {
            return new MaintenanceTask
            {
                Id = id, OwnerId = ownerId, MotorcycleId = motorcycleId, DueDate = date, Title = title, IsCompleted = completed
            };
        }
    }
}
