using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using System.Data;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Warehouse)]
    public class PurchaseOrdersController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAccountingService _accountingService;
        private readonly BranchAccessService _branchAccess;

        public PurchaseOrdersController(
            AppDbContext context,
            IAccountingService accountingService,
            BranchAccessService branchAccess)
        {
            _context = context;
            _accountingService = accountingService;
            _branchAccess = branchAccess;
        }

        // 1. GET: api/PurchaseOrders
        [HttpGet]
        public async Task<ActionResult<IEnumerable<PurchaseOrderResponseDto>>> GetPurchaseOrders(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? supplierId = null,
            [FromQuery] string? status = null,
            [FromQuery] string? search = null,
            [FromQuery] int? branchId = null)
        {
            var query = _context.PurchaseOrders.AsNoTracking().AsQueryable();
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            if (effectiveBranchId.HasValue)
            {
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض مشتريات هذا الفرع." });
                }
                query = query.Where(order => order.BranchID == effectiveBranchId.Value);
            }
            else if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                query = query.Where(order => order.BranchID.HasValue &&
                    accessibleBranchIds.Contains(order.BranchID.Value));
            }

            if (startDate.HasValue)
            {
                query = query.Where(po => po.OrderDate >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                // End of day
                var eod = endDate.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(po => po.OrderDate <= eod);
            }

            if (supplierId.HasValue && supplierId.Value > 0)
            {
                query = query.Where(po => po.SupplierID == supplierId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                var st = status.Trim().ToLower();
                query = query.Where(po => po.Status.ToLower() == st);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(po => 
                    po.OrderNumber.ToLower().Contains(s) || 
                    (po.Notes != null && po.Notes.ToLower().Contains(s)));
            }

            var orders = await query.OrderByDescending(po => po.PurchaseOrderID).ToListAsync();

            // Fetch suppliers and products map for rich display
            var supplierIds = orders.Select(o => o.SupplierID).Distinct().ToList();
            var suppliersMap = await _context.Suppliers
                .Where(s => supplierIds.Contains(s.SupplierID))
                .ToDictionaryAsync(s => s.SupplierID, s => s.SupplierName);

            var productIds = orders.Where(o => o.ProductID.HasValue).Select(o => o.ProductID!.Value).Distinct().ToList();
            var productsMap = await _context.Products
                .Where(p => productIds.Contains(p.ProductID))
                .ToDictionaryAsync(p => p.ProductID, p => p.ProductName);

            var result = orders.Select(o => new PurchaseOrderResponseDto
            {
                PurchaseOrderID = o.PurchaseOrderID,
                OrderNumber = o.OrderNumber,
                SupplierID = o.SupplierID,
                SupplierName = suppliersMap.TryGetValue(o.SupplierID, out var sName) ? sName : $"مورد #{o.SupplierID}",
                OrderDate = o.OrderDate,
                TotalAmount = o.TotalAmount,
                Status = o.Status,
                ProductID = o.ProductID,
                ProductName = o.ProductID.HasValue && productsMap.TryGetValue(o.ProductID.Value, out var pName) ? pName : null,
                BranchID = o.BranchID,
                WarehouseID = o.WarehouseID,
                Quantity = o.Quantity,
                UnitPrice = o.UnitPrice,
                Notes = o.Notes
            }).ToList();

            return result;
        }

        // 2. GET: api/PurchaseOrders/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<PurchaseOrderDetailDto>> GetPurchaseOrder(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف أمر الشراء غير صالح." });
            }

            var order = await _context.PurchaseOrders.FindAsync(id);
            if (order == null)
            {
                return NotFound(new { message = $"أمر الشراء #{id} غير موجود." });
            }
            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin &&
                (!order.BranchID.HasValue ||
                 !await _branchAccess.CanAccessBranchAsync(HttpContext, order.BranchID.Value)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض أمر الشراء هذا." });
            }

            var supplier = await _context.Suppliers.FindAsync(order.SupplierID);
            var items = await _context.PurchaseOrderItems.Where(i => i.PurchaseOrderID == id).ToListAsync();

            string? productName = null;
            if (order.ProductID.HasValue)
            {
                var prd = await _context.Products.FindAsync(order.ProductID.Value);
                productName = prd?.ProductName;
            }

            return new PurchaseOrderDetailDto
            {
                PurchaseOrderID = order.PurchaseOrderID,
                OrderNumber = order.OrderNumber,
                SupplierID = order.SupplierID,
                SupplierName = supplier?.SupplierName ?? $"مورد #{order.SupplierID}",
                SupplierPhone = supplier?.Phone,
                OrderDate = order.OrderDate,
                TotalAmount = order.TotalAmount,
                Status = order.Status,
                ProductID = order.ProductID,
                ProductName = productName,
                BranchID = order.BranchID,
                WarehouseID = order.WarehouseID,
                Quantity = order.Quantity,
                UnitPrice = order.UnitPrice,
                Notes = order.Notes,
                Items = items
            };
        }

        // 3. POST: api/PurchaseOrders
        [HttpPost]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Warehouse)]
        public async Task<ActionResult<PurchaseOrder>> PostPurchaseOrder([FromBody] CreatePurchaseOrderRequest req)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (req.SupplierID <= 0)
            {
                return BadRequest(new { message = "يرجى تحديد المورد أولاً." });
            }

            var supplier = await _context.Suppliers.FindAsync(req.SupplierID);
            if (supplier == null)
            {
                return BadRequest(new { message = $"المورد ذو المعرّف #{req.SupplierID} غير موجود." });
            }

            var order = new PurchaseOrder
            {
                OrderNumber = string.IsNullOrWhiteSpace(req.OrderNumber) 
                    ? $"PO-{DateTime.Now:yyyyMMdd}-{Random.Shared.Next(100, 999)}" 
                    : req.OrderNumber.Trim(),
                SupplierID = req.SupplierID,
                OrderDate = req.OrderDate == default ? DateTime.Now : req.OrderDate,
                Status = string.IsNullOrWhiteSpace(req.Status) ? "Confirmed" : req.Status.Trim(),
                ProductID = req.ProductID,
                Quantity = req.Quantity,
                UnitPrice = req.UnitPrice,
                TotalAmount = req.TotalAmount,
                Notes = req.Notes
            };

            // Calculate TotalAmount if not supplied
            if (order.TotalAmount <= 0 && order.Quantity.HasValue && order.UnitPrice.HasValue)
            {
                order.TotalAmount = order.Quantity.Value * order.UnitPrice.Value;
            }

            // Automated Stock Sync:
            // "Creating a confirmed Purchase Order must automatically increase the StockQuantity of the corresponding products in the database."
            bool isConfirmed = string.Equals(order.Status, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(order.Status, "Received", StringComparison.OrdinalIgnoreCase);
            if (isConfirmed && order.TotalAmount <= 0m && req.Items != null)
            {
                order.TotalAmount = req.Items.Sum(item => item.Quantity * item.UnitPrice);
            }
            if (isConfirmed && order.TotalAmount <= 0m)
            {
                return BadRequest(new { message = "إجمالي أمر الشراء المؤكد يجب أن يكون أكبر من صفر." });
            }

            var destinationResolution = await ResolveDestinationWarehouseAsync(
                req.BranchID,
                req.WarehouseID,
                isConfirmed);
            if (destinationResolution.Error != null)
            {
                return destinationResolution.Error;
            }
            order.BranchID = destinationResolution.BranchId;
            order.WarehouseID = destinationResolution.WarehouseId;

            var purchaseLines = req.Items is { Count: > 0 }
                ? req.Items
                : order.ProductID.HasValue && order.Quantity.GetValueOrDefault() > 0
                    ? new List<PurchaseOrderItemRequest>
                    {
                        new()
                        {
                            ProductID = order.ProductID.Value,
                            Quantity = order.Quantity!.Value,
                            UnitPrice = order.UnitPrice ?? 0m
                        }
                    }
                    : new List<PurchaseOrderItemRequest>();

            foreach (var item in purchaseLines)
            {
                if (item.ProductID <= 0 || item.Quantity <= 0 ||
                    !await _context.Products.AnyAsync(product => product.ProductID == item.ProductID && product.IsActive))
                {
                    return BadRequest(new { message = "تحتوي بنود الشراء على صنف غير صالح أو كمية غير موجبة." });
                }
            }
            if (isConfirmed && purchaseLines.Count == 0)
            {
                return BadRequest(new { message = "يجب إضافة بند صنف قبل تأكيد أمر الشراء." });
            }

            var stockChanges = new List<string>();
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                _context.PurchaseOrders.Add(order);
                await _context.SaveChangesAsync();

                if (req.Items is { Count: > 0 })
                {
                    _context.PurchaseOrderItems.AddRange(req.Items.Select(item => new PurchaseOrderItem
                    {
                        PurchaseOrderID = order.PurchaseOrderID,
                        ProductID = item.ProductID,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice
                    }));
                    await _context.SaveChangesAsync();
                }

                if (isConfirmed)
                {
                    await ReceivePurchaseStockAsync(order, purchaseLines, stockChanges);
                    await _accountingService.PostPurchaseOrderAsync(
                        order,
                        supplier.SupplierName,
                        ErpRoles.ResolveActorName(HttpContext));
                }

                await transaction.CommitAsync();
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = ex.Message });
            }

            var stockDetails = stockChanges.Count > 0 
                ? $" | تم زيادة رصيد المخزون لـ: {string.Join(", ", stockChanges)}" 
                : "";

            await AuditHelper.LogAsync(
                _context,
                "CREATE",
                "PurchaseOrder",
                order.PurchaseOrderID.ToString(),
                $"تم إنشاء فاتورة مشتريات #{order.OrderNumber} بقيمة {order.TotalAmount:N2} ج.م (الحالة: {order.Status}){stockDetails}"
            );

            return CreatedAtAction(nameof(GetPurchaseOrder), new { id = order.PurchaseOrderID }, order);
        }

        // 4. PUT: api/PurchaseOrders/5 - Safe scalar update
        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Warehouse)]
        public async Task<IActionResult> PutPurchaseOrder(int id, [FromBody] UpdatePurchaseOrderRequest req)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف أمر الشراء غير صالح." });
            }

            var existing = await _context.PurchaseOrders.FindAsync(id);
            if (existing == null)
            {
                return NotFound(new { message = $"أمر الشراء #{id} غير موجود." });
            }
            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin &&
                (!existing.BranchID.HasValue ||
                 !await _branchAccess.CanAccessBranchAsync(HttpContext, existing.BranchID.Value)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بتعديل أمر الشراء هذا." });
            }

            var oldStatus = existing.Status;
            var newStatus = string.IsNullOrWhiteSpace(req.Status) ? existing.Status : req.Status.Trim();

            bool wasConfirmed = string.Equals(oldStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(oldStatus, "Received", StringComparison.OrdinalIgnoreCase);
            bool isNowConfirmed = string.Equals(newStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(newStatus, "Received", StringComparison.OrdinalIgnoreCase);
            if (wasConfirmed && !isNowConfirmed)
            {
                return BadRequest(new { message = "لا يمكن إلغاء أمر شراء مرحّل دون عكس القيد المحاسبي وحركة المخزون." });
            }
            if (wasConfirmed &&
                ((req.SupplierID > 0 && req.SupplierID != existing.SupplierID) ||
                 req.TotalAmount != existing.TotalAmount ||
                 (req.ProductID.HasValue && req.ProductID != existing.ProductID) ||
                 (req.Quantity.HasValue && req.Quantity != existing.Quantity) ||
                 (req.UnitPrice.HasValue && req.UnitPrice != existing.UnitPrice) ||
                 (req.BranchID.HasValue && req.BranchID != existing.BranchID) ||
                 (req.WarehouseID.HasValue && req.WarehouseID != existing.WarehouseID)))
            {
                return BadRequest(new { message = "لا يمكن تعديل بيانات مالية أو مخزنية لأمر شراء مرحّل." });
            }
            if (!wasConfirmed && isNowConfirmed && req.TotalAmount <= 0m && existing.TotalAmount <= 0m)
            {
                return BadRequest(new { message = "إجمالي أمر الشراء المؤكد يجب أن يكون أكبر من صفر." });
            }

            var destinationResolution = await ResolveDestinationWarehouseAsync(
                req.BranchID ?? existing.BranchID,
                req.WarehouseID ?? existing.WarehouseID,
                isNowConfirmed);
            if (destinationResolution.Error != null)
            {
                return destinationResolution.Error;
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                existing.SupplierID = req.SupplierID > 0 ? req.SupplierID : existing.SupplierID;
                existing.Status = newStatus;
                existing.TotalAmount = req.TotalAmount >= 0 ? req.TotalAmount : existing.TotalAmount;
                existing.Notes = req.Notes ?? existing.Notes;
                existing.BranchID = destinationResolution.BranchId;
                existing.WarehouseID = destinationResolution.WarehouseId;
                if (req.OrderDate != default) existing.OrderDate = req.OrderDate;
                if (req.ProductID.HasValue) existing.ProductID = req.ProductID;
                if (req.Quantity.HasValue) existing.Quantity = req.Quantity;
                if (req.UnitPrice.HasValue) existing.UnitPrice = req.UnitPrice;

                string syncNote = "";
                if (!wasConfirmed && isNowConfirmed)
                {
                    var purchaseLines = await _context.PurchaseOrderItems
                        .Where(item => item.PurchaseOrderID == existing.PurchaseOrderID)
                        .Select(item => new PurchaseOrderItemRequest
                        {
                            ProductID = item.ProductID,
                            Quantity = item.Quantity,
                            UnitPrice = item.UnitPrice
                        })
                        .ToListAsync();
                    if (purchaseLines.Count == 0 &&
                        existing.ProductID.HasValue &&
                        existing.Quantity.GetValueOrDefault() > 0)
                    {
                        purchaseLines.Add(new PurchaseOrderItemRequest
                        {
                            ProductID = existing.ProductID.Value,
                            Quantity = existing.Quantity!.Value,
                            UnitPrice = existing.UnitPrice ?? 0m
                        });
                    }
                    if (purchaseLines.Count == 0)
                    {
                        await transaction.RollbackAsync();
                        return BadRequest(new { message = "يجب إضافة بند صنف قبل تأكيد أمر الشراء." });
                    }

                    var stockChanges = new List<string>();
                    await ReceivePurchaseStockAsync(existing, purchaseLines, stockChanges);
                    syncNote = stockChanges.Count > 0
                        ? $" | تم استلام المخزون إلى المستودع #{existing.WarehouseID}: {string.Join(", ", stockChanges)}"
                        : "";
                }

                await _context.SaveChangesAsync();
                if (!wasConfirmed && isNowConfirmed)
                {
                    var supplier = await _context.Suppliers.FindAsync(existing.SupplierID);
                    if (supplier == null)
                    {
                        await transaction.RollbackAsync();
                        return BadRequest(new { message = $"المورد ذو المعرّف #{existing.SupplierID} غير موجود." });
                    }
                    await _accountingService.PostPurchaseOrderAsync(
                        existing,
                        supplier.SupplierName,
                        ErpRoles.ResolveActorName(HttpContext));
                }

                await transaction.CommitAsync();
                await AuditHelper.LogAsync(
                    _context,
                    "UPDATE",
                    "PurchaseOrder",
                    id.ToString(),
                    $"تم تعديل أمر الشراء #{existing.OrderNumber} (الحالة: {newStatus}){syncNote}"
                );

                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = ex.Message });
            }
        }

        // 5. DELETE: api/PurchaseOrders/5
        [HttpDelete("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> DeletePurchaseOrder(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف أمر الشراء غير صالح." });
            }

            var order = await _context.PurchaseOrders.FindAsync(id);
            if (order == null)
            {
                return NotFound(new { message = $"أمر الشراء #{id} غير موجود." });
            }
            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin &&
                (!order.BranchID.HasValue ||
                 !await _branchAccess.CanAccessBranchAsync(HttpContext, order.BranchID.Value)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بحذف أمر الشراء هذا." });
            }
            if (string.Equals(order.Status, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(order.Status, "Received", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { message = "لا يمكن حذف أمر شراء مرحّل محاسبياً أو مخزنياً." });
            }

            // Remove child items
            var items = await _context.PurchaseOrderItems.Where(i => i.PurchaseOrderID == id).ToListAsync();
            if (items.Count > 0)
            {
                _context.PurchaseOrderItems.RemoveRange(items);
            }

            _context.PurchaseOrders.Remove(order);
            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "DELETE",
                "PurchaseOrder",
                id.ToString(),
                $"تم حذف أمر الشراء #{order.OrderNumber} ومحتوياته."
            );

            return NoContent();
        }

        private async Task<(int? BranchId, int? WarehouseId, ActionResult? Error)> ResolveDestinationWarehouseAsync(
            int? requestedBranchId,
            int? requestedWarehouseId,
            bool required)
        {
            var branchId = ErpBranch.ResolveBranchId(HttpContext, requestedBranchId);
            if (!branchId.HasValue && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                if (accessibleBranchIds.Count == 0)
                {
                    return (null, null, StatusCode(StatusCodes.Status403Forbidden, new { message = "لا يوجد لديك فرع نشط ومصرح به." }));
                }
                if (accessibleBranchIds.Count > 1)
                {
                    return (null, null, BadRequest(new { message = "يرجى اختيار الفرع لأمر الشراء." }));
                }
                branchId = accessibleBranchIds[0];
            }

            if (branchId.HasValue)
            {
                if (!await _context.Branches.AnyAsync(branch => branch.BranchID == branchId.Value && branch.IsActive))
                {
                    return (null, null, BadRequest(new { message = "الفرع المحدد غير موجود أو غير نشط." }));
                }
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, branchId.Value))
                {
                    return (null, null, StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإدارة مشتريات هذا الفرع." }));
                }
            }

            Warehouse? warehouse = null;
            if (requestedWarehouseId.HasValue)
            {
                warehouse = await _context.Warehouses.FindAsync(requestedWarehouseId.Value);
                if (warehouse == null)
                {
                    return (null, null, BadRequest(new { message = "المستودع المحدد غير موجود." }));
                }
            }
            else if (branchId.HasValue)
            {
                var branchWarehouses = await _context.Warehouses
                    .Where(item => item.BranchID == branchId.Value)
                    .OrderBy(item => item.WarehouseID)
                    .Take(2)
                    .ToListAsync();
                if (branchWarehouses.Count == 1)
                {
                    warehouse = branchWarehouses[0];
                }
                else if (required)
                {
                    return (null, null, BadRequest(new { message = "يجب تحديد المستودع لاستلام أمر الشراء." }));
                }
            }

            if (warehouse != null)
            {
                if (!warehouse.BranchID.HasValue)
                {
                    return (null, null, BadRequest(new { message = "يجب ربط المستودع بفرع قبل استلام المشتريات." }));
                }
                if (branchId.HasValue && warehouse.BranchID.Value != branchId.Value)
                {
                    return (null, null, BadRequest(new { message = "المستودع لا يتبع الفرع المحدد." }));
                }
                branchId ??= warehouse.BranchID;
            }

            if (required && warehouse == null)
            {
                return (null, null, BadRequest(new { message = "يجب تحديد مستودع مرتبط بفرع قبل تأكيد أمر الشراء." }));
            }

            if (branchId.HasValue)
            {
                if (!await _context.Branches.AnyAsync(branch => branch.BranchID == branchId.Value && branch.IsActive))
                {
                    return (null, null, BadRequest(new { message = "الفرع المحدد غير موجود أو غير نشط." }));
                }
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, branchId.Value))
                {
                    return (null, null, StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإدارة مشتريات هذا الفرع." }));
                }
            }

            return (branchId, warehouse?.WarehouseID, null);
        }

        private async Task ReceivePurchaseStockAsync(
            PurchaseOrder order,
            IReadOnlyCollection<PurchaseOrderItemRequest> purchaseLines,
            ICollection<string> stockChanges)
        {
            if (!order.WarehouseID.HasValue)
            {
                throw new InvalidOperationException("لم يتم تحديد مستودع لاستلام أمر الشراء.");
            }

            var movements = new List<StockMovement>();
            foreach (var line in purchaseLines)
            {
                if (line.Quantity <= 0)
                {
                    throw new InvalidOperationException("كمية بند الشراء يجب أن تكون أكبر من صفر.");
                }

                var product = await _context.Products
                    .FirstOrDefaultAsync(item => item.ProductID == line.ProductID && item.IsActive);
                if (product == null)
                {
                    throw new InvalidOperationException($"الصنف #{line.ProductID} غير موجود أو غير نشط.");
                }
                if (line.Quantity > int.MaxValue - product.StockQuantity)
                {
                    throw new InvalidOperationException($"كمية الاستلام تتجاوز الحد الأقصى لمخزون الصنف '{product.ProductName}'.");
                }

                var stock = await _context.ProductStock.FirstOrDefaultAsync(item =>
                    item.ProductID == line.ProductID && item.WarehouseID == order.WarehouseID.Value);
                if (stock == null)
                {
                    stock = new ProductStock
                    {
                        ProductID = line.ProductID,
                        WarehouseID = order.WarehouseID.Value,
                        QuantityOnHand = 0m,
                        QuantityReserved = 0m
                    };
                    _context.ProductStock.Add(stock);
                }
                stock.QuantityOnHand += line.Quantity;
                product.StockQuantity += line.Quantity;
                stockChanges.Add($"{product.ProductName} (+{line.Quantity})");

                movements.Add(new StockMovement
                {
                    ProductID = line.ProductID,
                    MovementType = "StockIn",
                    DestinationWarehouseID = order.WarehouseID,
                    Quantity = line.Quantity,
                    Reference = order.OrderNumber,
                    Reason = "Purchase order receipt",
                    CreatedBy = ErpRoles.ResolveActorName(HttpContext)
                });
            }

            _context.StockMovements.AddRange(movements);
            await _context.SaveChangesAsync();
            _context.AuditLogs.AddRange(movements.Select(movement => new AuditLog
            {
                Action = "STOCKIN",
                EntityName = "StockMovement",
                EntityID = movement.StockMovementID.ToString(),
                Timestamp = movement.CreatedAt,
                PerformedBy = movement.CreatedBy,
                Details = $"Purchase receipt {order.OrderNumber}: product #{movement.ProductID}, quantity {movement.Quantity}, warehouse #{order.WarehouseID}."
            }));
            await _context.SaveChangesAsync();
        }
    }

    public class CreatePurchaseOrderRequest
    {
        public string? OrderNumber { get; set; }
        public int SupplierID { get; set; }
        public DateTime OrderDate { get; set; } = DateTime.Now;
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = "Confirmed";
        public int? ProductID { get; set; }
        public int? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? Notes { get; set; }
        public int? BranchID { get; set; }
        public int? WarehouseID { get; set; }
        public List<PurchaseOrderItemRequest>? Items { get; set; }
    }

    public class PurchaseOrderItemRequest
    {
        public int ProductID { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
    }

    public class UpdatePurchaseOrderRequest
    {
        public int SupplierID { get; set; }
        public DateTime OrderDate { get; set; }
        public decimal TotalAmount { get; set; }
        public string? Status { get; set; }
        public int? ProductID { get; set; }
        public int? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? Notes { get; set; }
        public int? BranchID { get; set; }
        public int? WarehouseID { get; set; }
    }

    public class PurchaseOrderResponseDto
    {
        public int PurchaseOrderID { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int SupplierID { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = "Confirmed";
        public int? ProductID { get; set; }
        public string? ProductName { get; set; }
        public int? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? Notes { get; set; }
        public int? BranchID { get; set; }
        public int? WarehouseID { get; set; }
    }

    public class PurchaseOrderDetailDto : PurchaseOrderResponseDto
    {
        public string? SupplierPhone { get; set; }
        public List<PurchaseOrderItem> Items { get; set; } = new();
    }
}
