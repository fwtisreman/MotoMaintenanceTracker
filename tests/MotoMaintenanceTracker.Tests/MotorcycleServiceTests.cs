using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class MotorcycleServiceTests
    {
        [Fact]
        public async Task WritesAreScopedToActiveMotorcyclesAndMileageCannotDecrease()
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            var service = new MotorcycleService(context);

            Assert.Equal(1, Assert.Single((await service.ListAsync("alice")).Items).Id);
            Assert.Equal(MotorcycleChange.NotFound, (await service.UpdateMileageAsync("alice", 2, 9000)).Change);
            Assert.Equal(MotorcycleChange.NotFound, await service.ArchiveAsync("alice", 3));
            Assert.Equal(MotorcycleChange.InvalidMileage, (await service.UpdateMileageAsync("alice", 1, null)).Change);
            Assert.Equal(MotorcycleChange.DecreasedMileage, (await service.UpdateMileageAsync("alice", 1, 4999)).Change);
            Assert.Equal(MotorcycleChange.DecreasedMileage, await service.EditAsync("alice", 1, new Motorcycle { Mileage = 4999 }));
            Assert.Equal(MotorcycleChange.Saved, (await service.UpdateMileageAsync("alice", 1, 5100)).Change);
            Assert.Equal(MotorcycleChange.Saved, await service.ArchiveAsync("alice", 1));

            Assert.Null(await service.FindAsync("alice", 1));
            var archived = await context.Motorcycles.AsNoTracking().SingleAsync(m => m.Id == 1);
            Assert.True(archived.IsDeleted);
            Assert.Equal(5100, archived.Mileage);
            Assert.Equal("Honda", archived.Brand);
        }

        [Fact]
        public async Task StaleMileageWriteReturnsConflictAndKeepsTheNewerMileage()
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            await using var otherContext = database.NewContext();
            var service = new MotorcycleService(context);

            Assert.NotNull(await service.FindAsync("alice", 1));
            Assert.Equal(MotorcycleChange.Saved,
                (await new MotorcycleService(otherContext).UpdateMileageAsync("alice", 1, 6000)).Change);

            Assert.Equal(MotorcycleChange.Conflict, (await service.UpdateMileageAsync("alice", 1, 5500)).Change);
            Assert.Equal(6000, (await service.FindAsync("alice", 1))!.Mileage);
        }
    }
}
