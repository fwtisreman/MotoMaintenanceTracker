using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Controllers
{
    [Authorize(Policy = ApplicationRoles.MemberPolicy)]
    public class MaintenanceTasksController : Controller
    {
        private readonly IMaintenanceTaskService _tasks;
        private readonly IMotorcycleService _motorcycles;

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public MaintenanceTasksController(IMaintenanceTaskService tasks, IMotorcycleService motorcycles)
        {
            _tasks = tasks;
            _motorcycles = motorcycles;
        }

        public async Task<IActionResult> Index([FromQuery] MaintenanceTaskFilters filters, [FromQuery] int? page)
        {
            var motorcycles = await _motorcycles.OptionsAsync(UserId);
            ViewData["MotorcycleOptions"] = new SelectList(motorcycles, "Id", "Name", filters.MotorcycleId);
            ViewData["Filters"] = filters;
            return View(await _tasks.ListAsync(UserId, filters, page));
        }

        public async Task<IActionResult> Details(int? id)
        {
            var task = id.HasValue ? await _tasks.FindAsync(UserId, id.Value) : null;
            if (task == null)
                return NotFound();

            ViewData["MaintenanceReminder"] = await _tasks.FindReminderAsync(UserId, task.Id);

            return View(task);
        }

        public async Task<IActionResult> Create()
        {
            await LoadFormOptionsAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Create(
            [Bind("MotorcycleId,Title,Description,DueDate,DueMileage,IsCompleted")] MaintenanceTask task)
        {
            return SaveAsync(null, task, nameof(Create));
        }

        public async Task<IActionResult> Edit(int? id)
        {
            var task = id.HasValue ? await _tasks.FindAsync(UserId, id.Value) : null;
            if (task == null)
                return NotFound();

            await LoadFormOptionsAsync(task);
            return View(task);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([FromRoute] int id,
            [Bind("Id,MotorcycleId,Title,Description,DueDate,DueMileage,IsCompleted")] MaintenanceTask task)
        {
            if (id != task.Id)
                return NotFound();

            return await SaveAsync(id, task, nameof(Edit));
        }

        public async Task<IActionResult> Delete(int? id)
        {
            var task = id.HasValue ? await _tasks.FindAsync(UserId, id.Value) : null;
            return task == null ? NotFound() : View(task);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
        {
            if (!await _tasks.DeleteAsync(UserId, id))
                return NotFound();

            return RedirectToAction(nameof(Index));
        }

        private async Task<IActionResult> SaveAsync(int? id, MaintenanceTask task, string viewName)
        {
            var errors = await _tasks.SaveAsync(UserId, id, task, !ModelState.IsValid);
            if (errors == null)
                return NotFound();

            foreach (var error in errors)
                ModelState.AddModelError(error.Field, error.Message);

            if (!ModelState.IsValid)
            {
                await LoadFormOptionsAsync(task);
                return View(viewName, task);
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task LoadFormOptionsAsync(MaintenanceTask? task = null)
        {
            var motorcycles = await _motorcycles.OptionsAsync(UserId);
            ViewData["MotorcycleId"] = new SelectList(motorcycles, "Id", "Name", task?.MotorcycleId);
            ViewData["MotorcycleMileages"] = motorcycles.ToDictionary(m => m.Id, m => m.Mileage);
        }
    }
}
