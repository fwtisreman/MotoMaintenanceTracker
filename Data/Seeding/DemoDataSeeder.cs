using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Data.Seeding
{
    public class DemoDataSeeder
    {
        public const string AdminEmail = "admin@mototracker.local";
        public const string RiderEmail = "rider@mototracker.local";
        public const string DemoPassword = "Demo123!";

        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _users;

        public DemoDataSeeder(ApplicationDbContext context, UserManager<IdentityUser> users)
        {
            _context = context;
            _users = users;
        }

        public async Task SeedAsync()
        {
            await EnsureAccountAsync(AdminEmail, ApplicationRoles.User, ApplicationRoles.Administrator);
            var rider = await EnsureAccountAsync(RiderEmail, ApplicationRoles.User);

            if (await _context.Motorcycles.AnyAsync(m => m.OwnerId == rider.Id))
                return;

            await SeedRiderGarageAsync(rider.Id);
        }

        // Roles are only given to accounts the seeder creates itself. An account that
        // already exists with the same email is left exactly as it is.
        private async Task<IdentityUser> EnsureAccountAsync(string email, params string[] roles)
        {
            var existing = await _users.FindByEmailAsync(email);
            if (existing != null)
                return existing;

            var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };

            // Create the account and its roles together, so a failure leaves no half-made account.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            ThrowIfFailed(await _users.CreateAsync(user, DemoPassword), email);
            foreach (var role in roles)
            {
                ThrowIfFailed(await _users.AddToRoleAsync(user, role), email);
            }

            await transaction.CommitAsync();
            return user;
        }

        private async Task SeedRiderGarageAsync(string riderId)
        {
            var today = DateTime.Today;

            var duke = new Motorcycle { OwnerId = riderId, Brand = "KTM", Model = "790 Duke", Year = 2023, Mileage = 14200 };
            var africaTwin = new Motorcycle { OwnerId = riderId, Brand = "Honda", Model = "Africa Twin", Year = 2021, Mileage = 38650 };
            var tracer = new Motorcycle { OwnerId = riderId, Brand = "Yamaha", Model = "Tracer 9", Year = 2022, Mileage = 21900 };
            _context.Motorcycles.AddRange(duke, africaTwin, tracer);

            _context.ServiceRecords.AddRange(
                Record(duke, 1, "Oil and filter change", today.AddMonths(-7), 7500, 95m, "Motorex 10W-50, new OEM filter."),
                Record(duke, 2, "Front brake pads", today.AddMonths(-2), 13100, 120m, "Sintered pads fitted, fluid topped up."),
                Record(africaTwin, 1, "Major service", today.AddMonths(-10), 30000, 340m, "Valve clearance check, spark plugs, air filter."),
                Record(africaTwin, 3, "New tyres", today.AddMonths(-4), 35200, 280m, "Michelin Anakee Adventure front and rear."),
                Record(africaTwin, 4, "Chain and sprockets", today.AddMonths(-1), 38100, 210m, null),
                Record(tracer, 1, "First service", today.AddMonths(-14), 1000, 150m, "Dealer first service."),
                Record(tracer, 5, "Battery replacement", today.AddMonths(-3), 20500, 85m, "Lithium battery."));

            _context.MaintenanceTasks.AddRange(
                PlannedTask(duke, "Oil change", "Due every 7,500 km.", today.AddDays(6), 15000),
                PlannedTask(africaTwin, "Brake fluid flush", "Two-year interval.", today.AddDays(1), null),
                PlannedTask(tracer, "Chain clean and lube", null, null, 22500),
                PlannedTask(null, "Renew insurance", "Covers all motorcycles.", today.AddDays(30), null),
                new MaintenanceTask
                {
                    OwnerId = riderId, Motorcycle = africaTwin, Title = "Replace air filter",
                    DueMileage = 36000, IsCompleted = true
                });

            _context.Messages.Add(new Message
            {
                OwnerId = riderId,
                Title = "Welcome to MotoMaintenanceTracker",
                Content = "Your demo garage has three motorcycles. Select Check for reminders to see upcoming work.",
                CreatedAt = DateTime.Now
            });

            await _context.SaveChangesAsync();

            MaintenanceTask PlannedTask(Motorcycle? motorcycle, string title, string? description, DateTime? dueDate, int? dueMileage) =>
                new()
                {
                    OwnerId = riderId, Motorcycle = motorcycle, Title = title, Description = description,
                    DueDate = dueDate, DueMileage = dueMileage
                };
        }

        private static ServiceRecord Record(Motorcycle motorcycle, int categoryId, string serviceType, DateTime date,
            int mileage, decimal cost, string? notes) =>
            new()
            {
                Motorcycle = motorcycle, ServiceCategoryId = categoryId, ServiceType = serviceType,
                ServiceDate = date, Mileage = mileage, Cost = cost, Notes = notes
            };

        private static void ThrowIfFailed(IdentityResult result, string email)
        {
            if (!result.Succeeded)
            {
                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Could not seed the demo account {email}: {errors}");
            }
        }
    }
}
