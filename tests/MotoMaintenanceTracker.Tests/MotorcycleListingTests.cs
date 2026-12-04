using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class MotorcycleListingTests
    {
        [Fact]
        public async Task SearchPagesContainOnlyActiveOwnedMotorcyclesInIdOrder()
        {
            using var app = new TestApp();
            using var rider = app.NewClient();
            using var other = app.NewClient();
            await AccountAndOwnershipTests.Register(rider, "rider@example.com");
            await AccountAndOwnershipTests.Register(other, "other@example.com");

            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ownerId = (await context.Users.SingleAsync(u => u.Email == "rider@example.com")).Id;
            var otherId = (await context.Users.SingleAsync(u => u.Email == "other@example.com")).Id;
            context.Motorcycles.AddRange(Enumerable.Range(1, 21).Reverse().Select(i => new Motorcycle
            {
                Id = i, OwnerId = ownerId, Brand = "Honda", Model = $"CB-{i:D2}", Year = 2020
            }));
            context.Motorcycles.AddRange(
                new Motorcycle { Id = 22, OwnerId = otherId, Brand = "Honda", Model = "Foreign", Year = 2020 },
                new Motorcycle { Id = 23, OwnerId = ownerId, Brand = "Honda", Model = "Archived", Year = 2020, IsDeleted = true },
                new Motorcycle { Id = 24, OwnerId = ownerId, Brand = "Yamaha", Model = "MT-07", Year = 2020 });
            await context.SaveChangesAsync();

            var first = await rider.GetStringAsync("/Motorcycles?search=hOnDa&page=invalid");
            Assert.Contains("21 results", first);
            Assert.Contains("Page 1 of 3", first);
            Assert.Equal(Enumerable.Range(1, 10), Models(first));

            var next = Link(first, "Next");
            Assert.Contains("search=hOnDa", next);
            var middle = await rider.GetStringAsync(next);
            Assert.Contains("Page 2 of 3", middle);
            Assert.Equal(Enumerable.Range(11, 10), Models(middle));
            Assert.Equal(Models(first), Models(await rider.GetStringAsync(Link(middle, "Previous"))));

            var last = await rider.GetStringAsync(Link(middle, "Next"));
            Assert.Contains("Page 3 of 3", last);
            Assert.Equal(new[] { 21 }, Models(last));
            Assert.Equal(Models(last), Models(await rider.GetStringAsync("/Motorcycles?search=honda&page=2147483647")));
            Assert.Equal(Models(first), Models(await rider.GetStringAsync("/Motorcycles?search=honda&page=-5")));
            Assert.Contains("22 results", await rider.GetStringAsync(Link(first, "Clear filters")));

            var single = await rider.GetStringAsync("/Motorcycles?search=%20honda%20CB-15%20");
            Assert.Contains(">1 result</p>", single);
            Assert.Equal(new[] { 15 }, Models(single));
            Assert.Contains("0 results", await rider.GetStringAsync("/Motorcycles?search=Foreign&page=2"));
            Assert.Contains("0 results", await rider.GetStringAsync("/Motorcycles?search=Archived"));
            Assert.Contains(">1 result</p>", await other.GetStringAsync("/Motorcycles?search=honda"));
        }

        private static IEnumerable<int> Models(string html)
        {
            return Regex.Matches(html, "<div>CB-([0-9]+)</div>").Select(match => int.Parse(match.Groups[1].Value));
        }

        internal static string Link(string html, string label)
        {
            var match = Regex.Match(html, $"""<a[^>]*href="([^"]+)"[^>]*>\s*{Regex.Escape(label)}\s*</a>""");
            Assert.True(match.Success, $"Expected a {label} link.");
            return WebUtility.HtmlDecode(match.Groups[1].Value);
        }
    }
}
