using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Services
{
    public class MessageService
    {
        private readonly ApplicationDbContext _context;

        public MessageService(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task<List<Message>> ListAsync(string userId)
        {
            return _context.MessagesFor(userId).AsNoTracking()
                .OrderBy(m => m.IsDismissed)
                .ThenByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .ToListAsync();
        }

        public async Task<bool> DismissAsync(string userId, int id)
        {
            return await _context.MessagesFor(userId).Where(m => m.Id == id)
                .ExecuteUpdateAsync(m => m.SetProperty(message => message.IsDismissed, true)) != 0;
        }

        public async Task<bool> DeleteAsync(string userId, int id)
        {
            return await _context.MessagesFor(userId).Where(m => m.Id == id).ExecuteDeleteAsync() != 0;
        }

        public Task DeleteAllAsync(string userId)
        {
            return _context.MessagesFor(userId).ExecuteDeleteAsync();
        }
    }
}
