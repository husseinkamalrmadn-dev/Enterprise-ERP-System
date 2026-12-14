using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.Warehouse)]
    public class WarehousesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly BranchAccessService _branchAccess;

        public WarehousesController(AppDbContext context, BranchAccessService branchAccess)
        {
            _context = context;
            _branchAccess = branchAccess;
        }

        // 1. GET: api/Warehouses
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Warehouse>>> GetWarehouses([FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            var query = _context.Warehouses.AsNoTracking().AsQueryable();
            if (effectiveBranchId.HasValue)
            {
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض مستودعات هذا الفرع." });
                }
                query = query.Where(warehouse => warehouse.BranchID == effectiveBranchId.Value);
            }
            else if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                query = query.Where(warehouse => warehouse.BranchID.HasValue &&
                    accessibleBranchIds.Contains(warehouse.BranchID.Value));
            }

            return await query.ToListAsync();
        }

        // 2. GET: api/Warehouses/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Warehouse>> GetWarehouse(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "Invalid warehouse ID provided." });
            }

            var warehouse = await _context.Warehouses.FindAsync(id);
            if (warehouse == null)
            {
                return NotFound(new { message = $"Warehouse with ID {id} was not found." });
            }

            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin &&
                (!warehouse.BranchID.HasValue ||
                 !await _branchAccess.CanAccessBranchAsync(HttpContext, warehouse.BranchID.Value)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض هذا المستودع." });
            }

            return warehouse;
        }

        // 3. POST: api/Warehouses
        [HttpPost]
        [RequireRole(ErpRoles.Admin, ErpRoles.Warehouse)]
        public async Task<ActionResult<Warehouse>> PostWarehouse(Warehouse warehouse)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var branchValidation = await ValidateBranchAsync(warehouse.BranchID, true);
            if (branchValidation != null)
            {
                return branchValidation;
            }

            _context.Warehouses.Add(warehouse);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetWarehouse), new { id = warehouse.WarehouseID }, warehouse);
        }

        // 4. PUT: api/Warehouses/5 - Explicit scalar tracking update
        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Warehouse)]
        public async Task<IActionResult> PutWarehouse(int id, Warehouse warehouse)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "Invalid warehouse ID provided." });
            }

            var existing = await _context.Warehouses.FindAsync(id);
            if (existing == null)
            {
                return NotFound(new { message = $"Warehouse with ID {id} was not found." });
            }

            warehouse.WarehouseID = id;
            warehouse.BranchID ??= existing.BranchID;
            var branchValidation = await ValidateBranchAsync(warehouse.BranchID, true);
            if (branchValidation != null)
            {
                return branchValidation;
            }

            // Map scalar fields directly to avoid tracking conflict or missing navigation properties
            _context.Entry(existing).CurrentValues.SetValues(warehouse);
            await _context.SaveChangesAsync();

            return NoContent(); // 204
        }

        // 5. DELETE: api/Warehouses/5 - Safe deletion with inventory checks
        [HttpDelete("{id:int}")]
        [RequireRole(ErpRoles.Admin)]
        public async Task<IActionResult> DeleteWarehouse(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "Invalid warehouse ID provided." });
            }

            var warehouse = await _context.Warehouses.FindAsync(id);
            if (warehouse == null)
            {
                return NotFound(new { message = $"Warehouse with ID {id} was not found." });
            }

            // Check if warehouse holds active stock
            var hasActiveStock = await _context.ProductStock.AnyAsync(ps => ps.WarehouseID == id && ps.QuantityOnHand > 0);
            if (hasActiveStock)
            {
                return BadRequest(new { message = $"Cannot delete warehouse #{id} because it currently contains active inventory." });
            }

            // Clean up empty stock references if any
            var emptyStocks = await _context.ProductStock.Where(ps => ps.WarehouseID == id).ToListAsync();
            if (emptyStocks.Count > 0)
            {
                _context.ProductStock.RemoveRange(emptyStocks);
            }

            _context.Warehouses.Remove(warehouse);
            await _context.SaveChangesAsync();

            return NoContent(); // 204
        }

        private async Task<ActionResult?> ValidateBranchAsync(int? branchId, bool requireForNonAdmin)
        {
            if (!branchId.HasValue)
            {
                return requireForNonAdmin && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin
                    ? BadRequest(new { message = "يجب تحديد الفرع الذي يتبع له المستودع." })
                    : null;
            }

            if (!await _context.Branches.AnyAsync(branch => branch.BranchID == branchId.Value && branch.IsActive))
            {
                return BadRequest(new { message = "الفرع المحدد غير موجود أو غير نشط." });
            }

            return await _branchAccess.CanAccessBranchAsync(HttpContext, branchId.Value)
                ? null
                : StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإدارة مستودعات هذا الفرع." });
        }
    }
}