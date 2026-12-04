using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class AccountAndOwnershipTests
    {
        internal const string Password = "Workshop!47";

        [Theory]
        [InlineData("/Motorcycles")]
        [InlineData("/ServiceRecords")]
        [InlineData("/MaintenanceTasks")]
        [InlineData("/Messages")]
        public async Task Private_pages_challenge_anonymous_visitors(string path)
        {
            using var app = new TestApp();
            using var client = app.NewClient();

            var response = await client.GetAsync(path);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/Account/Login", response.Headers.Location?.AbsolutePath);
            Assert.Contains("ReturnUrl=", response.Headers.Location!.Query);
        }

        [Fact]
        public async Task Registration_assigns_only_User_and_login_and_logout_use_Identity()
        {
            using var app = new TestApp();
            using var client = app.NewClient();
            var token = await GetToken(client, "/Account/Register");

            var rejected = await Post(client, "/Account/Register", null,
                ("Email", "rider@example.com"), ("Password", Password), ("ConfirmPassword", Password));
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

            await Register(client, "rider@example.com", token, ("Role", ApplicationRoles.Administrator));
            using var scope = app.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = await users.FindByEmailAsync("rider@example.com");
            Assert.NotNull(user);
            Assert.Equal(new[] { ApplicationRoles.User }, await users.GetRolesAsync(user));

            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            Assert.True(await roles.RoleExistsAsync(ApplicationRoles.Administrator));
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Motorcycles")).StatusCode);

            var logoutToken = await GetToken(client, "/Motorcycles");
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/Account/Logout", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Account/Logout", logoutToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Motorcycles")).StatusCode);

            const string login = "/Account/Login?returnUrl=https%3A%2F%2Fexample.invalid";
            var loginToken = await GetToken(client, login);
            var failed = await Post(client, login, loginToken,
                ("Email", "rider@example.com"), ("Password", "Wrong!234"));
            Assert.Contains("Invalid email or password.", await failed.Content.ReadAsStringAsync());

            var loggedIn = await Post(client, login, loginToken,
                ("Email", "rider@example.com"), ("Password", Password));
            Assert.Equal(HttpStatusCode.Redirect, loggedIn.StatusCode);
            Assert.Equal("/Motorcycles", loggedIn.Headers.Location?.OriginalString);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Motorcycles")).StatusCode);
        }

        [Fact]
        public async Task Ownership_applies_to_routes_forms_and_bulk_reminder_operations()
        {
            using var app = new TestApp();
            using var a = app.NewClient();
            using var b = app.NewClient();
            await Register(a, "a@example.com");
            await Register(b, "b@example.com");

            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ownerA = await context.Users.SingleAsync(u => u.Email == "a@example.com");
            var ownerB = await context.Users.SingleAsync(u => u.Email == "b@example.com");

            var own = new Motorcycle { OwnerId = ownerA.Id, Brand = "KTM", Model = "Duke", Year = 2024, Mileage = 100 };
            var other = new Motorcycle { OwnerId = ownerB.Id, Brand = "Yamaha", Model = "MT-07", Year = 2024, Mileage = 200 };
            var legacy = new Motorcycle { Brand = "Legacy Honda", Model = "CB", Year = 2020 };
            context.AddRange(own, other, legacy);
            var record = new ServiceRecord { Motorcycle = other, ServiceType = "Other service", ServiceDate = DateTime.Today };
            var task = new MaintenanceTask { OwnerId = ownerB.Id, Motorcycle = other, Title = "Other task", DueDate = DateTime.Today };
            context.AddRange(record, task);
            await context.SaveChangesAsync();

            var message = new Message { OwnerId = ownerB.Id, MaintenanceTaskId = task.Id, Title = "Other reminder", Content = "Other content" };
            context.AddRange(message,
                new Message { OwnerId = ownerA.Id, Title = "My reminder", Content = "Mine" },
                new Message { Title = "Legacy reminder", Content = "Unassigned" });
            await context.SaveChangesAsync();

            var garage = await a.GetStringAsync("/Motorcycles");
            Assert.Contains("KTM", garage);
            Assert.DoesNotContain("Yamaha", garage);
            Assert.DoesNotContain("Legacy Honda", garage);

            foreach (var (controller, id) in new[]
            {
                ("Motorcycles", other.Id), ("ServiceRecords", record.Id), ("MaintenanceTasks", task.Id)
            })
            {
                foreach (var action in new[] { "Details", "Edit", "Delete" })
                {
                    Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync($"/{controller}/{action}/{id}")).StatusCode);
                }
            }

            var token = await GetToken(a, "/Motorcycles/Create");
            foreach (var (path, fields) in new (string, (string, string)[])[]
            {
                ($"/Motorcycles/Edit/{other.Id}", [("Id", other.Id.ToString()), ("Brand", "Changed")]),
                ($"/Motorcycles/Edit/{own.Id}", [("Id", other.Id.ToString()), ("Brand", "Changed")]),
                ($"/Motorcycles/UpdateMileage/{other.Id}", [("Mileage", "999")]),
                ($"/Motorcycles/Delete/{other.Id}", [("Id", own.Id.ToString())]),
                ($"/ServiceRecords/Edit/{record.Id}", [("Id", record.Id.ToString()), ("MotorcycleId", own.Id.ToString())]),
                ($"/ServiceRecords/Delete/{record.Id}", []),
                ($"/MaintenanceTasks/Edit/{task.Id}", [("Id", task.Id.ToString()), ("MotorcycleId", own.Id.ToString())]),
                ($"/MaintenanceTasks/Delete/{task.Id}", []),
                ("/Messages/Dismiss", [("id", message.Id.ToString())]),
                ("/Messages/Delete", [("id", message.Id.ToString())])
            })
            {
                Assert.Equal(HttpStatusCode.NotFound, (await Post(a, path, token, fields)).StatusCode);
            }

            var messages = await a.GetStringAsync("/Messages");
            Assert.Contains("My reminder", messages);
            Assert.DoesNotContain("Other reminder", messages);
            Assert.DoesNotContain("Legacy reminder", messages);
            Assert.Equal(HttpStatusCode.Redirect, (await Post(a, "/Messages/DeleteAll", token)).StatusCode);
            Assert.Contains("Other reminder", await b.GetStringAsync("/Messages"));

            context.ChangeTracker.Clear();
            Assert.Equal(200, (await context.Motorcycles.FindAsync(other.Id))!.Mileage);
            Assert.False((await context.Motorcycles.FindAsync(other.Id))!.IsDeleted);
            Assert.Equal("Other service", (await context.ServiceRecords.FindAsync(record.Id))!.ServiceType);
            Assert.Equal("Other task", (await context.MaintenanceTasks.FindAsync(task.Id))!.Title);
            Assert.False((await context.Messages.FindAsync(message.Id))!.IsDismissed);
            Assert.False(await context.Messages.AnyAsync(m => m.OwnerId == ownerA.Id));
            Assert.True(await context.Messages.AnyAsync(m => m.OwnerId == null));
        }

        [Theory]
        [InlineData(0, "Maintenance due today")]
        [InlineData(1, "Maintenance due tomorrow")]
        [InlineData(7, "Maintenance coming up in 7 days")]
        public async Task Valid_workflow_preserves_mileage_service_tasks_reminders_and_soft_delete(
            int daysUntilDue, string reminderTitle)
        {
            using var app = new TestApp();
            using var client = app.NewClient();
            using var otherClient = app.NewClient();
            await Register(client, "owner@example.com");
            await Register(otherClient, "other@example.com");

            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var owner = await context.Users.SingleAsync(u => u.Email == "owner@example.com");
            var other = await context.Users.SingleAsync(u => u.Email == "other@example.com");
            var otherMotorcycle = new Motorcycle { OwnerId = other.Id, Brand = "Other", Model = "Bike", Year = 2020 };
            context.Motorcycles.Add(otherMotorcycle);
            await context.SaveChangesAsync();

            var token = await GetToken(client, "/Motorcycles/Create");
            var created = await Post(client, "/Motorcycles/Create", token,
                ("Brand", "Honda"), ("Model", "CB500"), ("Year", "2024"), ("Mileage", "300"),
                ("OwnerId", other.Id), ("IsDeleted", "true"));
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

            var motorcycle = await context.Motorcycles.SingleAsync(m => m.OwnerId == owner.Id);
            Assert.False(motorcycle.IsDeleted);
            var update = $"/Motorcycles/UpdateMileage/{motorcycle.Id}";
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, update, null, ("Mileage", "450"))).StatusCode);
            foreach (var mileage in new[] { "299", "1000001", "invalid", "" })
            {
                Assert.Equal(HttpStatusCode.BadRequest,
                    (await Post(client, update, token, ("Mileage", mileage))).StatusCode);
            }

            Assert.Equal(HttpStatusCode.Redirect,
                (await Post(client, update, token, ("Mileage", "450"))).StatusCode);

            var serviceDate = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var dueDate = DateTime.Today.AddDays(daysUntilDue).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            foreach (var (controller, fields, error) in new (string, (string, string)[], string)[]
            {
                ("ServiceRecords", [("ServiceType", "Oil change"), ("ServiceDate", serviceDate), ("Mileage", "450"), ("Cost", "40")],
                    "Please select a valid motorcycle."),
                ("MaintenanceTasks", [("Title", "Check chain"), ("DueDate", dueDate), ("DueMileage", "450")],
                    "Please select an active motorcycle.")
            })
            {
                var invalid = await Post(client, $"/{controller}/Create", token,
                    [.. fields, ("MotorcycleId", otherMotorcycle.Id.ToString())]);
                Assert.Contains(error, await invalid.Content.ReadAsStringAsync());

                var valid = await Post(client, $"/{controller}/Create", token,
                    [.. fields, ("MotorcycleId", motorcycle.Id.ToString()), ("OwnerId", other.Id)]);
                Assert.Equal(HttpStatusCode.Redirect, valid.StatusCode);
            }

            var edit = $"/Motorcycles/Edit/{motorcycle.Id}";
            Assert.Contains($"action=\"{edit}\"", await client.GetStringAsync(edit));
            Assert.Equal(HttpStatusCode.Redirect, (await Post(client, edit, token,
                ("Id", motorcycle.Id.ToString()), ("Brand", "Honda"), ("Model", "CB500F"),
                ("Year", "2024"), ("Mileage", "450"), ("OwnerId", other.Id))).StatusCode);

            var task = await context.MaintenanceTasks.SingleAsync();
            Assert.Equal(owner.Id, task.OwnerId);
            Assert.Contains("Oil change", await client.GetStringAsync("/ServiceRecords"));
            Assert.Contains("Check chain", await client.GetStringAsync("/MaintenanceTasks"));
            Assert.DoesNotContain(reminderTitle, await client.GetStringAsync("/Messages"));
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/Messages/RefreshReminders", null)).StatusCode);
            Assert.Empty(await context.Messages.ToListAsync());
            Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Messages/RefreshReminders", token)).StatusCode);
            Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Messages/RefreshReminders", token)).StatusCode);
            Assert.Contains(reminderTitle, await client.GetStringAsync("/Messages"));
            Assert.Contains(reminderTitle, await client.GetStringAsync("/Messages"));
            var reminder = await context.Messages.SingleAsync();
            Assert.Equal(owner.Id, reminder.OwnerId);
            Assert.Equal(task.Id, reminder.MaintenanceTaskId);

            Assert.Equal(HttpStatusCode.Redirect,
                (await Post(client, $"/Motorcycles/Delete/{motorcycle.Id}", token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await client.GetAsync($"/Motorcycles/Details/{motorcycle.Id}")).StatusCode);
            Assert.DoesNotContain("Check chain", await client.GetStringAsync("/MaintenanceTasks"));
            Assert.Contains("Oil change", await client.GetStringAsync("/ServiceRecords"));
            context.ChangeTracker.Clear();
            var saved = await context.Motorcycles.FindAsync(motorcycle.Id);
            Assert.Equal(450, saved!.Mileage);
            Assert.Equal("CB500F", saved.Model);
            Assert.Equal(owner.Id, saved.OwnerId);
            Assert.True(saved.IsDeleted);
        }

        internal static async Task Register(HttpClient client, string email, string? token = null,
            params (string, string)[] extra)
        {
            token ??= await GetToken(client, "/Account/Register");
            var response = await Post(client, "/Account/Register", token,
                [("Email", email), ("Password", Password), ("ConfirmPassword", Password), .. extra]);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }

        internal static async Task<string> GetToken(HttpClient client, string path)
        {
            var html = await client.GetStringAsync(path);
            var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
            Assert.True(match.Success, $"Expected an antiforgery token on {path}.");
            return WebUtility.HtmlDecode(match.Groups[1].Value);
        }

        internal static async Task<HttpResponseMessage> Post(HttpClient client, string path, string? token,
            params (string Key, string Value)[] fields)
        {
            var values = fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)).ToList();
            if (token != null)
            {
                values.Add(new("__RequestVerificationToken", token));
            }

            using var form = new FormUrlEncodedContent(values);
            return await client.PostAsync(path, form);
        }
    }
}
