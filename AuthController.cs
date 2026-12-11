using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IPasswordHasher<AppUser> _passwordHasher;
        private readonly AuthTokenService _tokenService;
        private readonly ILogger<AuthController> _logger;
        private readonly ITenantContext _tenantContext;

        public AuthController(
            AppDbContext context,
            IPasswordHasher<AppUser> passwordHasher,
            AuthTokenService tokenService,
            ILogger<AuthController> logger,
            ITenantContext tenantContext)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _logger = logger;
            _tenantContext = tenantContext;
        }

        // POST: api/auth/login
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { message = "Username and password are required." });
            }

            var normalizedLogin = request.Username.Trim().ToLowerInvariant();
            int? requestedTenantId = null;
            if (!string.IsNullOrWhiteSpace(request.TenantSlug))
            {
                var tenantSlug = request.TenantSlug.Trim().ToLowerInvariant();
                var slugTenant = await _context.Tenants
                    .AsNoTracking()
                    .Where(tenant => tenant.Slug.ToLower() == tenantSlug)
                    .Select(tenant => new { tenant.TenantId, tenant.Status })
                    .FirstOrDefaultAsync();
                if (slugTenant == null)
                    return Unauthorized(new { message = "Workspace not found or inactive." });
                if (slugTenant.Status is "Suspended" or "Disabled")
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        code = "TENANT_SUSPENDED",
                        message = "This workspace is suspended. Contact the platform administrator."
                    });
                }
                requestedTenantId = slugTenant.TenantId;
            }

            var userQuery = _context.AppUsers
                .IgnoreQueryFilters()
                .Where(u =>
                    u.Username.ToLower() == normalizedLogin ||
                    (u.Email != null && u.Email.ToLower() == normalizedLogin));
            if (requestedTenantId.HasValue)
                userQuery = userQuery.Where(user => user.TenantId == requestedTenantId.Value);

            var matchingUsers = await userQuery.Take(2).ToListAsync();
            if (matchingUsers.Count > 1)
                return BadRequest(new { code = "WORKSPACE_REQUIRED", message = "Enter your workspace slug to sign in." });
            var user = matchingUsers.SingleOrDefault();

            if (user == null)
            {
                return Unauthorized(new { message = "Invalid username or password." });
            }

            _tenantContext.SetTenantId(user.TenantId);

            if (!user.IsActive)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "This account is disabled. Contact your system administrator." });
            }

            PasswordVerificationResult verifyResult;
            try
            {
                verifyResult = string.IsNullOrWhiteSpace(user.PasswordHash)
                    ? PasswordVerificationResult.Failed
                    : _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            }
            catch (FormatException ex)
            {
                _logger.LogError(ex, "Invalid password hash for user {UserId}", user.Id);
                return Unauthorized(new { message = "Invalid username or password." });
            }

            if (verifyResult == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new { message = "Invalid username or password." });
            }

            var loginTenant = await _context.Tenants.AsNoTracking()
                .Where(tenant => tenant.TenantId == user.TenantId)
                .Select(tenant => new { tenant.Status, tenant.TrialEndsAt })
                .FirstOrDefaultAsync();
            if (loginTenant == null || loginTenant.Status is "Suspended" or "Disabled")
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    code = "TENANT_SUSPENDED",
                    message = "This workspace is suspended. Contact the platform administrator."
                });
            }
            if (loginTenant.Status == "Trial" && loginTenant.TrialEndsAt.HasValue && loginTenant.TrialEndsAt.Value <= DateTime.UtcNow)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    code = "TRIAL_EXPIRED",
                    message = "This workspace trial has expired. An administrator can choose a subscription plan to continue."
                });
            }

            if (verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
                await _context.SaveChangesAsync();
            }

            var (token, expiresAt) = _tokenService.CreateToken(user);
            var tenant = await _context.Tenants
                .AsNoTracking()
                .Include(item => item.SubscriptionPlan)
                .FirstOrDefaultAsync(item => item.TenantId == user.TenantId);

            await AuditHelper.LogAsync(
                _context,
                "LOGIN",
                "AppUser",
                user.Id.ToString(),
                $"Successful sign-in for {user.Username} ({user.Role})",
                user.FullName
            );

            return Ok(new
            {
                token,
                expiresAt,
                role = user.Role,
                tenant = tenant == null ? null : new
                {
                    id = tenant.TenantId,
                    name = tenant.Name,
                    slug = tenant.Slug,
                    currencyCode = tenant.CurrencyCode,
                    status = tenant.Status,
                    plan = tenant.SubscriptionPlan == null ? null : tenant.SubscriptionPlan.Name
                },
                user = new
                {
                    id = user.Id,
                    username = user.Username,
                    email = user.Email,
                    fullName = user.FullName,
                    role = user.Role,
                    isActive = user.IsActive,
                    createdAt = user.CreatedAt
                }
            });
        }

        // GET: api/auth/me
        [HttpGet("me")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.Warehouse, ErpRoles.User, ErpRoles.PlatformSuperAdmin)]
        public async Task<IActionResult> GetCurrentProfile()
        {
            var userId = ErpRoles.ResolveUserId(HttpContext);
            if (!userId.HasValue)
            {
                return Unauthorized(new { code = "AUTH_REQUIRED", message = "Your session is invalid. Please sign in again." });
            }

            var user = await _context.AppUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value);
            if (user == null || !user.IsActive)
            {
                return Unauthorized(new { code = "ACCOUNT_INACTIVE", message = "This account does not exist or is disabled." });
            }

            return Ok(new
            {
                authenticated = true,
                user = new
                {
                    id = user.Id,
                    username = user.Username,
                    email = user.Email,
                    fullName = user.FullName,
                    role = user.Role,
                    isActive = user.IsActive,
                    createdAt = user.CreatedAt
                },
                tenant = await _context.Tenants.AsNoTracking()
                    .Where(tenant => tenant.TenantId == user.TenantId)
                    .Select(tenant => new
                    {
                        id = tenant.TenantId,
                        name = tenant.Name,
                        slug = tenant.Slug,
                        currencyCode = tenant.CurrencyCode,
                        status = tenant.Status,
                        plan = tenant.SubscriptionPlan == null ? null : tenant.SubscriptionPlan.Name
                    })
                    .FirstOrDefaultAsync()
            });
        }

        // GET: api/auth/salesmen - Active users available for Salesman attribution in POS/Invoices
        [HttpGet("salesmen")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.Warehouse, ErpRoles.User)]
        public async Task<IActionResult> GetActiveSalesmen()
        {
            var users = await _context.AppUsers
                .AsNoTracking()
                .Where(u => u.IsActive)
                .OrderBy(u => u.FullName)
                .Select(u => new
                {
                    id = u.Id,
                    username = u.Username,
                    fullName = u.FullName,
                    role = u.Role
                })
                .ToListAsync();

            return Ok(users);
        }
    }

    public sealed class LoginRequestDto
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? TenantSlug { get; set; }
    }
}
