using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using Xunit;
using static MotoMaintenanceTracker.Tests.AccountAndOwnershipTests;

namespace MotoMaintenanceTracker.Tests
{
    public class AdminDashboardTests
    {
        [Fact]
        public async Task Dashboard_requires_administrator_and_keeps_navigation_in_the_right_area()
        {
            using var app = new TestApp();
            using var guest = app.NewClient();
            using var member = app.NewClient();
            const string path = "/Admin";

            var challenge = await guest.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
            Assert.StartsWith("/Account/Login?", challenge.Headers.Location?.PathAndQuery);
            Assert.DoesNotContain("href=\"/Admin\"", await guest.GetStringAsync("/"));

            await Register(member, "member@example.com");
            var denied = await member.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
            Assert.StartsWith("/Account/AccessDenied?", denied.Headers.Location?.PathAndQuery);
            Assert.DoesNotContain("href=\"/Admin\"", await member.GetStringAsync("/"));

            using var admin = await SignInAdministrator(app);
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var active = new Motorcycle { Brand = "Honda", Model = "CB500" };
            var archived = new Motorcycle { Brand = "Yamaha", Model = "MT", IsDeleted = true };
            context.AddRange(active, archived,
                new MaintenanceTask { Title = "Open", Motorcycle = active },
                new MaintenanceTask { Title = "Archived", Motorcycle = archived },
                new MaintenanceTask { Title = "Done", IsCompleted = true },
                new ServiceRecord { Motorcycle = archived, ServiceType = "Oil change" });
            await context.SaveChangesAsync();

            var dashboard = await admin.GetStringAsync(path);
            Assert.Matches(@"Accounts</dt>\s*<dd>2</dd>", dashboard);
            Assert.Matches(@"Active motorcycles</dt>\s*<dd>1</dd>", dashboard);
            Assert.Matches(@"Service records</dt>\s*<dd>1</dd>", dashboard);
            Assert.Matches(@"Open maintenance tasks</dt>\s*<dd>1</dd>", dashboard);
            Assert.Contains("href=\"/Admin\"", await admin.GetStringAsync("/"));
            Assert.Contains("href=\"/Motorcycles\"", dashboard);
            Assert.Contains("action=\"/Account/Logout\"", dashboard);
        }

        internal static async Task<HttpClient> SignInAdministrator(TestApp app)
        {
            using var registration = app.NewClient();
            const string email = "admin@example.com";
            await Register(registration, email);

            using var scope = app.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = (await users.FindByEmailAsync(email))!;
            var bootstrap = scope.ServiceProvider.GetRequiredService<AdministratorBootstrap>();
            Assert.True((await bootstrap.ProvisionAsync(user.Id)).Succeeded);

            var admin = app.NewClient();
            var token = await GetToken(admin, "/Account/Login");
            var login = await Post(admin, "/Account/Login", token,
                ("Email", email), ("Password", Password));
            Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
            return admin;
        }
    }
}
