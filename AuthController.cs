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

        public AuthController(
            AppDbContext context,
            IPasswordHasher<AppUser> passwordHasher,
            AuthTokenService tokenService,
            ILogger<AuthController> logger)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _logger = logger;
        }

        // POST: api/auth/login
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { message = "اسم المستخدم وكلمة المرور مطلوبان." });
            }

            var normalizedLogin = request.Username.Trim().ToLowerInvariant();
            var user = await _context.AppUsers
                .FirstOrDefaultAsync(u =>
                    u.Username.ToLower() == normalizedLogin ||
                    (u.Email != null && u.Email.ToLower() == normalizedLogin));

            if (user == null)
            {
                return Unauthorized(new { message = "بيانات الدخول غير صحيحة." });
            }

            if (!user.IsActive)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "هذا الحساب معطل. يرجى التواصل مع مدير النظام." });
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
                return Unauthorized(new { message = "بيانات الدخول غير صحيحة." });
            }

            if (verifyResult == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new { message = "بيانات الدخول غير صحيحة." });
            }

            if (verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
                await _context.SaveChangesAsync();
            }

            var (token, expiresAt) = _tokenService.CreateToken(user);

            await AuditHelper.LogAsync(
                _context,
                "LOGIN",
                "AppUser",
                user.Id.ToString(),
                $"تسجيل دخول ناجح للمستخدم {user.Username} ({user.Role})",
                user.FullName
            );

            return Ok(new
            {
                token,
                expiresAt,
                role = user.Role,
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
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.Warehouse, ErpRoles.User)]
        public async Task<IActionResult> GetCurrentProfile()
        {
            var userId = ErpRoles.ResolveUserId(HttpContext);
            if (!userId.HasValue)
            {
                return Unauthorized(new { code = "AUTH_REQUIRED", message = "جلسة الدخول غير صالحة. يرجى تسجيل الدخول مرة أخرى." });
            }

            var user = await _context.AppUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value);
            if (user == null || !user.IsActive)
            {
                return Unauthorized(new { code = "ACCOUNT_INACTIVE", message = "الحساب غير موجود أو معطل." });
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
                }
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
    }
}
