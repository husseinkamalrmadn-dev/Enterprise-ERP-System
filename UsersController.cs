using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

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
                .Include(u => u.BranchAccess)
                .OrderBy(u => u.Id)
                .ToListAsync();

            return Ok(users.Select(u => new UserProfileDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    Email = u.Email,
                    FullName = u.FullName,
                    Role = u.Role,
                    IsActive = u.IsActive,
                    CreatedAt = u.CreatedAt,
                    BranchIds = u.BranchAccess.Select(access => access.BranchID).ToList()
                })
                .ToList());
        }

        // GET: api/users/5
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetUser(int id)
        {
            var user = await _context.AppUsers
                .AsNoTracking()
                .Include(u => u.BranchAccess)
                .FirstOrDefaultAsync(u => u.Id == id);
            if (user == null)
            {
                return NotFound(new { message = $"المستخدم #{id} غير موجود." });
            }

            return Ok(new UserProfileDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                BranchIds = user.BranchAccess.Select(access => access.BranchID).ToList()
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

            if (dto.Password.Length < 8)
            {
                return BadRequest(new { message = "كلمة المرور يجب أن تكون 8 أحرف على الأقل." });
            }

            var normalizedUsername = dto.Username.Trim();
            if (normalizedUsername.Length > 100 || dto.FullName.Trim().Length > 200)
            {
                return BadRequest(new { message = "اسم المستخدم أو الاسم الكامل يتجاوز الحد المسموح." });
            }

            var exists = await _context.AppUsers.AnyAsync(u => u.Username.ToLower() == normalizedUsername.ToLower());
            if (exists)
            {
                return BadRequest(new { message = $"اسم المستخدم '{normalizedUsername}' مستخدم مسبقاً." });
            }

            var email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim().ToLowerInvariant();
            if (email?.Length > 200 || (email != null && !new EmailAddressAttribute().IsValid(email)))
            {
                return BadRequest(new { message = "البريد الإلكتروني غير صالح أو يتجاوز الحد المسموح." });
            }

            if (email != null && await _context.AppUsers.AnyAsync(u => u.Email != null && u.Email.ToLower() == email))
            {
                return BadRequest(new { message = $"البريد الإلكتروني '{email}' مستخدم لحساب آخر." });
            }

            if (string.IsNullOrWhiteSpace(dto.Role) || !ErpRoles.All.Contains(dto.Role.Trim()))
            {
                return BadRequest(new { message = "الدور المحدد غير صالح." });
            }

            var branchIds = (dto.BranchIds ?? new List<int>()).Distinct().ToList();
            if (branchIds.Any(id => id <= 0) ||
                await _context.Branches.CountAsync(branch => branchIds.Contains(branch.BranchID) && branch.IsActive) != branchIds.Count)
            {
                return BadRequest(new { message = "واحد أو أكثر من الفروع المحددة غير موجود أو غير نشط." });
            }

            var role = ErpRoles.Normalize(dto.Role);
            var user = new AppUser
            {
                Username = normalizedUsername,
                Email = email,
                FullName = dto.FullName.Trim(),
                Role = role,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.Now,
                BranchAccess = branchIds.Select(branchId => new AppUserBranch { BranchID = branchId }).ToList()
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
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                BranchIds = branchIds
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
                if (dto.FullName.Trim().Length > 200)
                {
                    return BadRequest(new { message = "الاسم الكامل يتجاوز الحد المسموح." });
                }
                user.FullName = dto.FullName.Trim();
            }

            if (dto.Email != null)
            {
                var email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim().ToLowerInvariant();
                if (email?.Length > 200 || (email != null && !new EmailAddressAttribute().IsValid(email)))
                {
                    return BadRequest(new { message = "البريد الإلكتروني غير صالح أو يتجاوز الحد المسموح." });
                }
                if (email != null && await _context.AppUsers.AnyAsync(u => u.Id != id && u.Email != null && u.Email.ToLower() == email))
                {
                    return BadRequest(new { message = $"البريد الإلكتروني '{email}' مستخدم لحساب آخر." });
                }
                user.Email = email;
            }

            if (!string.IsNullOrWhiteSpace(dto.Role))
            {
                if (!ErpRoles.All.Contains(dto.Role.Trim()))
                {
                    return BadRequest(new { message = "الدور المحدد غير صالح." });
                }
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
                if (dto.Password.Length < 8 || dto.Password.Length > 128)
                {
                    return BadRequest(new { message = "كلمة المرور يجب أن تكون بين 8 و128 حرفاً." });
                }
                user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);
            }

            if (dto.BranchIds != null)
            {
                var branchIds = dto.BranchIds.Distinct().ToList();
                if (branchIds.Any(branchId => branchId <= 0) ||
                    await _context.Branches.CountAsync(branch => branchIds.Contains(branch.BranchID) && branch.IsActive) != branchIds.Count)
                {
                    return BadRequest(new { message = "واحد أو أكثر من الفروع المحددة غير موجود أو غير نشط." });
                }

                var existingAccess = await _context.AppUserBranches
                    .Where(access => access.AppUserId == user.Id)
                    .ToListAsync();
                _context.AppUserBranches.RemoveRange(existingAccess);
                _context.AppUserBranches.AddRange(branchIds.Select(branchId => new AppUserBranch
                {
                    AppUserId = user.Id,
                    BranchID = branchId
                }));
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
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                BranchIds = await _context.AppUserBranches
                    .Where(access => access.AppUserId == user.Id)
                    .Select(access => access.BranchID)
                    .ToListAsync()
            });
        }
    }

    public sealed class UserProfileDto
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<int> BranchIds { get; set; } = new();
    }

    public sealed class CreateUserDto
    {
        [Required]
        [StringLength(100)]
        public string Username { get; set; } = string.Empty;

        [StringLength(200)]
        [EmailAddress]
        public string? Email { get; set; }

        [Required]
        [MinLength(8)]
        [MaxLength(128)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string Role { get; set; } = "User";
        public bool IsActive { get; set; } = true;
        public List<int> BranchIds { get; set; } = new();
    }

    public sealed class UpdateUserDto
    {
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? Role { get; set; }
        public bool? IsActive { get; set; }
        public string? Password { get; set; }
        public List<int>? BranchIds { get; set; }
    }
}
