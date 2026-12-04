using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using Xunit;
using static MotoMaintenanceTracker.Tests.AccountAndOwnershipTests;
using static MotoMaintenanceTracker.Tests.AdminDashboardTests;

namespace MotoMaintenanceTracker.Tests
{
    public class AdminServiceCategoryTests
    {
        private const string Categories = "/Admin/ServiceCategories";

        [Fact]
        public async Task Category_routes_require_an_administrator_for_reads_and_writes()
        {
            using var app = new TestApp();
            using var guest = app.NewClient();
            using var member = app.NewClient();
            await Register(member, "member@example.com");
            var token = await GetToken(member, "/");

            foreach (var action in new[] { "", "/Create", "/Edit/2", "/Delete/2" })
            {
                var response = await guest.GetAsync(Categories + action);
                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                Assert.StartsWith("/Account/Login?", response.Headers.Location?.PathAndQuery);

                response = await member.GetAsync(Categories + action);
                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                Assert.StartsWith("/Account/AccessDenied?", response.Headers.Location?.PathAndQuery);
            }

            foreach (var action in new[] { "/Create", "/Edit/2", "/Delete/2" })
            {
                var response = await Post(guest, Categories + action, null, ("Name", "Tyres"));
                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                Assert.StartsWith("/Account/Login?", response.Headers.Location?.PathAndQuery);

                response = await Post(member, Categories + action, token, ("Name", "Tyres"));
                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                Assert.StartsWith("/Account/AccessDenied?", response.Headers.Location?.PathAndQuery);
            }

            Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync("/ServiceCategories")).StatusCode);
        }

        [Fact]
        public async Task Administrator_can_create_edit_and_delete_unreferenced_categories()
        {
            using var app = new TestApp();
            using var admin = await SignInAdministrator(app);
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var create = Categories + "/Create";
            var token = await GetToken(admin, create);

            Assert.Contains($"href=\"{Categories}\"", await admin.GetStringAsync("/Admin"));
            Assert.Contains("Brakes", await admin.GetStringAsync(Categories));
            var response = await Post(admin, create, token, ("Name", "  Suspension  "), ("Id", "2"));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(Categories, response.Headers.Location?.OriginalString);
            var category = await context.ServiceCategories.AsNoTracking().SingleAsync(c => c.Name == "Suspension");
            Assert.Equal("Suspension", category.Name);
            Assert.NotEqual(2, category.Id);

            var edit = $"{Categories}/Edit/{category.Id}";
            Assert.Contains($"action=\"{edit}\"", await admin.GetStringAsync(edit));
            Assert.Equal(HttpStatusCode.Redirect,
                (await Post(admin, edit, token, ("Name", "Suspension <Workshop>"), ("Id", "2"))).StatusCode);
            Assert.Contains("Suspension &lt;Workshop&gt;", await admin.GetStringAsync(Categories));
            Assert.True(await context.ServiceCategories.AnyAsync(c => c.Id == 2 && c.Name == "Brakes"));

            var delete = $"{Categories}/Delete/{category.Id}";
            Assert.Contains($"action=\"{delete}\"", await admin.GetStringAsync(delete));
            Assert.True(await context.ServiceCategories.AnyAsync(c => c.Id == category.Id));
            Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, delete, token)).StatusCode);
            Assert.False(await context.ServiceCategories.AnyAsync(c => c.Id == category.Id));
            Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(edit)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Post(admin, delete, token)).StatusCode);
        }

        [Fact]
        public async Task Category_forms_validate_input_and_reject_duplicate_names()
        {
            using var app = new TestApp();
            using var admin = await SignInAdministrator(app);
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var create = Categories + "/Create";
            var edit = Categories + "/Edit/2";
            var token = await GetToken(admin, create);

            foreach (var form in new[] { create, edit })
            {
                var html = await admin.GetStringAsync(form);
                Assert.Contains("data-val-required", html);
                Assert.Contains("data-val-length-max=\"50\"", html);
                Assert.Contains("data-val-regex-pattern", html);
                Assert.Contains("jquery.validate.unobtrusive.min.js", html);

                foreach (var name in new[] { "", "   ", new string('x', 51), "First\nSecond" })
                {
                    var response = await Post(admin, form, token, ("Name", name));
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    Assert.Contains("field-validation-error", await response.Content.ReadAsStringAsync());
                }
            }

            var duplicate = await Post(admin, create, token, ("Name", "  brakes  "));
            Assert.Contains("A category with this name already exists.", await duplicate.Content.ReadAsStringAsync());
            duplicate = await Post(admin, edit, token, ("Name", "  electrical "));
            Assert.Contains("A category with this name already exists.", await duplicate.Content.ReadAsStringAsync());
            Assert.Equal(5, await context.ServiceCategories.CountAsync());

            Assert.Equal(HttpStatusCode.Redirect,
                (await Post(admin, edit, token, ("Name", "brakes"))).StatusCode);
            Assert.Equal("brakes", (await context.ServiceCategories.AsNoTracking().SingleAsync(c => c.Id == 2)).Name);
        }

        [Fact]
        public async Task Referenced_category_cannot_be_deleted_and_admin_posts_require_antiforgery()
        {
            using var app = new TestApp();
            using var admin = await SignInAdministrator(app);
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var record = new ServiceRecord
            {
                Motorcycle = new Motorcycle { Brand = "Honda", Model = "CB500", IsDeleted = true },
                ServiceType = "Pads",
                ServiceCategoryId = 2
            };
            context.Add(record);
            await context.SaveChangesAsync();

            var delete = Categories + "/Delete/2";
            var confirm = await admin.GetStringAsync(delete);
            Assert.Contains("Categories linked to service records must be kept.", confirm);
            Assert.DoesNotContain("Delete category</button>", confirm);

            foreach (var action in new[] { "/Create", "/Edit/2", "/Delete/1" })
            {
                var response = await Post(admin, Categories + action, null, ("Name", "Suspension"));
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }

            var token = await GetToken(admin, Categories + "/Create");
            var blocked = await Post(admin, delete, token);
            Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
            Assert.Contains("This category is used by service records", await blocked.Content.ReadAsStringAsync());
            Assert.Equal(5, await context.ServiceCategories.CountAsync());
            Assert.Equal(2, (await context.ServiceRecords.AsNoTracking().SingleAsync()).ServiceCategoryId);
        }
    }
}
