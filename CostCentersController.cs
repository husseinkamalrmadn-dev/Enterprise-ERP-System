using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
    public class CostCentersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CostCentersController(AppDbContext context)
        {
            _context = context;
        }

        // 1. GET: api/CostCenters
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CostCenter>>> GetCostCenters([FromQuery] string? search = null)
        {
            var query = _context.CostCenters.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(c => c.Code.ToLower().Contains(s) || c.Name.ToLower().Contains(s));
            }

            return await query.OrderBy(c => c.Code).ToListAsync();
        }

        // 2. GET: api/CostCenters/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<CostCenter>> GetCostCenter(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف مركز التكلفة غير صالح." });
            }

            var cc = await _context.CostCenters.FindAsync(id);
            if (cc == null)
            {
                return NotFound(new { message = $"مركز التكلفة #{id} غير موجود." });
            }

            return cc;
        }

        // 3. POST: api/CostCenters
        [HttpPost]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<CostCenter>> PostCostCenter([FromBody] CostCenter cc)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (string.IsNullOrWhiteSpace(cc.Code) || string.IsNullOrWhiteSpace(cc.Name))
            {
                return BadRequest(new { message = "كود واسم مركز التكلفة مطلوبان إجبارياً." });
            }

            cc.Code = cc.Code.Trim();
            cc.Name = cc.Name.Trim();

            var exists = await _context.CostCenters.AnyAsync(c => c.Code == cc.Code);
            if (exists)
            {
                return BadRequest(new { message = $"كود مركز التكلفة '{cc.Code}' مسجل مسبقاً." });
            }

            if (cc.CreatedAt == default)
            {
                cc.CreatedAt = DateTime.Now;
            }

            _context.CostCenters.Add(cc);
            await _context.SaveChangesAsync();

            var actor = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "CREATE",
                "CostCenter",
                cc.CostCenterID.ToString(),
                $"تم إنشاء مركز تكلفة جديد: ({cc.Code}) {cc.Name}",
                actor
            );

            return CreatedAtAction(nameof(GetCostCenter), new { id = cc.CostCenterID }, cc);
        }

        // 4. PUT: api/CostCenters/5
        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> PutCostCenter(int id, [FromBody] CostCenter cc)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف مركز التكلفة غير صالح." });
            }

            if (string.IsNullOrWhiteSpace(cc.Code) || string.IsNullOrWhiteSpace(cc.Name))
            {
                return BadRequest(new { message = "كود واسم مركز التكلفة مطلوبان إجبارياً." });
            }

            var existing = await _context.CostCenters.FindAsync(id);
            if (existing == null)
            {
                return NotFound(new { message = $"مركز التكلفة #{id} غير موجود." });
            }

            var newCode = cc.Code.Trim();
            var codeConflict = await _context.CostCenters.AnyAsync(c => c.Code == newCode && c.CostCenterID != id);
            if (codeConflict)
            {
                return BadRequest(new { message = $"كود مركز التكلفة '{newCode}' مستخدم لمركز آخر." });
            }

            existing.Code = newCode;
            existing.Name = cc.Name.Trim();
            existing.IsActive = cc.IsActive;

            await _context.SaveChangesAsync();

            var actor = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "CostCenter",
                id.ToString(),
                $"تم تحديث مركز التكلفة ({existing.Code}) {existing.Name}",
                actor
            );

            return NoContent();
        }

        // 4b. PATCH: api/CostCenters/5/toggle-active
        [HttpPatch("{id:int}/toggle-active")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> ToggleCostCenterActive(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف مركز التكلفة غير صالح." });
            }

            var cc = await _context.CostCenters.FindAsync(id);
            if (cc == null)
            {
                return NotFound(new { message = $"مركز التكلفة #{id} غير موجود." });
            }

            cc.IsActive = !cc.IsActive;
            await _context.SaveChangesAsync();

            var stateLabel = cc.IsActive ? "تفعيل" : "تعطيل";
            var actor = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "CostCenter",
                id.ToString(),
                $"تم {stateLabel} مركز التكلفة ({cc.Code}) {cc.Name}",
                actor
            );

            return Ok(new { message = $"تم {stateLabel} مركز التكلفة بنجاح.", costCenterID = cc.CostCenterID, isActive = cc.IsActive });
        }

        // 5. DELETE: api/CostCenters/5
        [HttpDelete("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> DeleteCostCenter(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف مركز التكلفة غير صالح." });
            }

            var cc = await _context.CostCenters.FindAsync(id);
            if (cc == null)
            {
                return NotFound(new { message = $"مركز التكلفة #{id} غير موجود." });
            }

            // Check usage
            var isUsedInJournals = await _context.JournalEntryLines.AnyAsync(l => l.CostCenterID == id);
            var isUsedInInvoices = await _context.Invoices.AnyAsync(i => i.CostCenterID == id);
            if (isUsedInJournals || isUsedInInvoices)
            {
                return BadRequest(new { message = "لا يمكن حذف مركز التكلفة لوجود معاملات وفواتير مرتبطة به. يمكنك تعطيله بدلاً من حذفه." });
            }

            _context.CostCenters.Remove(cc);
            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "DELETE",
                "CostCenter",
                id.ToString(),
                $"تم حذف مركز التكلفة: ({cc.Code}) {cc.Name}"
            );

            return NoContent();
        }
    }
}
