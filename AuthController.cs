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

        public AuthController(
            AppDbContext context,
            IPasswordHasher<AppUser> passwordHasher,
            AuthTokenService tokenService)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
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

            var normalizedUsername = request.Username.Trim().ToLower();
            var user = await _context.AppUsers
                .FirstOrDefaultAsync(u => u.Username.ToLower() == normalizedUsername);

            if (user == null)
            {
                return Unauthorized(new { message = "بيانات الدخول غير صحيحة." });
            }

            if (!user.IsActive)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "هذا الحساب معطل. يرجى التواصل مع مدير النظام." });
            }

            var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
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
                    fullName = user.FullName,
                    role = user.Role,
                    isActive = user.IsActive,
                    createdAt = user.CreatedAt
                }
            });
        }

        // GET: api/auth/me
        [HttpGet("me")]
        public async Task<IActionResult> GetCurrentProfile()
        {
            var userId = ErpRoles.ResolveUserId(HttpContext);
            if (userId.HasValue)
            {
                var user = await _context.AppUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value);
                if (user != null)
                {
                    return Ok(new
                    {
                        authenticated = true,
                        user = new
                        {
                            id = user.Id,
                            username = user.Username,
                            fullName = user.FullName,
                            role = user.Role,
                            isActive = user.IsActive,
                            createdAt = user.CreatedAt
                        }
                    });
                }
            }

            var resolvedRole = ErpRoles.ResolveRole(HttpContext);
            return Ok(new
            {
                authenticated = HttpContext.User?.Identity?.IsAuthenticated == true,
                user = new
                {
                    id = 0,
                    username = resolvedRole.ToLowerInvariant(),
                    fullName = ErpRoles.ResolveActorName(HttpContext),
                    role = resolvedRole,
                    isActive = true
                }
            });
        }

        // GET: api/auth/salesmen - Active users available for Salesman attribution in POS/Invoices
        [HttpGet("salesmen")]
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
