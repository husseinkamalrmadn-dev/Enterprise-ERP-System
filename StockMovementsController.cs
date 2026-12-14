using System.Data;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Warehouse)]
    public class StockMovementsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly BranchAccessService _branchAccess;

        public StockMovementsController(AppDbContext context, BranchAccessService branchAccess)
        {
            _context = context;
            _branchAccess = branchAccess;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<StockMovement>>> GetStockMovements(
            [FromQuery] int? branchId = null,
            [FromQuery] int? productId = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int limit = 500)
        {
            if (limit < 1 || limit > 2000)
            {
                return BadRequest(new { message = "يجب أن يكون الحد بين 1 و2000 حركة." });
            }

            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            var query = _context.StockMovements.AsNoTracking().AsQueryable();
            List<int>? accessibleBranchIds = null;

            if (effectiveBranchId.HasValue)
            {
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض حركات مخزون هذا الفرع." });
                }

                if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
                {
                    accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                }

                query = query.Where(movement =>
                    _context.Warehouses.Any(warehouse =>
                        warehouse.WarehouseID == movement.SourceWarehouseID &&
                        warehouse.BranchID == effectiveBranchId.Value) ||
                    _context.Warehouses.Any(warehouse =>
                        warehouse.WarehouseID == movement.DestinationWarehouseID &&
                        warehouse.BranchID == effectiveBranchId.Value));
            }
            else if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                query = query.Where(movement =>
                    _context.Warehouses.Any(warehouse =>
                        warehouse.WarehouseID == movement.SourceWarehouseID &&
                        warehouse.BranchID.HasValue &&
                        accessibleBranchIds.Contains(warehouse.BranchID.Value)) ||
                    _context.Warehouses.Any(warehouse =>
                        warehouse.WarehouseID == movement.DestinationWarehouseID &&
                        warehouse.BranchID.HasValue &&
                        accessibleBranchIds.Contains(warehouse.BranchID.Value)));
            }

            if (accessibleBranchIds != null)
            {
                query = query.Where(movement =>
                    (!movement.SourceWarehouseID.HasValue ||
                     _context.Warehouses.Any(warehouse =>
                         warehouse.WarehouseID == movement.SourceWarehouseID.Value &&
                         warehouse.BranchID.HasValue &&
                         accessibleBranchIds.Contains(warehouse.BranchID.Value))) &&
                    (!movement.DestinationWarehouseID.HasValue ||
                     _context.Warehouses.Any(warehouse =>
                         warehouse.WarehouseID == movement.DestinationWarehouseID.Value &&
                         warehouse.BranchID.HasValue &&
                         accessibleBranchIds.Contains(warehouse.BranchID.Value))));
            }

            if (productId.HasValue)
            {
                query = query.Where(movement => movement.ProductID == productId.Value);
            }

            if (startDate.HasValue)
            {
                query = query.Where(movement => movement.CreatedAt >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                var endExclusive = endDate.Value.Date.AddDays(1);
                query = query.Where(movement => movement.CreatedAt < endExclusive);
            }

            return await query.OrderByDescending(movement => movement.CreatedAt)
                .ThenByDescending(movement => movement.StockMovementID)
                .Take(limit)
                .ToListAsync();
        }

        [HttpPost]
        public async Task<ActionResult<StockMovement>> CreateStockMovement([FromBody] CreateStockMovementRequest request)
        {
            var movementType = request.MovementType?.Trim();
            if (!string.Equals(movementType, "StockIn", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(movementType, "StockOut", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(movementType, "Transfer", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { message = "نوع الحركة يجب أن يكون StockIn أو StockOut أو Transfer." });
            }

            if (request.ProductID <= 0 || request.Quantity <= 0m ||
                decimal.Truncate(request.Quantity) != request.Quantity)
            {
                return BadRequest(new { message = "الصنف مطلوب والكمية يجب أن تكون عدداً صحيحاً أكبر من صفر." });
            }
            if (request.Reference?.Length > 100 || request.Reason?.Length > 500)
            {
                return BadRequest(new { message = "رقم المرجع أو سبب الحركة يتجاوز الحد المسموح." });
            }

            var isStockIn = string.Equals(movementType, "StockIn", StringComparison.OrdinalIgnoreCase);
            var isStockOut = string.Equals(movementType, "StockOut", StringComparison.OrdinalIgnoreCase);
            if ((isStockIn && (request.SourceWarehouseID.HasValue || !request.DestinationWarehouseID.HasValue)) ||
                (isStockOut && (!request.SourceWarehouseID.HasValue || request.DestinationWarehouseID.HasValue)) ||
                (!isStockIn && !isStockOut &&
                 (!request.SourceWarehouseID.HasValue || !request.DestinationWarehouseID.HasValue ||
                  request.SourceWarehouseID == request.DestinationWarehouseID)))
            {
                return BadRequest(new { message = "المستودعات المصدر والوجهة لا تتوافق مع نوع حركة المخزون." });
            }

            var product = await _context.Products
                .FirstOrDefaultAsync(item => item.ProductID == request.ProductID && item.IsActive);
            if (product == null)
            {
                return BadRequest(new { message = "الصنف غير موجود أو غير نشط." });
            }
            if (isStockIn && request.Quantity > int.MaxValue - product.StockQuantity)
            {
                return BadRequest(new { message = "الكمية تتجاوز الحد الأقصى لمخزون الصنف." });
            }

            var source = request.SourceWarehouseID.HasValue
                ? await _context.Warehouses.FindAsync(request.SourceWarehouseID.Value)
                : null;
            var destination = request.DestinationWarehouseID.HasValue
                ? await _context.Warehouses.FindAsync(request.DestinationWarehouseID.Value)
                : null;
            if ((request.SourceWarehouseID.HasValue && source == null) ||
                (request.DestinationWarehouseID.HasValue && destination == null))
            {
                return BadRequest(new { message = "المستودع المحدد غير موجود." });
            }

            foreach (var warehouse in new[] { source, destination }.Where(warehouse => warehouse != null))
            {
                if (!warehouse!.BranchID.HasValue)
                {
                    return BadRequest(new { message = $"يجب ربط المستودع '{warehouse.WarehouseName}' بفرع قبل تسجيل حركة مخزون." });
                }

                if (!await _context.Branches.AnyAsync(branch =>
                        branch.BranchID == warehouse.BranchID.Value && branch.IsActive))
                {
                    return BadRequest(new { message = $"الفرع المرتبط بالمستودع '{warehouse.WarehouseName}' غير نشط." });
                }

                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, warehouse.BranchID.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بتنفيذ حركة في أحد الفروع المحددة." });
                }
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var quantity = request.Quantity;

            if (source != null)
            {
                var sourceStock = await GetOrCreateStockAsync(product.ProductID, source.WarehouseID);
                var available = sourceStock.QuantityOnHand - sourceStock.QuantityReserved;
                if (available < quantity || product.StockQuantity < quantity)
                {
                    return BadRequest(new { message = $"الرصيد المتاح غير كافٍ في المستودع '{source.WarehouseName}'." });
                }

                sourceStock.QuantityOnHand -= quantity;
                if (isStockOut)
                {
                    product.StockQuantity -= (int)quantity;
                }
            }

            if (destination != null)
            {
                var destinationStock = await GetOrCreateStockAsync(product.ProductID, destination.WarehouseID);
                destinationStock.QuantityOnHand += quantity;
                if (isStockIn)
                {
                    product.StockQuantity += (int)quantity;
                }
            }

            var movement = new StockMovement
            {
                ProductID = product.ProductID,
                MovementType = isStockIn ? "StockIn" : isStockOut ? "StockOut" : "Transfer",
                SourceWarehouseID = source?.WarehouseID,
                DestinationWarehouseID = destination?.WarehouseID,
                Quantity = quantity,
                Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim(),
                Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
                CreatedAt = DateTime.Now,
                CreatedBy = ErpRoles.ResolveActorName(HttpContext)
            };
            _context.StockMovements.Add(movement);
            var auditLog = new AuditLog
            {
                Action = movement.MovementType.ToUpperInvariant(),
                EntityName = "StockMovement",
                EntityID = "Pending",
                Timestamp = movement.CreatedAt,
                PerformedBy = movement.CreatedBy,
                Details = $"{movement.MovementType}: product #{product.ProductID}, quantity {quantity}, " +
                          $"source warehouse {source?.WarehouseID}, destination warehouse {destination?.WarehouseID}."
            };
            _context.AuditLogs.Add(auditLog);

            await _context.SaveChangesAsync();
            auditLog.EntityID = movement.StockMovementID.ToString();
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return CreatedAtAction(nameof(GetStockMovements), new { productId = movement.ProductID }, movement);
        }

        private async Task<ProductStock> GetOrCreateStockAsync(int productId, int warehouseId)
        {
            var stock = await _context.ProductStock
                .FirstOrDefaultAsync(item => item.ProductID == productId && item.WarehouseID == warehouseId);
            if (stock != null)
            {
                return stock;
            }

            stock = new ProductStock
            {
                ProductID = productId,
                WarehouseID = warehouseId,
                QuantityOnHand = 0m,
                QuantityReserved = 0m
            };
            _context.ProductStock.Add(stock);
            return stock;
        }
    }

    public sealed class CreateStockMovementRequest
    {
        public int ProductID { get; set; }
        public string MovementType { get; set; } = string.Empty;
        public int? SourceWarehouseID { get; set; }
        public int? DestinationWarehouseID { get; set; }
        public decimal Quantity { get; set; }
        public string? Reference { get; set; }
        public string? Reason { get; set; }
    }
}
