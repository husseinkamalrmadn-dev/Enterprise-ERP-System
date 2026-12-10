using System.ComponentModel.DataAnnotations;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;

namespace EnterpriseERP.API.Controllers;

[ApiController]
[Route("api/saas")]
public sealed class SaasController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;
    private readonly IPasswordHasher<AppUser> _passwordHasher;

    public SaasController(AppDbContext context, ITenantContext tenantContext, IPasswordHasher<AppUser> passwordHasher)
    {
        _context = context;
        _tenantContext = tenantContext;
        _passwordHasher = passwordHasher;
    }

    [HttpGet("plans")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPlans(CancellationToken cancellationToken)
    {
        var plans = await _context.SubscriptionPlans.AsNoTracking()
            .Where(plan => plan.IsActive)
            .OrderBy(plan => plan.SubscriptionPlanId)
            .Select(plan => new
            {
                plan.Code,
                plan.Name,
                plan.MaxUsers,
                plan.MaxBranches,
                plan.MaxWarehouses,
                plan.MaxImportRows,
                plan.IncludesForecasting,
                plan.IncludesAdvancedAnalytics,
                plan.IncludesAuditLogs
            })
            .ToListAsync(cancellationToken);

        return Ok(plans);
    }

    [HttpPost("register-tenant")]
    [AllowAnonymous]
    [EnableRateLimiting("tenant-registration")]
    public async Task<IActionResult> RegisterTenant([FromBody] RegisterTenantRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var name = request.CompanyName.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var slug = NormalizeSlug(string.IsNullOrWhiteSpace(request.WorkspaceSlug) ? name : request.WorkspaceSlug);
        if (slug.Length == 0 && string.IsNullOrWhiteSpace(request.WorkspaceSlug))
            slug = $"workspace-{Guid.NewGuid():N}"[..18];
        if (slug.Length is < 3 or > 80 || !slug.All(character => char.IsAsciiLetterOrDigit(character) || character == '-'))
            return BadRequest(new { code = "INVALID_WORKSPACE_SLUG", message = "Workspace slug must be 3–80 letters, numbers, or hyphens." });

        if (await _context.Tenants.AnyAsync(tenant => tenant.Slug == slug, cancellationToken))
            return Conflict(new { code = "WORKSPACE_EXISTS", message = "That workspace address is already in use." });

        var plan = await _context.SubscriptionPlans.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Code == "FREE" && item.IsActive, cancellationToken);
        if (plan == null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Self-service registration is temporarily unavailable." });

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenant = new Tenant
            {
                Name = name,
                Slug = slug,
                CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
                Status = "Trial",
                SubscriptionPlanId = plan.SubscriptionPlanId,
                CreatedAt = DateTime.UtcNow,
                TrialEndsAt = DateTime.UtcNow.AddDays(14)
            };
            _context.Tenants.Add(tenant);
            await _context.SaveChangesAsync(cancellationToken);

            _tenantContext.SetTenantId(tenant.TenantId);
            var user = new AppUser
            {
                Username = string.IsNullOrWhiteSpace(request.Username) ? email : request.Username.Trim(),
                Email = email,
                FullName = request.FullName.Trim(),
                Role = ErpRoles.Admin,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
            _context.AppUsers.Add(user);
            _context.SystemSettings.Add(new SystemSetting
            {
                CompanyName = tenant.Name,
                CurrencySymbol = CurrencySymbolFor(tenant.CurrencyCode)
            });
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Created("/api/saas/me", new
            {
                tenantId = tenant.TenantId,
                tenant.Name,
                tenant.Slug,
                tenant.CurrencyCode,
                plan = plan.Name,
                trialEndsAt = tenant.TrialEndsAt,
                signInRequired = true
            });
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    [HttpGet("me")]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.Warehouse, ErpRoles.User)]
    public async Task<IActionResult> GetCurrentTenant(CancellationToken cancellationToken)
    {
        var tenantId = _tenantContext.TenantId;
        if (!tenantId.HasValue)
            return Unauthorized(new { code = "TENANT_REQUIRED", message = "The session is missing its workspace." });

        var tenant = await _context.Tenants.AsNoTracking()
            .Include(item => item.SubscriptionPlan)
            .FirstOrDefaultAsync(item => item.TenantId == tenantId.Value, cancellationToken);
        if (tenant == null)
            return NotFound(new { message = "Workspace not found." });

        var usage = new
        {
            users = await _context.AppUsers.CountAsync(cancellationToken),
            branches = await _context.Branches.CountAsync(cancellationToken),
            warehouses = await _context.Warehouses.CountAsync(cancellationToken)
        };

        return Ok(new
        {
            tenant.TenantId,
            tenant.Name,
            tenant.Slug,
            tenant.CurrencyCode,
            tenant.Status,
            tenant.CreatedAt,
            tenant.TrialEndsAt,
            plan = tenant.SubscriptionPlan == null ? null : new
            {
                tenant.SubscriptionPlan.Code,
                tenant.SubscriptionPlan.Name,
                tenant.SubscriptionPlan.MaxUsers,
                tenant.SubscriptionPlan.MaxBranches,
                tenant.SubscriptionPlan.MaxWarehouses,
                tenant.SubscriptionPlan.MaxImportRows,
                tenant.SubscriptionPlan.IncludesForecasting,
                tenant.SubscriptionPlan.IncludesAdvancedAnalytics,
                tenant.SubscriptionPlan.IncludesAuditLogs
            },
            usage
        });
    }

    [HttpPost("subscription")]
    [RequireRole(ErpRoles.Admin)]
    public async Task<IActionResult> ChangePlan([FromBody] ChangePlanRequest request, CancellationToken cancellationToken)
    {
        var planCode = request.PlanCode.Trim().ToUpperInvariant();
        var plan = await _context.SubscriptionPlans
            .FirstOrDefaultAsync(item => item.Code == planCode && item.IsActive, cancellationToken);
        if (plan == null)
            return BadRequest(new { message = "The selected plan is unavailable." });

        var tenant = await _context.Tenants.FirstOrDefaultAsync(
            item => item.TenantId == _tenantContext.TenantId,
            cancellationToken);
        if (tenant == null)
            return NotFound(new { message = "Workspace not found." });

        var currentUsage = new
        {
            users = await _context.AppUsers.CountAsync(cancellationToken),
            branches = await _context.Branches.CountAsync(cancellationToken),
            warehouses = await _context.Warehouses.CountAsync(cancellationToken)
        };
        if (currentUsage.users > plan.MaxUsers ||
            currentUsage.branches > plan.MaxBranches ||
            currentUsage.warehouses > plan.MaxWarehouses)
        {
            return Conflict(new
            {
                code = "PLAN_QUOTA_TOO_LOW",
                message = "The selected plan quotas are below current workspace usage. Remove records or select a higher plan.",
                usage = currentUsage
            });
        }

        tenant.SubscriptionPlanId = plan.SubscriptionPlanId;
        tenant.Status = "Active";
        tenant.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new { tenant.Status, plan = plan.Name, message = "Plan updated. Payment processing is not configured." });
    }

    [HttpGet("platform/tenants")]
    [RequireRole(ErpRoles.PlatformSuperAdmin)]
    public async Task<IActionResult> GetTenants(CancellationToken cancellationToken)
    {
        var tenantRows = await _context.Tenants.AsNoTracking()
            .Include(tenant => tenant.SubscriptionPlan)
            .OrderByDescending(tenant => tenant.CreatedAt)
            .Select(tenant => new
            {
                tenant.TenantId,
                tenant.Name,
                tenant.Slug,
                tenant.CurrencyCode,
                tenant.Status,
                tenant.CreatedAt,
                plan = tenant.SubscriptionPlan == null ? null : tenant.SubscriptionPlan.Name
            })
            .ToListAsync(cancellationToken);

        var userCounts = await _context.AppUsers.IgnoreQueryFilters().AsNoTracking()
            .GroupBy(user => user.TenantId)
            .Select(group => new { TenantId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.TenantId, row => row.Count, cancellationToken);

        return Ok(tenantRows.Select(tenant => new
        {
            tenant.TenantId,
            tenant.Name,
            tenant.Slug,
            tenant.CurrencyCode,
            tenant.Status,
            tenant.CreatedAt,
            tenant.plan,
            users = userCounts.GetValueOrDefault(tenant.TenantId)
        }));
    }

    [HttpPut("platform/tenants/{tenantId:int}/status")]
    [RequireRole(ErpRoles.PlatformSuperAdmin)]
    public async Task<IActionResult> SetTenantStatus(int tenantId, [FromBody] SetTenantStatusRequest request, CancellationToken cancellationToken)
    {
        var status = request.Status.Trim();
        if (status is not ("Active" or "Suspended"))
            return BadRequest(new { message = "Status must be Active or Suspended." });
        var tenant = await _context.Tenants.FirstOrDefaultAsync(item => item.TenantId == tenantId, cancellationToken);
        if (tenant == null)
            return NotFound(new { message = "Workspace not found." });
        if (tenant.Slug == "platform" && status == "Suspended")
            return BadRequest(new { message = "The platform tenant cannot be suspended." });

        tenant.Status = status;
        tenant.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { tenant.TenantId, tenant.Status });
    }

    private static string NormalizeSlug(string value)
    {
        var slug = new string(value.Trim().ToLowerInvariant()
            .Select(character => char.IsAsciiLetterOrDigit(character) ? character : '-')
            .ToArray());
        return string.Join('-', slug.Split('-', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string CurrencySymbolFor(string code) => code switch
    {
        "KWD" => "د.ك",
        "SAR" => "ر.س",
        "EGP" => "ج.م",
        _ => code
    };
}

public sealed class RegisterTenantRequest
{
    [Required, StringLength(160, MinimumLength = 2)]
    public string CompanyName { get; set; } = string.Empty;

    [StringLength(80, MinimumLength = 3)]
    public string? WorkspaceSlug { get; set; }

    [Required, EmailAddress, StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Username { get; set; }

    [Required, StringLength(200, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required, StringLength(128, MinimumLength = 12)]
    public string Password { get; set; } = string.Empty;

    [Required, RegularExpression("^[A-Za-z]{3}$")]
    public string CurrencyCode { get; set; } = "KWD";
}

public sealed class ChangePlanRequest
{
    [Required, StringLength(30)]
    public string PlanCode { get; set; } = string.Empty;
}

public sealed class SetTenantStatusRequest
{
    [Required, StringLength(30)]
    public string Status { get; set; } = string.Empty;
}
