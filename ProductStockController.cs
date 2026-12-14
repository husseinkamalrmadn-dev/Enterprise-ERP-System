using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using System.Data;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Sales, ErpRoles.Warehouse)]
    public class ProductStockController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly BranchAccessService _branchAccess;

        public ProductStockController(AppDbContext context, BranchAccessService branchAccess)
        {
            _context = context;
            _branchAccess = branchAccess;
        }

        // 1. جلب كل أرصدة المخازن (GET)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ProductStock>>> GetProductStock([FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            var query = _context.ProductStock.AsNoTracking().AsQueryable();
            if (effectiveBranchId.HasValue)
            {
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض رصيد هذا الفرع." });
                }
                query = query.Where(stock => _context.Warehouses.Any(warehouse =>
                    warehouse.WarehouseID == stock.WarehouseID &&
                    warehouse.BranchID == effectiveBranchId.Value));
            }
            else if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                query = query.Where(stock => _context.Warehouses.Any(warehouse =>
                    warehouse.WarehouseID == stock.WarehouseID &&
                    warehouse.BranchID.HasValue &&
                    accessibleBranchIds.Contains(warehouse.BranchID.Value)));
            }

            return await query.ToListAsync();
        }

        // 2. إضافة أو تحديث رصيد منتج في مخزن (POST)
        [HttpPost]
        [RequireRole(ErpRoles.Admin, ErpRoles.Warehouse)]
        public async Task<ActionResult<ProductStock>> PostProductStock(ProductStock stock)
        {
            if (stock.ProductID <= 0 || stock.WarehouseID <= 0 ||
                stock.QuantityOnHand <= 0m || decimal.Truncate(stock.QuantityOnHand) != stock.QuantityOnHand)
            {
                return BadRequest(new { message = "الصنف والمستودع مطلوبان، والكمية يجب أن تكون عدداً صحيحاً أكبر من صفر." });
            }

            var product = await _context.Products.FirstOrDefaultAsync(item =>
                item.ProductID == stock.ProductID && item.IsActive);
            var warehouse = await _context.Warehouses.FindAsync(stock.WarehouseID);
            if (product == null || warehouse == null)
            {
                return BadRequest(new { message = "الصنف أو المستودع غير موجود أو غير نشط." });
            }
            if (!warehouse.BranchID.HasValue)
            {
                return BadRequest(new { message = "يجب ربط المستودع بفرع قبل إضافة رصيد مخزون." });
            }
            if (!await _context.Branches.AnyAsync(branch =>
                    branch.BranchID == warehouse.BranchID.Value && branch.IsActive))
            {
                return BadRequest(new { message = "الفرع المرتبط بالمستودع غير نشط." });
            }
            if (!await _branchAccess.CanAccessBranchAsync(HttpContext, warehouse.BranchID.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإضافة رصيد لهذا الفرع." });
            }
            if (stock.QuantityOnHand > int.MaxValue - product.StockQuantity)
            {
                return BadRequest(new { message = "الكمية تتجاوز الحد الأقصى لمخزون الصنف." });
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var existingStock = await _context.ProductStock
                .FirstOrDefaultAsync(s => s.ProductID == stock.ProductID && s.WarehouseID == stock.WarehouseID);
            var wasCreated = existingStock == null;

            if (existingStock != null)
            {
                existingStock.QuantityOnHand += stock.QuantityOnHand;
            }
            else
            {
                stock.QuantityReserved = 0m;
                _context.ProductStock.Add(stock);
                existingStock = stock;
            }
            product.StockQuantity += (int)stock.QuantityOnHand;

            var movement = new StockMovement
            {
                ProductID = stock.ProductID,
                MovementType = "StockIn",
                DestinationWarehouseID = stock.WarehouseID,
                Quantity = stock.QuantityOnHand,
                Reason = "Stock balance receipt",
                CreatedBy = ErpRoles.ResolveActorName(HttpContext)
            };
            _context.StockMovements.Add(movement);
            var auditLog = new AuditLog
            {
                Action = "STOCKIN",
                EntityName = "StockMovement",
                EntityID = "Pending",
                Timestamp = movement.CreatedAt,
                PerformedBy = movement.CreatedBy,
                Details = $"Stock-in for product #{stock.ProductID}, quantity {stock.QuantityOnHand}, warehouse #{stock.WarehouseID}."
            };
            _context.AuditLogs.Add(auditLog);

            await _context.SaveChangesAsync();
            auditLog.EntityID = movement.StockMovementID.ToString();
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return wasCreated
                ? CreatedAtAction(nameof(GetProductStock), new { branchId = warehouse.BranchID }, existingStock)
                : Ok(existingStock);
        }
    }
}