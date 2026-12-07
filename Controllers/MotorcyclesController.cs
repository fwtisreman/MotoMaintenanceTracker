using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;

namespace MotoMaintenanceTracker.Controllers
{
    [Authorize(Policy = ApplicationRoles.MemberPolicy)]
    public class MotorcyclesController : Controller
    {
        private readonly IMotorcycleService _motorcycles;

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public MotorcyclesController(IMotorcycleService motorcycles)
        {
            _motorcycles = motorcycles;
        }

        public async Task<IActionResult> Index([FromQuery] string? search, [FromQuery] int? page)
        {
            ViewData["Search"] = search?.Trim();
            return View(await _motorcycles.ListAsync(UserId, search, page));
        }

        public Task<IActionResult> Details(int? id)
        {
            return ShowMotorcycleAsync(id, nameof(Details));
        }

        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Brand,Model,Year,Mileage")] Motorcycle motorcycle)
        {
            if (!ModelState.IsValid)
                return View(motorcycle);

            await _motorcycles.CreateAsync(UserId, motorcycle);
            return RedirectToAction(nameof(Index));
        }

        public Task<IActionResult> Edit(int? id)
        {
            return ShowMotorcycleAsync(id, nameof(Edit));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([FromRoute] int id, [Bind("Id,Brand,Model,Year,Mileage")] Motorcycle motorcycle)
        {
            if (id != motorcycle.Id)
                return NotFound();

            var change = await _motorcycles.EditAsync(UserId, id, motorcycle, !ModelState.IsValid);
            if (change == MotorcycleChange.NotFound)
                return NotFound();
            if (change == MotorcycleChange.Conflict)
                return MotorcycleConflict();

            AddMileageError(change, nameof(motorcycle.Mileage));
            if (!ModelState.IsValid)
                return View(motorcycle);

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> UpdateMileage([FromRoute] int id,
            [FromForm, Required, Range(0, 1000000)] int? mileage)
        {
            var (change, motorcycle) = await _motorcycles.UpdateMileageAsync(UserId, id, mileage, !ModelState.IsValid);
            if (change == MotorcycleChange.NotFound)
                return NotFound();
            if (change == MotorcycleChange.Conflict)
                return MotorcycleConflict();

            AddMileageError(change, nameof(mileage));
            if (!ModelState.IsValid)
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return View(nameof(Details), motorcycle);
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        public Task<IActionResult> Delete(int? id)
        {
            return ShowMotorcycleAsync(id, nameof(Delete));
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
        {
            var change = await _motorcycles.ArchiveAsync(UserId, id);
            if (change == MotorcycleChange.NotFound)
                return NotFound();
            if (change == MotorcycleChange.Conflict)
                return MotorcycleConflict();

            return RedirectToAction(nameof(Index));
        }

        private async Task<IActionResult> ShowMotorcycleAsync(int? id, string viewName)
        {
            var motorcycle = id.HasValue ? await _motorcycles.FindAsync(UserId, id.Value) : null;
            return motorcycle == null ? NotFound() : View(viewName, motorcycle);
        }

        private void AddMileageError(MotorcycleChange change, string field)
        {
            if (change == MotorcycleChange.DecreasedMileage)
                ModelState.AddModelError(field, "Mileage cannot decrease.");
            else if (change == MotorcycleChange.InvalidMileage && ModelState.GetFieldValidationState(field) !=
                Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Invalid)
                ModelState.AddModelError(field, "Enter a mileage between 0 and 1,000,000 km.");
        }

        private IActionResult MotorcycleConflict()
        {
            return Conflict("The motorcycle changed while you were editing it. Reload the page and try again.");
        }
    }
}
