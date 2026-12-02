using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin)]
    public class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IPasswordHasher<AppUser> _passwordHasher;

        public UsersController(AppDbContext context, IPasswordHasher<AppUser> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        // GET: api/users
        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.AppUsers
                .AsNoTracking()
                .OrderBy(u => u.Id)
                .Select(u => new UserProfileDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    FullName = u.FullName,
                    Role = u.Role,
                    IsActive = u.IsActive,
                    CreatedAt = u.CreatedAt
                })
                .ToListAsync();

            return Ok(users);
        }

        // GET: api/users/5
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetUser(int id)
        {
            var user = await _context.AppUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
            if (user == null)
            {
                return NotFound(new { message = $"المستخدم #{id} غير موجود." });
            }

            return Ok(new UserProfileDto
            {
                Id = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            });
        }

        // POST: api/users
        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password) || string.IsNullOrWhiteSpace(dto.FullName))
            {
                return BadRequest(new { message = "اسم المستخدم والاسم الكامل وكلمة المرور مطلوبة." });
            }

            if (dto.Password.Length < 6)
            {
                return BadRequest(new { message = "كلمة المرور يجب أن تكون 6 أحرف على الأقل." });
            }

            var normalizedUsername = dto.Username.Trim();
            var exists = await _context.AppUsers.AnyAsync(u => u.Username.ToLower() == normalizedUsername.ToLower());
            if (exists)
            {
                return BadRequest(new { message = $"اسم المستخدم '{normalizedUsername}' مستخدم مسبقاً." });
            }

            var role = ErpRoles.Normalize(dto.Role);
            var user = new AppUser
            {
                Username = normalizedUsername,
                FullName = dto.FullName.Trim(),
                Role = role,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.Now
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

            _context.AppUsers.Add(user);
            await _context.SaveChangesAsync();

            var actor = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "CREATE",
                "AppUser",
                user.Id.ToString(),
                $"تم إنشاء مستخدم جديد: {user.Username} ({user.FullName}) بصلاحية {user.Role}",
                actor
            );

            return CreatedAtAction(nameof(GetUser), new { id = user.Id }, new UserProfileDto
            {
                Id = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            });
        }

        // PUT: api/users/5
        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserDto dto)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف المستخدم غير صالح." });
            }

            var user = await _context.AppUsers.FindAsync(id);
            if (user == null)
            {
                return NotFound(new { message = $"المستخدم #{id} غير موجود." });
            }

            if (!string.IsNullOrWhiteSpace(dto.FullName))
            {
                user.FullName = dto.FullName.Trim();
            }

            if (!string.IsNullOrWhiteSpace(dto.Role))
            {
                var nextRole = ErpRoles.Normalize(dto.Role);
                if (user.Role.Equals(ErpRoles.Admin, StringComparison.OrdinalIgnoreCase) &&
                    !nextRole.Equals(ErpRoles.Admin, StringComparison.OrdinalIgnoreCase))
                {
                    var otherActiveAdmins = await _context.AppUsers.CountAsync(u => u.Id != id && u.IsActive && u.Role == ErpRoles.Admin);
                    if (otherActiveAdmins == 0)
                    {
                        return BadRequest(new { message = "لا يمكن تغيير صلاحية آخر مدير نظام نشط." });
                    }
                }
                user.Role = nextRole;
            }

            if (dto.IsActive.HasValue)
            {
                if (!dto.IsActive.Value && user.Role.Equals(ErpRoles.Admin, StringComparison.OrdinalIgnoreCase))
                {
                    var otherActiveAdmins = await _context.AppUsers.CountAsync(u => u.Id != id && u.IsActive && u.Role == ErpRoles.Admin);
                    if (otherActiveAdmins == 0)
                    {
                        return BadRequest(new { message = "لا يمكن تعطيل آخر مدير نظام نشط." });
                    }
                }
                user.IsActive = dto.IsActive.Value;
            }

            if (!string.IsNullOrWhiteSpace(dto.Password))
            {
                if (dto.Password.Length < 6)
                {
                    return BadRequest(new { message = "كلمة المرور يجب أن تكون 6 أحرف على الأقل." });
                }
                user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);
            }

            await _context.SaveChangesAsync();

            var actor = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "AppUser",
                user.Id.ToString(),
                $"تم تحديث بيانات المستخدم {user.Username} (الصلاحية: {user.Role}، نشط: {user.IsActive})",
                actor
            );

            return Ok(new UserProfileDto
            {
                Id = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            });
        }
    }

    public sealed class UserProfileDto
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class CreateUserDto
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Role { get; set; } = "User";
        public bool IsActive { get; set; } = true;
    }

    public sealed class UpdateUserDto
    {
        public string? FullName { get; set; }
        public string? Role { get; set; }
        public bool? IsActive { get; set; }
        public string? Password { get; set; }
    }
}
