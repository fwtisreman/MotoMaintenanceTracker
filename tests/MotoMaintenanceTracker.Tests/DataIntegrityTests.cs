using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using Xunit;
using static MotoMaintenanceTracker.Tests.AccountAndOwnershipTests;

namespace MotoMaintenanceTracker.Tests
{
    public class DataIntegrityTests
    {
        [Theory]
        [InlineData(false, "0", "Enter the service date.")]
        [InlineData(true, "-0.01", "between 0 and 100000")]
        [InlineData(true, "100000.01", "between 0 and 100000")]
        public async Task Service_form_rejects_missing_dates_and_out_of_range_costs(
            bool includeDate, string cost, string error)
        {
            using var app = new TestApp();
            using var client = app.NewClient();
            await Register(client, "service@example.com");

            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var owner = await context.Users.SingleAsync();
            var motorcycle = new Motorcycle { OwnerId = owner.Id, Brand = "Honda", Model = "CB500", Year = 2024 };
            context.Motorcycles.Add(motorcycle);
            await context.SaveChangesAsync();

            const string path = "/ServiceRecords/Create";
            var token = await GetToken(client, path);
            var amount = decimal.Parse(cost, CultureInfo.InvariantCulture).ToString(CultureInfo.CurrentCulture);
            var fields = new List<(string, string)>
            {
                ("MotorcycleId", motorcycle.Id.ToString()), ("ServiceType", "Oil change"),
                ("Mileage", "0"), ("Cost", amount)
            };
            if (includeDate)
                fields.Add(("ServiceDate", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

            var response = await Post(client, path, token, fields.ToArray());

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains(error, await response.Content.ReadAsStringAsync());
            Assert.False(await context.ServiceRecords.AnyAsync());
        }

        [Fact]
        public async Task Service_forms_validate_categories_and_keep_existing_service_type()
        {
            using var app = new TestApp();
            using var client = app.NewClient();
            await Register(client, "service@example.com");

            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var owner = await context.Users.SingleAsync();
            var motorcycle = new Motorcycle { OwnerId = owner.Id, Brand = "Honda", Model = "CB500", Year = 2024 };
            var record = new ServiceRecord
            {
                Motorcycle = motorcycle,
                ServiceType = "Custom legacy service",
                ServiceDate = DateTime.Today,
                Notes = "Original note"
            };
            context.Add(record);
            await context.SaveChangesAsync();
            var brakes = await context.ServiceCategories.SingleAsync(c => c.Name == "Brakes");
            var path = $"/ServiceRecords/Edit/{record.Id}";
            var token = await GetToken(client, path);
            Assert.Contains("Brakes", await client.GetStringAsync("/ServiceRecords/Create"));
            Assert.Contains("Custom legacy service", await client.GetStringAsync(path));

            (string, string)[] fields =
            [
                ("MotorcycleId", motorcycle.Id.ToString()), ("ServiceType", record.ServiceType),
                ("ServiceDate", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                ("Mileage", "0"), ("Cost", "0"), ("Notes", record.Notes!)
            ];
            var invalid = await Post(client, "/ServiceRecords/Create", token,
                [.. fields, ("ServiceCategoryId", "999")]);
            Assert.Contains("Please select a valid service category.", await invalid.Content.ReadAsStringAsync());
            Assert.Equal(1, await context.ServiceRecords.CountAsync());

            var valid = await Post(client, path, token,
                [.. fields, ("Id", record.Id.ToString()), ("ServiceCategoryId", brakes.Id.ToString())]);
            Assert.Equal(HttpStatusCode.Redirect, valid.StatusCode);

            context.ChangeTracker.Clear();
            var saved = await context.ServiceRecords.SingleAsync();
            Assert.Equal(brakes.Id, saved.ServiceCategoryId);
            Assert.Equal("Custom legacy service", saved.ServiceType);
            Assert.Equal("Original note", saved.Notes);
            Assert.Contains("Brakes", await client.GetStringAsync($"/ServiceRecords/Details/{record.Id}"));

            Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/ServiceRecords/Create", token,
                [.. fields, ("ServiceCategoryId", brakes.Id.ToString())])).StatusCode);
            Assert.Equal(2, await context.ServiceRecords.CountAsync(r => r.ServiceCategoryId == brakes.Id));
        }

