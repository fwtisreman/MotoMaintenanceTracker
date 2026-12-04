using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.Data;
using MotoMaintenanceTracker.Models;

namespace MotoMaintenanceTracker.Services
{
    public class AdministratorBootstrap
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _users;
        private readonly RoleManager<IdentityRole> _roles;

        public AdministratorBootstrap(ApplicationDbContext context, UserManager<IdentityUser> users,
            RoleManager<IdentityRole> roles)
        {
            _context = context;
            _users = users;
            _roles = roles;
        }

        public async Task<IdentityResult> ProvisionAsync(string userId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (!await _roles.RoleExistsAsync(ApplicationRoles.Administrator))
            {
                return Reject("AdministratorRoleMissing", "Apply the approved Identity schema and role seeds first.");
            }

            var user = await _users.FindByIdAsync(userId);
            if (user == null)
                return Reject("AccountNotFound", "The specified account does not exist.");

            if (await _users.IsInRoleAsync(user, ApplicationRoles.Administrator))
                return IdentityResult.Success;

            if (!await _users.IsInRoleAsync(user, ApplicationRoles.User))
                return Reject("AccountNotEligible", "The specified account must be a registered User.");

            var administrators = await _users.GetUsersInRoleAsync(ApplicationRoles.Administrator);
            if (administrators.Count != 0)
                return Reject("AdministratorExists", "An administrator already exists.");

            var result = await _users.AddToRoleAsync(user, ApplicationRoles.Administrator);
            if (!result.Succeeded)
                return result;

            await transaction.CommitAsync();
            return IdentityResult.Success;
        }

        private static IdentityResult Reject(string code, string description)
        {
            return IdentityResult.Failed(new IdentityError { Code = code, Description = description });
        }
    }
}
