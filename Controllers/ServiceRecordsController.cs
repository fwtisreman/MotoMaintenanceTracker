using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Controllers
{
    [Authorize(Policy = ApplicationRoles.MemberPolicy)]
    public class ServiceRecordsController : Controller
    {
        private readonly ApplicationDbContext _context;

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public ServiceRecordsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var records = await _context.ServiceRecordsFor(UserId)
                .Include(s => s.Motorcycle)
                .Include(s => s.ServiceCategory)
                .ToListAsync();

            return View(records);
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var record = await _context.ServiceRecordsFor(UserId)
                .Include(s => s.Motorcycle)
                .Include(s => s.ServiceCategory)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (record == null)
            {
                return NotFound();
            }

            return View(record);
        }

        public async Task<IActionResult> Create()
        {
            await LoadFormOptionsAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("MotorcycleId,ServiceCategoryId,ServiceType,ServiceDate,Mileage,Cost,Notes")] ServiceRecord serviceRecord)
        {
            await ValidateRecordAsync(serviceRecord);

            if (!ModelState.IsValid)
            {
                await LoadFormOptionsAsync(serviceRecord);
                return View(serviceRecord);
            }

            _context.ServiceRecords.Add(serviceRecord);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var record = await _context.ServiceRecordsFor(UserId).FirstOrDefaultAsync(s => s.Id == id);
            if (record == null)
            {
                return NotFound();
            }

            await LoadFormOptionsAsync(record);
            return View(record);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([FromRoute] int id,
            [Bind("Id,MotorcycleId,ServiceCategoryId,ServiceType,ServiceDate,Mileage,Cost,Notes")] ServiceRecord serviceRecord)
        {
            if (id != serviceRecord.Id)
            {
                return NotFound();
            }

            var existing = await _context.ServiceRecordsFor(UserId).FirstOrDefaultAsync(s => s.Id == id);
            if (existing == null)
            {
                return NotFound();
            }

            await ValidateRecordAsync(serviceRecord);

            if (!ModelState.IsValid)
            {
                await LoadFormOptionsAsync(serviceRecord);
                return View(serviceRecord);
            }

            // Copy the edited values onto the record loaded from the database
            existing.MotorcycleId = serviceRecord.MotorcycleId;
            existing.ServiceCategoryId = serviceRecord.ServiceCategoryId;
            existing.ServiceType = serviceRecord.ServiceType;
            existing.ServiceDate = serviceRecord.ServiceDate;
            existing.Mileage = serviceRecord.Mileage;
            existing.Cost = serviceRecord.Cost;
            existing.Notes = serviceRecord.Notes;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var record = await _context.ServiceRecordsFor(UserId)
                .Include(s => s.Motorcycle)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (record == null)
            {
                return NotFound();
            }

            return View(record);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
        {
            var record = await _context.ServiceRecordsFor(UserId).FirstOrDefaultAsync(s => s.Id == id);

            if (record == null)
            {
                return NotFound();
            }

            _context.ServiceRecords.Remove(record);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        private async Task LoadFormOptionsAsync(ServiceRecord? record = null)
        {
            var motorcycles = await _context.MotorcyclesFor(UserId)
                .Where(m => !m.IsDeleted)
                .Select(m => new { m.Id, Name = m.Brand + " " + m.Model })
                .ToListAsync();

            var categories = await _context.ServiceCategories.AsNoTracking().OrderBy(c => c.Name).ToListAsync();

            ViewData["MotorcycleId"] = new SelectList(motorcycles, "Id", "Name", record?.MotorcycleId);
            ViewData["ServiceCategoryId"] = new SelectList(categories, "Id", "Name", record?.ServiceCategoryId);
        }

        // Checks the rules that data annotations can't express
        private async Task ValidateRecordAsync(ServiceRecord record)
        {
            if (record.ServiceDate.Date > DateTime.Today)
            {
                ModelState.AddModelError(nameof(record.ServiceDate),
                    "Service date cannot be in the future.");
            }

            var motorcycleExists = await _context.MotorcyclesFor(UserId)
                .AnyAsync(m => m.Id == record.MotorcycleId && !m.IsDeleted);

            if (!motorcycleExists)
            {
                ModelState.AddModelError(nameof(record.MotorcycleId),
                    "Please select a valid motorcycle.");
            }

            if (record.ServiceCategoryId is int categoryId &&
                !await _context.ServiceCategories.AnyAsync(c => c.Id == categoryId))
            {
                ModelState.AddModelError(nameof(record.ServiceCategoryId), "Please select a valid service category.");
            }
        }
    }
}
