using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Areas.Admin.ViewModels;
using MotoMaintenanceTracker.Data;

namespace MotoMaintenanceTracker.Services
{
    public class AdminDashboardService : IAdminDashboardService
    {
        private readonly ApplicationDbContext _context;

        public AdminDashboardService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<DashboardViewModel> GetAsync()
        {
            return new DashboardViewModel
            {
                Accounts = await _context.Users.CountAsync(),
                ActiveMotorcycles = await _context.Motorcycles.CountAsync(m => !m.IsDeleted),
                ServiceRecords = await _context.ServiceRecords.CountAsync(),
                OpenMaintenanceTasks = await _context.MaintenanceTasks
                    .CountAsync(t => !t.IsCompleted && (t.MotorcycleId == null || !t.Motorcycle!.IsDeleted))
            };
        }
    }
}
