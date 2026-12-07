using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Data.Seeding;
using MotoMaintenanceTracker.Models;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class DemoDataSeederTests
    {
        [Fact]
        public async Task SeedAsync_CreatesDemoAccountsWithRolesAndGarage()
        {
            using var app = new TestApp();
            await SeedAsync(app);

            using var scope = app.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var admin = await users.FindByEmailAsync(DemoDataSeeder.AdminEmail);
            var rider = await users.FindByEmailAsync(DemoDataSeeder.RiderEmail);
            Assert.NotNull(admin);
            Assert.NotNull(rider);
            Assert.True(await users.IsInRoleAsync(admin, ApplicationRoles.Administrator));
            Assert.False(await users.IsInRoleAsync(rider, ApplicationRoles.Administrator));
            Assert.True(await users.IsInRoleAsync(rider, ApplicationRoles.User));
            Assert.True(await users.CheckPasswordAsync(rider, DemoDataSeeder.DemoPassword));

            Assert.Equal(3, await context.MotorcyclesFor(rider.Id).CountAsync());
            Assert.Equal(7, await context.ServiceRecordsFor(rider.Id).CountAsync());
            Assert.Equal(5, await context.MaintenanceTasksFor(rider.Id).CountAsync());
            Assert.Empty(await context.MotorcyclesFor(admin.Id).ToListAsync());
        }

        [Fact]
        public async Task SeedAsync_RunTwice_DoesNotDuplicateData()
        {
            using var app = new TestApp();
            await SeedAsync(app);
            await SeedAsync(app);

            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            Assert.Equal(2, await context.Users.CountAsync());
            Assert.Equal(3, await context.Motorcycles.CountAsync());
            Assert.Equal(7, await context.ServiceRecords.CountAsync());
        }

        [Fact]
        public async Task SeedAsync_DoesNotPromoteAnExistingAccountWithTheAdminEmail()
        {
            using var app = new TestApp();
            using (var setup = app.Services.CreateScope())
            {
                var setupUsers = setup.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
                var existing = new IdentityUser { UserName = DemoDataSeeder.AdminEmail, Email = DemoDataSeeder.AdminEmail };
                Assert.True((await setupUsers.CreateAsync(existing, "Existing123!")).Succeeded);
                Assert.True((await setupUsers.AddToRoleAsync(existing, ApplicationRoles.User)).Succeeded);
            }

            await SeedAsync(app);

            using var scope = app.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var admin = await users.FindByEmailAsync(DemoDataSeeder.AdminEmail);
            Assert.NotNull(admin);
            Assert.False(await users.IsInRoleAsync(admin, ApplicationRoles.Administrator));
            Assert.False(await users.CheckPasswordAsync(admin, DemoDataSeeder.DemoPassword));
        }

        private static async Task SeedAsync(TestApp app)
        {
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
        }
    }
}
