using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    public class MessageService : IMessageService
    {
        private readonly ApplicationDbContext _context;

        public MessageService(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task<PagedList<Message>> ListAsync(string userId, bool? read = null, int? page = null)
        {
            var query = _context.MessagesFor(userId).AsNoTracking();
            if (read.HasValue)
                query = query.Where(m => m.IsRead == read.Value);

            return PagedQuery.LoadAsync(query
                .OrderBy(m => m.IsDismissed)
                .ThenByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id), page);
        }

        public async Task<bool> MarkAsReadAsync(string userId, int id)
        {
            return await _context.MessagesFor(userId).Where(m => m.Id == id)
                .ExecuteUpdateAsync(m => m.SetProperty(message => message.IsRead, true)) != 0;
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
