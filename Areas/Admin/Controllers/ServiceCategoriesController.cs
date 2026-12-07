using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoMaintenanceTracker.Areas.Admin.ViewModels;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;

namespace MotoMaintenanceTracker.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = ApplicationRoles.Administrator)]
    public class ServiceCategoriesController : Controller
    {
        private readonly IServiceCategoryService _categories;

        public ServiceCategoriesController(IServiceCategoryService categories)
        {
            _categories = categories;
        }

        [HttpGet]
        public async Task<IActionResult> Index([FromQuery] string? search, [FromQuery] int? page)
        {
            ViewData["Search"] = search?.Trim();
            return View(await _categories.ListAsync(search, page));
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new ServiceCategoryFormViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> Create(ServiceCategoryFormViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            return await SaveAsync(null, model, nameof(Create));
        }

        [HttpGet]
        public async Task<IActionResult> Edit([FromRoute] int id)
        {
            var name = await _categories.FindNameAsync(id);
            if (name == null)
                return NotFound();

            return View(new ServiceCategoryFormViewModel { Name = name });
        }

        [HttpPost]
        public async Task<IActionResult> Edit([FromRoute] int id, ServiceCategoryFormViewModel model)
        {
            if (!ModelState.IsValid)
                return await _categories.FindNameAsync(id) == null ? NotFound() : View(model);

            return await SaveAsync(id, model, nameof(Edit));
        }

        [HttpGet]
        public async Task<IActionResult> Delete([FromRoute] int id)
        {
            var category = await _categories.FindUsageAsync(id);
            return category == null ? NotFound() : View(category);
        }

        [HttpPost, ActionName(nameof(Delete))]
        public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
        {
            var change = await _categories.DeleteAsync(id);
            if (change == CategoryChange.Saved)
                return RedirectToAction(nameof(Index));
            if (change == CategoryChange.NotFound)
                return NotFound();

            var model = await _categories.FindUsageAsync(id);
            if (model == null)
                return NotFound();

            ModelState.AddModelError(string.Empty, "This category is used by service records and cannot be deleted.");
            Response.StatusCode = StatusCodes.Status409Conflict;
            return View(nameof(Delete), model);
        }

        private async Task<IActionResult> SaveAsync(int? id, ServiceCategoryFormViewModel model, string viewName)
        {
            var change = await _categories.SaveAsync(id, model.Name);
            if (change == CategoryChange.NotFound)
                return NotFound();
            if (change == CategoryChange.Saved)
                return RedirectToAction(nameof(Index));

            var message = change == CategoryChange.DuplicateName
                ? "A category with this name already exists."
                : "Enter a category name on one line using 50 characters or fewer.";
            ModelState.AddModelError(nameof(model.Name), message);
            return View(viewName, model);
        }
    }
}