        [Fact]
        public async Task Category_constraints_reject_blank_duplicate_and_referenced_deletes()
        {
            using var app = new TestApp();
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await context.Database.EnsureCreatedAsync());
            Assert.Equal(5, await context.ServiceCategories.CountAsync());

            foreach (var name in new[] { "   ", "brakes" })
            {
                context.Add(new ServiceCategory { Name = name });
                await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
                context.ChangeTracker.Clear();
            }

            var category = await context.ServiceCategories.SingleAsync(c => c.Name == "Brakes");
            var motorcycle = new Motorcycle { Brand = "Honda", Model = "CB500", Year = 2024 };
            var record = new ServiceRecord { Motorcycle = motorcycle, ServiceType = "Pads", ServiceCategoryId = 999 };
            context.Add(record);
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
            record.ServiceCategory = category;
            record.ServiceCategoryId = category.Id;
            await context.SaveChangesAsync();

            context.Remove(category);
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
            context.ChangeTracker.Clear();
            Assert.Equal(category.Id, (await context.ServiceRecords.SingleAsync()).ServiceCategoryId);
        }

        [Fact]
        public void Sql_server_provider_generates_schema_without_a_connection()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer().Options;
            using var context = new ApplicationDbContext(options);
            var script = context.Database.GenerateCreateScript();

