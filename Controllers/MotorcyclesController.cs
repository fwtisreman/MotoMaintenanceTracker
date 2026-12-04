using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Controllers
{
    [Authorize(Policy = ApplicationRoles.MemberPolicy)]
    public class MotorcyclesController : Controller
    {
        private readonly ApplicationDbContext _context;

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public MotorcyclesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Shows all motorcycles that are not deleted
        public async Task<IActionResult> Index()
        {
            var motorcycles = await _context.MotorcyclesFor(UserId)
                .Where(m => !m.IsDeleted)
                .ToListAsync();

            return View(motorcycles);
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var motorcycle = await GetActiveMotorcycle(id.Value);
            if (motorcycle == null)
            {
                return NotFound();
            }

            return View(motorcycle);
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
            {
                return View(motorcycle);
            }

            motorcycle.OwnerId = UserId;
            _context.Motorcycles.Add(motorcycle);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var motorcycle = await GetActiveMotorcycle(id.Value);
            if (motorcycle == null)
            {
                return NotFound();
            }

            return View(motorcycle);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([FromRoute] int id, [Bind("Id,Brand,Model,Year,Mileage")] Motorcycle motorcycle)
        {
            if (id != motorcycle.Id)
            {
                return NotFound();
            }

            var existing = await GetActiveMotorcycle(id);
            if (existing == null)
            {
                return NotFound();
            }

            if (motorcycle.Mileage < existing.Mileage)
            {
                ModelState.AddModelError(nameof(motorcycle.Mileage), "Mileage cannot decrease.");
            }

            if (!ModelState.IsValid)
            {
                return View(motorcycle);
            }

            // Copy only the fields the user can change
            existing.Brand = motorcycle.Brand;
            existing.Model = motorcycle.Model;
            existing.Year = motorcycle.Year;
            existing.Mileage = motorcycle.Mileage;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict("The motorcycle changed while you were editing it. Reload the page and try again.");
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> UpdateMileage([FromRoute] int id,
            [FromForm, Required, Range(0, 1000000)] int? mileage)
        {
            var motorcycle = await GetActiveMotorcycle(id);
            if (motorcycle == null)
            {
                return NotFound();
            }

            if (mileage < motorcycle.Mileage)
            {
                ModelState.AddModelError(nameof(mileage), "Mileage cannot decrease.");
            }

            if (!ModelState.IsValid || mileage == null)
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return View(nameof(Details), motorcycle);
            }

            motorcycle.Mileage = mileage.Value;
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict("The motorcycle changed while you were editing it. Reload the page and try again.");
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var motorcycle = await GetActiveMotorcycle(id.Value);
            if (motorcycle == null)
            {
                return NotFound();
            }

            return View(motorcycle);
        }

        // Soft delete: the row stays in the database but is hidden
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
        {
            var motorcycle = await GetActiveMotorcycle(id);
            if (motorcycle == null)
            {
                return NotFound();
            }

            motorcycle.IsDeleted = true;
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict("The motorcycle changed while you were editing it. Reload the page and try again.");
            }

            return RedirectToAction(nameof(Index));
        }

        // Finds a motorcycle by id, but only if it is not deleted
        private async Task<Motorcycle?> GetActiveMotorcycle(int id)
        {
            return await _context.MotorcyclesFor(UserId)
                .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted);
        }
    }
}