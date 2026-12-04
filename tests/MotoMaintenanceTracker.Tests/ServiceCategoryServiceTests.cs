using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class ServiceCategoryServiceTests
    {
        [Fact]
        public async Task SaveNormalizesNamesAndRejectsInvalidOrDuplicateCategories()
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            var service = new ServiceCategoryService(context);

            Assert.Equal(CategoryChange.InvalidName, await service.SaveAsync(null, "   "));
            Assert.Equal(CategoryChange.InvalidName, await service.SaveAsync(null, "Line one\nLine two"));
            Assert.Equal(CategoryChange.InvalidName, await service.SaveAsync(null, new string('x', 51)));
            Assert.Equal(CategoryChange.DuplicateName, await service.SaveAsync(null, "  brakes  "));
            Assert.Equal(CategoryChange.NotFound, await service.SaveAsync(999, "Missing"));

            Assert.Equal(CategoryChange.Saved, await service.SaveAsync(null, "  Suspension  "));
            var category = Assert.Single((await service.ListAsync()).Items, c => c.Name == "Suspension");
            Assert.Equal(CategoryChange.Saved, await service.SaveAsync(category.Id, "suspension"));
            Assert.Equal("suspension", await service.FindNameAsync(category.Id));
            Assert.Equal(CategoryChange.Saved, await service.DeleteAsync(category.Id));
            Assert.Equal(CategoryChange.NotFound, await service.DeleteAsync(category.Id));
        }

        [Fact]
        public async Task DeleteRejectsCategoriesUsedByAnArchivedMotorcycle()
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            context.ServiceRecords.Add(new ServiceRecord
            {
                MotorcycleId = 3,
                ServiceCategoryId = 2,
                ServiceType = "Pads",
                ServiceDate = DateTime.Today
            });
            await context.SaveChangesAsync();
            var service = new ServiceCategoryService(context);

            Assert.Equal(1, (await service.FindUsageAsync(2))!.RecordCount);
            Assert.Equal(CategoryChange.InUse, await service.DeleteAsync(2));
            Assert.Equal("Brakes", await service.FindNameAsync(2));
        }
    }
}