            Assert.Contains("CREATE TABLE [AspNetUsers]", script);
            Assert.Contains("CREATE TABLE [ServiceCategories]", script);
            Assert.Contains("[ServiceCategoryId] int NULL", script);
            Assert.Contains("CREATE UNIQUE INDEX [IX_ServiceCategories_Name]", script);
            Assert.Contains("CK_ServiceCategories_Name_NotBlank", script);
            Assert.Contains("Latin1_General_100_CI_AS_SC", script);
            Assert.Contains("FOREIGN KEY ([ServiceCategoryId]) REFERENCES [ServiceCategories] ([Id])", script);
            Assert.DoesNotContain("REFERENCES [ServiceCategories] ([Id]) ON DELETE", script);
            Assert.DoesNotContain("REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE",
                string.Join('\n', script.Split('\n').Where(line => line.Contains("OwnerId"))));
            Assert.Contains("Engine and fluids", script);
            Assert.Contains("ADMINISTRATOR", script);
        }

        [Fact]
        public async Task Bootstrap_only_provisions_the_explicit_first_registered_user()
        {
            using var app = new TestApp();
            using var first = app.NewClient();
            using var second = app.NewClient();
            await Register(first, "first@example.com");
            await Register(second, "second@example.com");

            using var scope = app.Services.CreateScope();
            var bootstrap = scope.ServiceProvider.GetRequiredService<AdministratorBootstrap>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var unregistered = new IdentityUser { UserName = "no-role@example.com", Email = "no-role@example.com" };
            Assert.True((await users.CreateAsync(unregistered)).Succeeded);
            Assert.False((await bootstrap.ProvisionAsync("missing")).Succeeded);
            Assert.False((await bootstrap.ProvisionAsync(unregistered.Id)).Succeeded);
            Assert.Empty(await users.GetUsersInRoleAsync(ApplicationRoles.Administrator));

            var firstUser = (await users.FindByEmailAsync("first@example.com"))!;
            var secondUser = (await users.FindByEmailAsync("second@example.com"))!;
            Assert.True((await bootstrap.ProvisionAsync(firstUser.Id)).Succeeded);
            Assert.True((await bootstrap.ProvisionAsync(firstUser.Id)).Succeeded);
            Assert.False((await bootstrap.ProvisionAsync(secondUser.Id)).Succeeded);
            Assert.Equal(firstUser.Id, (await users.GetUsersInRoleAsync(ApplicationRoles.Administrator)).Single().Id);
        }

        [Fact]
        public async Task Concurrent_refreshes_create_one_reminder_and_keep_other_tasks_out()
        {
            using var app = new TestApp();
            using var client = app.NewClient();
            using var otherClient = app.NewClient();
            await Register(client, "rider@example.com");
            await Register(otherClient, "other@example.com");
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var rider = await context.Users.SingleAsync(u => u.Email == "rider@example.com");
            var other = await context.Users.SingleAsync(u => u.Email == "other@example.com");
            var motorcycle = new Motorcycle { OwnerId = rider.Id, Brand = "Honda", Model = "CB500", Year = 2024 };
            var deleted = new Motorcycle { OwnerId = rider.Id, Brand = "Yamaha", Model = "MT", Year = 2024, IsDeleted = true };
            var due = new MaintenanceTask { OwnerId = rider.Id, Motorcycle = motorcycle, Title = "Due", DueDate = DateTime.Today };
            context.AddRange(due,
                new MaintenanceTask { OwnerId = rider.Id, Motorcycle = motorcycle, Title = "Past", DueDate = DateTime.Today.AddDays(-1) },
                new MaintenanceTask { OwnerId = rider.Id, Motorcycle = motorcycle, Title = "Done", DueDate = DateTime.Today, IsCompleted = true },
                new MaintenanceTask { OwnerId = rider.Id, Motorcycle = deleted, Title = "Deleted", DueDate = DateTime.Today },
                new MaintenanceTask { OwnerId = other.Id, Motorcycle = motorcycle, Title = "Other", DueDate = DateTime.Today },
                new MaintenanceTask { Motorcycle = motorcycle, Title = "Legacy", DueDate = DateTime.Today });
            await context.SaveChangesAsync();
            var token = await GetToken(client, "/Messages");

            var responses = await Task.WhenAll(Enumerable.Range(0, 4)
                .Select(_ => Task.Run(() => Post(client, "/Messages/RefreshReminders", token))));
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.Redirect, response.StatusCode));
            Assert.Equal(due.Id, (await context.Messages.SingleAsync()).MaintenanceTaskId);
            Assert.Equal(1, await context.MaintenanceTasks.CountAsync(t => t.DueDateReminderSent));

            var edit = await Post(client, $"/MaintenanceTasks/Edit/{due.Id}", token,
                ("Id", due.Id.ToString()), ("MotorcycleId", motorcycle.Id.ToString()), ("Title", due.Title),
                ("DueDate", DateTime.Today.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
            Assert.False(await context.MaintenanceTasks.AnyAsync(t => t.Id == due.Id && t.DueDateReminderSent));
            Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Messages/RefreshReminders", token)).StatusCode);
            Assert.Equal(2, await context.Messages.CountAsync(m => m.MaintenanceTaskId == due.Id));
            Assert.True(await context.MaintenanceTasks.AnyAsync(t => t.Id == due.Id && t.OneDayReminderSent));
        }

        [Fact]
        public async Task A_failed_message_insert_rolls_back_the_reminder_claim()
        {
            using var app = new TestApp();
            using var client = app.NewClient();
            await Register(client, "rollback@example.com");
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var rider = await context.Users.SingleAsync();
            var motorcycle = new Motorcycle { OwnerId = rider.Id, Brand = "Honda", Model = "CB500", Year = 2024 };
            context.MaintenanceTasks.Add(new MaintenanceTask
            {
                OwnerId = rider.Id, Motorcycle = motorcycle, Title = "Due", DueDate = DateTime.Today
            });
            await context.SaveChangesAsync();
            await context.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectMessage BEFORE INSERT ON Messages BEGIN SELECT RAISE(ABORT, 'Test failure'); END;");

            using var reminderScope = app.Services.CreateScope();
            var reminders = reminderScope.ServiceProvider.GetRequiredService<IReminderService>();
            await Assert.ThrowsAsync<DbUpdateException>(
                () => reminders.GenerateAsync(rider.Id, DateTime.Today, CancellationToken.None));

            Assert.Empty(await context.Messages.ToListAsync());
            Assert.False(await context.MaintenanceTasks.AnyAsync(t => t.DueDateReminderSent));
        }
    }
}
