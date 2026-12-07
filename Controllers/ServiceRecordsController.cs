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
    public class ServiceRecordsController : Controller
    {
        private readonly IServiceRecordService _records;
        private readonly IMotorcycleService _motorcycles;
        private readonly IServiceCategoryService _categories;

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public ServiceRecordsController(IServiceRecordService records, IMotorcycleService motorcycles,
            IServiceCategoryService categories)
        {
            _records = records;
            _motorcycles = motorcycles;
            _categories = categories;
        }

        public async Task<IActionResult> Index([FromQuery] ServiceRecordFilters filters, [FromQuery] int? page)
        {
            var motorcycles = await _motorcycles.OptionsAsync(UserId, includeArchived: true);
            var categories = await _categories.OptionsAsync();
            ViewData["MotorcycleOptions"] = new SelectList(motorcycles, "Id", "Name", filters.MotorcycleId);
            ViewData["CategoryOptions"] = new SelectList(categories, "Id", "Name", filters.ServiceCategoryId);
            ViewData["Filters"] = filters;
            return View(await _records.ListAsync(UserId, filters, page));
        }

        public async Task<IActionResult> Details(int? id)
        {
            var record = id.HasValue ? await _records.FindAsync(UserId, id.Value) : null;
            if (record == null)
                return NotFound();

            return View(record);
        }

        public async Task<IActionResult> Create()
        {
            await LoadFormOptionsAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Create(
            [Bind("MotorcycleId,ServiceCategoryId,ServiceType,ServiceDate,Mileage,Cost,Notes")] ServiceRecord record)
        {
            return SaveAsync(null, record, nameof(Create));
        }

        public async Task<IActionResult> Edit(int? id)
        {
            var record = id.HasValue ? await _records.FindAsync(UserId, id.Value) : null;
            if (record == null)
                return NotFound();

            await LoadFormOptionsAsync(record);
            return View(record);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([FromRoute] int id,
            [Bind("Id,MotorcycleId,ServiceCategoryId,ServiceType,ServiceDate,Mileage,Cost,Notes")] ServiceRecord record)
        {
            if (id != record.Id)
                return NotFound();

            return await SaveAsync(id, record, nameof(Edit));
        }

        public async Task<IActionResult> Delete(int? id)
        {
            var record = id.HasValue ? await _records.FindAsync(UserId, id.Value) : null;
            return record == null ? NotFound() : View(record);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
        {
            if (!await _records.DeleteAsync(UserId, id))
                return NotFound();

            return RedirectToAction(nameof(Index));
        }

        private async Task<IActionResult> SaveAsync(int? id, ServiceRecord record, string viewName)
        {
            var errors = await _records.SaveAsync(UserId, id, record, !ModelState.IsValid);
            if (errors == null)
                return NotFound();

            foreach (var error in errors)
                ModelState.AddModelError(error.Field, error.Message);

            if (!ModelState.IsValid)
            {
                await LoadFormOptionsAsync(record);
                return View(viewName, record);
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task LoadFormOptionsAsync(ServiceRecord? record = null)
        {
            var motorcycles = await _motorcycles.OptionsAsync(UserId);
            ViewData["MotorcycleId"] = new SelectList(motorcycles, "Id", "Name", record?.MotorcycleId);
            var categories = await _categories.OptionsAsync();
            ViewData["ServiceCategoryId"] = new SelectList(categories, "Id", "Name", record?.ServiceCategoryId);
        }
    }
}
