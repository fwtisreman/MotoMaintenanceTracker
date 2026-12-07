using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Data.Seeding;
using MotoMaintenanceTracker.Models;
using MotoMaintenanceTracker.Services;

namespace MotoMaintenanceTracker
{
    public class Program
    {
        public static async Task<int> Main(string[] args)
        {
            const string provisionCommand = "--provision-first-admin";
            var provisionAdmin = args.FirstOrDefault() == provisionCommand;
            if (provisionAdmin && (args.Length != 2 || string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith('-')))
            {
                Console.Error.WriteLine("Usage: --provision-first-admin <identity-user-id>");
                return 1;
            }

            var builder = WebApplication.CreateBuilder(provisionAdmin ? [] : args);
            if (provisionAdmin && string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")))
            {
                Console.Error.WriteLine("Set ConnectionStrings__DefaultConnection explicitly for the target database.");
                return 1;
            }
            builder.Services.AddDbContext<ApplicationDbContext>(options =>
            {
                var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrWhiteSpace(connectionString))
                    throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection for the intended database.");

                options.UseSqlServer(connectionString);
            });
            builder.Services.AddScoped<IMotorcycleService, MotorcycleService>();
            builder.Services.AddScoped<IServiceRecordService, ServiceRecordService>();
            builder.Services.AddScoped<IMaintenanceTaskService, MaintenanceTaskService>();
            builder.Services.AddScoped<IMessageService, MessageService>();
            builder.Services.AddScoped<IReminderService, ReminderService>();
            builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
            builder.Services.AddScoped<IServiceCategoryService, ServiceCategoryService>();
            builder.Services.AddScoped<AdministratorBootstrap>();
            builder.Services.AddScoped<DemoDataSeeder>();

            // Add services to the container.
            builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
            })
                .AddEntityFrameworkStores<ApplicationDbContext>();

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Account/AccessDenied";
            });
            builder.Services.AddAuthorization(options =>
            {
                options.AddPolicy(ApplicationRoles.MemberPolicy, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireRole(ApplicationRoles.User, ApplicationRoles.Administrator)
                    .RequireClaim(ClaimTypes.NameIdentifier));
            });
            builder.Services.AddControllersWithViews(options =>
                options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

            await using var app = builder.Build();
            if (provisionAdmin)
            {
                await using var scope = app.Services.CreateAsyncScope();
                var bootstrap = scope.ServiceProvider.GetRequiredService<AdministratorBootstrap>();
                var result = await bootstrap.ProvisionAsync(args[1]);
                foreach (var error in result.Errors)
                {
                    Console.Error.WriteLine(error.Description);
                }

                if (result.Succeeded)
                    Console.WriteLine("The selected account has the Administrator role.");

                return result.Succeeded ? 0 : 1;
            }

            if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("DemoData:SeedOnStartup"))
            {
                await PrepareDatabaseAsync(app.Services);
            }

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error", createScopeForErrors: true);
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");
            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();
            app.MapAreaControllerRoute(
                name: "admin",
                areaName: "Admin",
                pattern: "Admin/{controller=Dashboard}/{action=Index}/{id?}")
                .WithStaticAssets();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            await app.RunAsync();
            return 0;
        }

        // Applies pending migrations and adds the demo accounts and sample garage.
        // Only runs against SQL Server, so test hosts using SQLite are left alone.
        private static async Task PrepareDatabaseAsync(IServiceProvider services)
        {
            await using var scope = services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (!context.Database.IsSqlServer())
                return;

            await context.Database.MigrateAsync();
            await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
        }
    }
}
