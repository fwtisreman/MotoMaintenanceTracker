using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Areas.Admin.ViewModels;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;

namespace MotoMaintenanceTracker.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = ApplicationRoles.Administrator)]
    public class ServiceCategoriesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ServiceCategoryService _categories;

        public ServiceCategoriesController(ApplicationDbContext context, ServiceCategoryService categories)
        {
            _context = context;
            _categories = categories;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await CategoryList().OrderBy(c => c.Name).ToListAsync());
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

            if (!await _categories.TrySaveAsync(new ServiceCategory(), model.Name))
            {
                ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
                return View(model);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit([FromRoute] int id)
        {
            var category = await _context.ServiceCategories.FindAsync(id);
            if (category == null)
                return NotFound();

            return View(new ServiceCategoryFormViewModel { Name = category.Name });
        }

        [HttpPost]
        public async Task<IActionResult> Edit([FromRoute] int id, ServiceCategoryFormViewModel model)
        {
            var category = await _context.ServiceCategories.FindAsync(id);
            if (category == null)
                return NotFound();

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                if (!await _categories.TrySaveAsync(category, model.Name))
                {
                    ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
                    return View(model);
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                return NotFound();
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete([FromRoute] int id)
        {
            var category = await CategoryList().SingleOrDefaultAsync(c => c.Id == id);
            if (category == null)
                return NotFound();

            return View(category);
        }

        [HttpPost, ActionName(nameof(Delete))]
        public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
        {
            var category = await _context.ServiceCategories.FindAsync(id);
            if (category == null)
                return NotFound();

            try
            {
                if (await _categories.TryDeleteAsync(category))
                    return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException)
            {
                return NotFound();
            }

            var model = await CategoryList().SingleOrDefaultAsync(c => c.Id == id);
            if (model == null)
                return NotFound();

            ModelState.AddModelError(string.Empty, "This category is used by service records and cannot be deleted.");
            Response.StatusCode = StatusCodes.Status409Conflict;
            return View(nameof(Delete), model);
        }

        private IQueryable<ServiceCategoryListItemViewModel> CategoryList()
        {
            return _context.ServiceCategories.Select(c => new ServiceCategoryListItemViewModel
            {
                Id = c.Id,
                Name = c.Name,
                RecordCount = _context.ServiceRecords.Count(r => r.ServiceCategoryId == c.Id)
            });
        }
    }
}
