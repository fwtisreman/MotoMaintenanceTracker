using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using Xunit;

namespace MotoMaintenanceTracker.Tests
{
    public class MessageServiceTests
    {
        [Fact]
        public async Task DismissAndDeleteAffectOnlyMessagesOwnedByTheUser()
        {
            using var database = new ServiceTestDatabase();
            await using var context = database.NewContext();
            var own = new Message { OwnerId = "alice", Title = "Own message", Content = "Own message" };
            var other = new Message { OwnerId = "bob", Title = "Other message", Content = "Other message" };
            var legacy = new Message { Title = "Legacy message", Content = "Legacy message" };
            context.Messages.AddRange(own, other, legacy);
            await context.SaveChangesAsync();

            var service = new MessageService(context);
            Assert.False(await service.DismissAsync("alice", other.Id));
            Assert.False(await service.DeleteAsync("alice", other.Id));
            Assert.True(await service.DismissAsync("alice", own.Id));
            Assert.True(Assert.Single((await service.ListAsync("alice")).Items).IsDismissed);
            Assert.True(await service.DeleteAsync("alice", own.Id));
            Assert.False(await service.DeleteAsync("alice", own.Id));

            context.Messages.Add(new Message { OwnerId = "alice", Title = "New message", Content = "New message" });
            await context.SaveChangesAsync();
            await service.DeleteAllAsync("alice");
            Assert.Empty((await service.ListAsync("alice")).Items);
            Assert.False(Assert.Single((await service.ListAsync("bob")).Items).IsDismissed);
            Assert.True(await context.Messages.AsNoTracking().AnyAsync(m => m.Id == legacy.Id && m.OwnerId == null));
        }
    }
}
