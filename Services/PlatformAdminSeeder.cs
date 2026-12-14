using EnterpriseERP.API.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Services;

public static class PlatformAdminSeeder
{
    public static async Task SeedFromEnvironmentAsync(
        AppDbContext context,
        ITenantContext tenantContext,
        IPasswordHasher<AppUser> passwordHasher,
        CancellationToken cancellationToken = default)
    {
        var email = Environment.GetEnvironmentVariable("SAAS_SUPERADMIN_EMAIL")?.Trim().ToLowerInvariant();
        var password = Environment.GetEnvironmentVariable("SAAS_SUPERADMIN_PASSWORD");
        var username = Environment.GetEnvironmentVariable("SAAS_SUPERADMIN_USERNAME")?.Trim();
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password) && string.IsNullOrWhiteSpace(username))
            return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(username) || password.Length < 16)
            throw new InvalidOperationException(
                "Set SAAS_SUPERADMIN_EMAIL, SAAS_SUPERADMIN_USERNAME, and a 16-character SAAS_SUPERADMIN_PASSWORD together.");

        tenantContext.SetTenantId(2);
        var exists = await context.AppUsers.IgnoreQueryFilters().AnyAsync(
            user => user.TenantId == 2 && (user.Email == email || user.Username == username),
            cancellationToken);
        if (exists)
            return;

        var user = new AppUser
        {
            Username = username,
            Email = email,
            FullName = "Platform Super Administrator",
            Role = ErpRoles.PlatformSuperAdmin,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        context.AppUsers.Add(user);
        await context.SaveChangesAsync(cancellationToken);
    }
}
