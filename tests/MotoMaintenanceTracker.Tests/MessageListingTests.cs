using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using Xunit;
using static MotoMaintenanceTracker.Tests.AccountAndOwnershipTests;
using static MotoMaintenanceTracker.Tests.MotorcycleListingTests;

namespace MotoMaintenanceTracker.Tests
{
    public class MessageListingTests
    {
        [Fact]
        public async Task ReadFilterKeepsOwnerScopeAndStableOrderWithoutChangingMessageState()
        {
            using var app = new TestApp();
            using var rider = app.NewClient();
            using var other = app.NewClient();
            await Register(rider, "rider@example.com");
            await Register(other, "other@example.com");
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ownerId = (await context.Users.SingleAsync(u => u.Email == "rider@example.com")).Id;
            var otherId = (await context.Users.SingleAsync(u => u.Email == "other@example.com")).Id;
            var created = new DateTime(2025, 1, 15, 10, 0, 0);
            context.Messages.AddRange(Enumerable.Range(1, 12).Select(i => new Message
            {
                Id = i, OwnerId = ownerId, Title = $"Read message {i:D2}", CreatedAt = created, IsRead = true
            }));
            context.Messages.AddRange(
                new Message
                {
                    Id = 13, OwnerId = ownerId, Title = "Dismissed read message", CreatedAt = created.AddDays(1),
                    IsRead = true, IsDismissed = true
                },
                new Message { Id = 14, OwnerId = ownerId, Title = "Unread rider message", CreatedAt = created },
                new Message { Id = 15, OwnerId = otherId, Title = "Foreign read message", CreatedAt = created, IsRead = true });
            await context.SaveChangesAsync();

            var first = await rider.GetStringAsync("/Messages?read=true");
            Assert.Contains("13 results", first);
            Assert.Contains("Read message 12", first);
            Assert.Contains("Read message 03", first);
            Assert.DoesNotContain("Read message 02", first);
            Assert.DoesNotContain("Dismissed read message", first);
            var next = Link(first, "Next");
            Assert.Contains("read=true", next);
            var last = await rider.GetStringAsync(next);
            Assert.Contains("Read message 02", last);
            Assert.Contains("Dismissed read message", last);
            Assert.DoesNotContain("Foreign read message", last);

            var unread = await rider.GetStringAsync("/Messages?read=false");
            Assert.Contains(">1 result</p>", unread);
            Assert.Contains("Unread rider message", unread);
            Assert.DoesNotContain("Read message 12", unread);
            Assert.Contains("14 results", await rider.GetStringAsync("/Messages?read=invalid"));
            Assert.Contains("Foreign read message", await other.GetStringAsync("/Messages?read=true"));
            Assert.False((await context.Messages.AsNoTracking().SingleAsync(m => m.Id == 14)).IsRead);
        }
    }
}
