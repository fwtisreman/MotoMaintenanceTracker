using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class ServiceRecordServiceTests
    {
        [Theory]
        [InlineData("-0.01", false)]
        [InlineData("0", true)]
        [InlineData("99999.99", true)]
        [InlineData("100000", true)]
        [InlineData("100000.01", false)]
        public void ServiceCostUsesExactDecimalBounds(string amount, bool expected)
        {
            var record = new ServiceRecord { Cost = decimal.Parse(amount, CultureInfo.InvariantCulture) };
            var validation = new ValidationContext(record) { MemberName = nameof(ServiceRecord.Cost) };

            Assert.Equal(expected, Validator.TryValidateProperty(record.Cost, validation, null));
        }

        [Fact]
        public async Task SaveValidatesTheMotorcycleDateAndOptionalCategory()
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            var service = new ServiceRecordService(context);
            var input = new ServiceRecord
            {
                MotorcycleId = 2,
                ServiceCategoryId = 999,
                ServiceDate = DateTime.Today.AddDays(1),
                ServiceType = "Oil change"
            };

            var errors = await service.SaveAsync("alice", null, input);
            Assert.Equal(new[] { "ServiceDate", "MotorcycleId", "ServiceCategoryId" }, errors!.Select(e => e.Field));

            input.MotorcycleId = 3;
            input.ServiceCategoryId = null;
            input.ServiceDate = DateTime.Today;
            errors = await service.SaveAsync("alice", null, input);
            Assert.Equal("MotorcycleId", Assert.Single(errors!).Field);
            Assert.Empty(await context.ServiceRecords.ToListAsync());

            input.MotorcycleId = 1;
            Assert.Empty((await service.SaveAsync("alice", null, input))!);
            var record = Assert.Single((await service.ListAsync("alice", new())).Items);
            Assert.Null(record.ServiceCategoryId);
            Assert.Null(await service.SaveAsync("bob", record.Id, input));
            Assert.False(await service.DeleteAsync("bob", record.Id));
            Assert.True(await service.DeleteAsync("alice", record.Id));
        }
    }
}
