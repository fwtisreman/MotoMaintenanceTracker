using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using Xunit;
using static MotoMaintenanceTracker.Tests.AccountAndOwnershipTests;
using static MotoMaintenanceTracker.Tests.MotorcycleListingTests;

namespace MotoMaintenanceTracker.Tests
{
    public class AdminCategoryListingTests
    {
        [Fact]
        public async Task AdminSearchPaginatesMatchingNamesAndKeepsUsageCountsAndRoleGuard()
        {
            using var app = new TestApp();
            using var guest = app.NewClient();
            using var member = app.NewClient();
            await Register(member, "member@example.com");
            using var admin = await AdminDashboardTests.SignInAdministrator(app);
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var categories = Enumerable.Range(1, 12).Reverse()
                .Select(i => new ServiceCategory { Name = $"Workshop check {i:D2}" }).ToList();
            var motorcycle = new Motorcycle { Brand = "Honda", Model = "CB500" };
            context.ServiceCategories.AddRange(categories);
            context.ServiceRecords.Add(new ServiceRecord
            {
                Motorcycle = motorcycle, ServiceCategory = categories[0], ServiceType = "Workshop check"
            });
            context.ServiceCategories.AddRange(
                new ServiceCategory { Name = "Special 10% check" },
                new ServiceCategory { Name = "Special 100 check" });
            await context.SaveChangesAsync();

            const string path = "/Admin/ServiceCategories";
            const string search = path + "?search=wOrKshop+check";
            var challenge = await guest.GetAsync(search);
            Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
            Assert.StartsWith("/Account/Login?", challenge.Headers.Location?.PathAndQuery);
            var denied = await member.GetAsync(search);
            Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
            Assert.StartsWith("/Account/AccessDenied?", denied.Headers.Location?.PathAndQuery);

            var first = await admin.GetStringAsync(search + "&page=invalid");
            Assert.Contains("12 results", first);
            Assert.Contains("Workshop check 01", first);
            Assert.Contains("Workshop check 10", first);
            Assert.DoesNotContain("Workshop check 11", first);
            var next = Link(first, "Next");
            Assert.StartsWith(path, next);
            Assert.Contains("search=wOrKshop", next);
            var last = await admin.GetStringAsync(next);
            Assert.Contains("Page 2 of 2", last);
            Assert.Contains("Workshop check 11", last);
            Assert.Matches("""Workshop check 12</div>\s*</th>\s*<td role="cell">\s*<span[^>]*>Service records</span>\s*<div>1</div>""", last);
            Assert.DoesNotContain("Delete Workshop check 12", last);
            Assert.Contains("Workshop check 12", await admin.GetStringAsync(search + "&page=999"));
            Assert.Contains("19 results", await admin.GetStringAsync(Link(first, "Clear filters")));

            var literal = await admin.GetStringAsync(path + "?search=10%25");
            Assert.Contains(">1 result</p>", literal);
            Assert.Contains("Special 10% check", literal);
            Assert.DoesNotContain("Special 100 check", literal);
            Assert.Contains("No service categories match your search.",
                await admin.GetStringAsync(path + "?search=absent&page=10"));
        }
    }
}
