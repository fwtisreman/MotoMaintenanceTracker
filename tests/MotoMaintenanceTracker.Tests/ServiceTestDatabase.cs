using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Tests
{
    internal sealed class ServiceTestDatabase : IDisposable
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        private readonly DbContextOptions<ApplicationDbContext> _options;

        public ServiceTestDatabase()
        {
            _connection.Open();
            _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
            using var context = NewContext();
            context.Database.EnsureCreated();
            context.Users.AddRange(
                new IdentityUser { Id = "alice", UserName = "alice" },
                new IdentityUser { Id = "bob", UserName = "bob" });
            context.Motorcycles.AddRange(
                new Motorcycle { Id = 1, OwnerId = "alice", Brand = "Honda", Model = "CB500", Year = 2020, Mileage = 5000 },
                new Motorcycle { Id = 2, OwnerId = "bob", Brand = "Yamaha", Model = "MT-07", Year = 2021, Mileage = 8000 },
                new Motorcycle { Id = 3, OwnerId = "alice", Brand = "Suzuki", Model = "SV650", Year = 2010, IsDeleted = true });
            context.SaveChanges();
        }

        public ApplicationDbContext NewContext()
        {
            return new ApplicationDbContext(_options);
        }

        public void Dispose()
        {
            _connection.Dispose();
        }
    }
}
