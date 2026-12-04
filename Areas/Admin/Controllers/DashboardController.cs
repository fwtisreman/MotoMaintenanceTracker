using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Areas.Admin.ViewModels;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = ApplicationRoles.Administrator)]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var model = new DashboardViewModel
            {
                Accounts = await _context.Users.CountAsync(),
                ActiveMotorcycles = await _context.Motorcycles.CountAsync(m => !m.IsDeleted),
                ServiceRecords = await _context.ServiceRecords.CountAsync(),
                OpenMaintenanceTasks = await _context.MaintenanceTasks
                    .CountAsync(t => !t.IsCompleted && (t.MotorcycleId == null || !t.Motorcycle!.IsDeleted))
            };

            return View(model);
        }
    }
}
