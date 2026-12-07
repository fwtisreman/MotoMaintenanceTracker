using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;

namespace MotoMaintenanceTracker.Controllers
{
    [Authorize(Policy = ApplicationRoles.MemberPolicy)]
    public class MessagesController : Controller
    {
        private readonly IMessageService _messages;
        private readonly IReminderService _reminders;

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public MessagesController(IMessageService messages, IReminderService reminders)
        {
            _messages = messages;
            _reminders = reminders;
        }

        public async Task<IActionResult> Index([FromQuery] bool? read, [FromQuery] int? page)
        {
            ViewData["Read"] = read;
            return View(await _messages.ListAsync(UserId, read, page));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RefreshReminders(CancellationToken cancellationToken)
        {
            await _reminders.GenerateAsync(UserId, DateTime.Now, cancellationToken);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead([FromRoute] int id, [FromQuery] bool? read, [FromQuery] int? page)
        {
            if (!await _messages.MarkAsReadAsync(UserId, id))
                return NotFound();

            return RedirectToAction(nameof(Index), new { read, page });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Dismiss(int id, string? returnUrl)
        {
            if (!await _messages.DismissAsync(UserId, id))
                return NotFound();

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            if (!await _messages.DeleteAsync(UserId, id))
                return NotFound();

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAll()
        {
            await _messages.DeleteAllAsync(UserId);
            return RedirectToAction(nameof(Index));
        }
    }
}
