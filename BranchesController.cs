using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.Warehouse, ErpRoles.User)]
    public class BranchesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly BranchAccessService _branchAccess;

        public BranchesController(AppDbContext context, BranchAccessService branchAccess)
        {
            _context = context;
            _branchAccess = branchAccess;
        }

        // GET: api/Branches
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Branch>>> GetBranches([FromQuery] bool? isActive = null)
        {
            var query = _context.Branches.AsNoTracking().AsQueryable();
            if (isActive.HasValue)
            {
                query = query.Where(b => b.IsActive == isActive.Value);
            }

            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                query = query.Where(branch => accessibleBranchIds.Contains(branch.BranchID));
            }

            return await query.OrderBy(b => b.Code).ToListAsync();
        }

        // GET: api/Branches/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Branch>> GetBranch(int id)
        {
            var branch = await _context.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.BranchID == id);
            if (branch == null)
            {
                return NotFound(new { message = $"الفرع #{id} غير موجود." });
            }
            if (!await _branchAccess.CanAccessBranchAsync(HttpContext, id))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى هذا الفرع." });
            }
            return Ok(branch);
        }

        // POST: api/Branches
        [HttpPost]
        [RequireRole(ErpRoles.Admin)]
        public async Task<ActionResult<Branch>> CreateBranch([FromBody] BranchUpsertDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var code = dto.Code?.Trim().ToUpperInvariant() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(dto.NameAr))
            {
                return BadRequest(new { message = "كود الفرع واسم الفرع بالعربية مطلوبان." });
            }

            if (await _context.Branches.AnyAsync(b => b.Code == code))
            {
                return BadRequest(new { message = $"كود الفرع '{code}' مستخدم مسبقاً." });
            }

            var branch = new Branch
            {
                Code = code,
                NameAr = dto.NameAr.Trim(),
                NameEn = dto.NameEn?.Trim() ?? string.Empty,
                Address = dto.Address?.Trim(),
                Phone = dto.Phone?.Trim(),
                IsActive = dto.IsActive,
                CreatedAt = DateTime.Now
            };

            _context.Branches.Add(branch);
            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "CREATE",
                "Branch",
                branch.BranchID.ToString(),
                $"تم إنشاء فرع جديد: ({branch.Code}) {branch.NameAr}"
            );

            return CreatedAtAction(nameof(GetBranch), new { id = branch.BranchID }, branch);
        }

        // PUT: api/Branches/5
        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin)]
        public async Task<IActionResult> UpdateBranch(int id, [FromBody] BranchUpsertDto dto)
        {
            var branch = await _context.Branches.FindAsync(id);
            if (branch == null)
            {
                return NotFound(new { message = $"الفرع #{id} غير موجود." });
            }

            var code = dto.Code?.Trim().ToUpperInvariant() ?? branch.Code;
            if (await _context.Branches.AnyAsync(b => b.BranchID != id && b.Code == code))
            {
                return BadRequest(new { message = $"كود الفرع '{code}' مستخدم مسبقاً." });
            }

            if (!string.IsNullOrWhiteSpace(dto.NameAr))
            {
                branch.NameAr = dto.NameAr.Trim();
            }
            branch.Code = code;
            branch.NameEn = dto.NameEn?.Trim() ?? branch.NameEn;
            branch.Address = dto.Address?.Trim() ?? branch.Address;
            branch.Phone = dto.Phone?.Trim() ?? branch.Phone;
            branch.IsActive = dto.IsActive;

            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "Branch",
                branch.BranchID.ToString(),
                $"تم تحديث بيانات الفرع: ({branch.Code}) {branch.NameAr} - الحالة: {(branch.IsActive ? "نشط" : "معطل")}"
            );

            return Ok(branch);
        }
    }

    public sealed class BranchUpsertDto
    {
        public string? Code { get; set; }
        public string? NameAr { get; set; }
        public string? NameEn { get; set; }
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
