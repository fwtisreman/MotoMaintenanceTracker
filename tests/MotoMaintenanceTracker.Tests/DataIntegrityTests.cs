using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using Xunit;
using static MotoMaintenanceTracker.Tests.AccountAndOwnershipTests;

namespace MotoMaintenanceTracker.Tests
{
    public class DataIntegrityTests
    {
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
    }
}
