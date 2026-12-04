
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;

namespace MotoMaintenanceTracker.Controllers
{
    [Authorize(Policy = ApplicationRoles.MemberPolicy)]
    public class MessagesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ReminderService _reminders;

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public MessagesController(ApplicationDbContext context, ReminderService reminders)
        {
            _context = context;
            _reminders = reminders;
        }

        // Display active messages
        public async Task<IActionResult> Index()
        {
            var messages = await _context.MessagesFor(UserId)
                .OrderBy(m => m.IsDismissed)
                .ThenByDescending(m => m.CreatedAt)
                .ToListAsync();

            return View(messages);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RefreshReminders(CancellationToken cancellationToken)
        {
            await _reminders.GenerateAsync(UserId, DateTime.Now, cancellationToken);
            return RedirectToAction(nameof(Index));
        }


        // Dismiss a message without permanently deleting it
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Dismiss(int id, string? returnUrl)
        {
            var message = await _context.MessagesFor(UserId).FirstOrDefaultAsync(m => m.Id == id);

            if (message == null)
                return NotFound();

            message.IsDismissed = true;

            await _context.SaveChangesAsync();

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction(nameof(Index));
        }

        // Permanently delete a message
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var message = await _context.MessagesFor(UserId).FirstOrDefaultAsync(m => m.Id == id);

            if (message == null)
                return NotFound();

            _context.Messages.Remove(message);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAll()
        {
            var messages = await _context.MessagesFor(UserId).ToListAsync();

            _context.Messages.RemoveRange(messages);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}
