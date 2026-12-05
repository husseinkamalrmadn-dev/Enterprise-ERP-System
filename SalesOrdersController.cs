using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.Warehouse, ErpRoles.User)]
    public class SalesOrdersController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAccountingService _accountingService;
        private readonly BranchAccessService _branchAccess;
        private readonly PricingMatrixService _pricingMatrix;

        public SalesOrdersController(
            AppDbContext context,
            IAccountingService accountingService,
            BranchAccessService branchAccess,
            PricingMatrixService pricingMatrix)
        {
            _context = context;
            _accountingService = accountingService;
            _branchAccess = branchAccess;
            _pricingMatrix = pricingMatrix;
        }

        // 1. GET: api/SalesOrders
        [HttpGet]
        public async Task<ActionResult<IEnumerable<SalesOrder>>> GetSalesOrders(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? status = null,
            [FromQuery] string? search = null,
            [FromQuery] int? branchId = null)
        {
            var query = _context.SalesOrders
                .AsNoTracking()
                .Include(o => o.Salesman)
                .AsQueryable();
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            if (effectiveBranchId.HasValue)
            {
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض أوامر بيع هذا الفرع." });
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
                query = query.Where(o => o.OrderDate >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                var eod = endDate.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(o => o.OrderDate <= eod);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                var st = status.Trim().ToLower();
                query = query.Where(o => o.Status.ToLower() == st);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(o =>
                    o.OrderNumber.ToLower().Contains(s) ||
                    o.CustomerID.ToString().Contains(s));
            }

            var orders = await query.OrderByDescending(o => o.OrderID).ToListAsync();
            var orderIds = orders.Select(o => o.OrderID).ToList();
            if (orderIds.Count > 0)
            {
                var allItems = await _context.SalesOrderItems
                    .AsNoTracking()
                    .Where(i => orderIds.Contains(i.OrderID))
                    .ToListAsync();
                var itemLookup = allItems.GroupBy(i => i.OrderID).ToDictionary(g => g.Key, g => g.ToList());
                foreach (var ord in orders)
                {
                    if (itemLookup.TryGetValue(ord.OrderID, out var items))
                    {
                        ord.Items = items;
                    }
                }
            }

            return orders;
        }

        // 2. GET: api/SalesOrders/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<SalesOrder>> GetSalesOrder(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف أمر البيع غير صالح." });
            }

            var order = await _context.SalesOrders
                .AsNoTracking()
                .Include(o => o.Salesman)
                .FirstOrDefaultAsync(o => o.OrderID == id);
            if (order == null)
            {
                return NotFound(new { message = $"أمر البيع #{id} غير موجود." });
            }
            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin &&
                (!order.BranchID.HasValue ||
                 !await _branchAccess.CanAccessBranchAsync(HttpContext, order.BranchID.Value)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض أمر البيع هذا." });
            }

            order.Items = await _context.SalesOrderItems
                .AsNoTracking()
                .Where(i => i.OrderID == id)
                .ToListAsync();

            return order;
        }

        // 3. POST: api/SalesOrders
        [HttpPost]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.User)]
        public async Task<ActionResult<SalesOrder>> PostSalesOrder([FromBody] SalesOrderUpsertDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (dto.CustomerID <= 0 || !await _context.Customers.AnyAsync(c => c.CustomerID == dto.CustomerID))
            {
                return BadRequest(new { message = $"العميل ذو المعرّف #{dto.CustomerID} غير موجود." });
            }

            if (dto.SalesmanId.HasValue && dto.SalesmanId.Value > 0)
            {
                var salesmanExists = await _context.AppUsers.AnyAsync(u => u.Id == dto.SalesmanId.Value && u.IsActive);
                if (!salesmanExists)
                {
                    return BadRequest(new { message = $"مندوب المبيعات #{dto.SalesmanId.Value} غير موجود أو غير نشط." });
                }
            }

            var currencyCheck = PricingEngine.ResolveCurrency(dto.CurrencyCode, dto.ExchangeRate);
            if (!currencyCheck.IsValid)
            {
                return BadRequest(new { message = currencyCheck.ErrorMessage });
            }

            var branchResolution = await ResolveOrderBranchAsync(dto.BranchID);
            if (branchResolution.Error != null)
            {
                return branchResolution.Error;
            }
            var effectiveBranchId = branchResolution.BranchId;

            var activeRole = ErpRoles.ResolveRole(HttpContext);
            var resolvedItems = new List<SalesOrderItem>();
            decimal totalAmount = dto.TotalAmount;
            decimal taxRate = Math.Max(0m, dto.TaxRate);
            decimal taxAmount = 0m;

            if (dto.Items != null && dto.Items.Count > 0)
            {
                var productIds = dto.Items.Select(x => x.ProductID).Distinct().ToList();
                var products = await _context.Products
                    .AsNoTracking()
                    .Where(p => productIds.Contains(p.ProductID))
                    .ToDictionaryAsync(p => p.ProductID);
                var priceOverrides = await _pricingMatrix.GetEffectivePricesAsync(
                    productIds,
                    dto.CustomerID,
                    effectiveBranchId,
                    currencyCheck.CurrencyCode,
                    currencyCheck.ExchangeRate);

                decimal subTotal = 0m;
                foreach (var itemDto in dto.Items)
                {
                    if (!products.TryGetValue(itemDto.ProductID, out var prod))
                    {
                        return BadRequest(new { message = $"المنتج #{itemDto.ProductID} غير موجود." });
                    }
                    if (itemDto.Quantity <= 0m)
                    {
                        return BadRequest(new { message = "كمية البند يجب أن تكون أكبر من صفر." });
                    }

                    var priceRes = PricingEngine.ResolveLinePrice(
                        prod,
                        itemDto.PriceTierUsed,
                        itemDto.UnitPrice,
                        activeRole,
                        dto.AllowMinPriceOverride,
                        priceOverrides.TryGetValue(
                            (itemDto.ProductID, PricingEngine.NormalizePriceTier(itemDto.PriceTierUsed).ToUpperInvariant()),
                            out var matrixPrice)
                            ? matrixPrice
                            : null);

                    if (!priceRes.IsValid)
                    {
                        return BadRequest(new
                        {
                            code = priceRes.ErrorCode,
                            message = priceRes.ErrorMessage,
                            minAllowedPrice = priceRes.MinAllowedPrice,
                            attemptedPrice = priceRes.AttemptedPrice
                        });
                    }

                    var discount = Math.Max(0m, itemDto.Discount);
                    var lineNet = Math.Max(0m, (priceRes.UnitPrice * itemDto.Quantity) - discount);
                    var lineProfit = PricingEngine.CalculateLineProfit(priceRes.UnitPrice, priceRes.UnitCostAtSale, itemDto.Quantity);

                    subTotal += lineNet;
                    resolvedItems.Add(new SalesOrderItem
                    {
                        ProductID = itemDto.ProductID,
                        Quantity = itemDto.Quantity,
                        UnitPrice = priceRes.UnitPrice,
                        Discount = discount,
                        PriceTierUsed = priceRes.PriceTierUsed,
                        UnitCostAtSale = priceRes.UnitCostAtSale,
                        LineProfit = lineProfit
                    });
                }

                taxAmount = Math.Round(subTotal * (taxRate / 100m), 3, MidpointRounding.AwayFromZero);
                totalAmount = Math.Round(subTotal + taxAmount, 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                taxAmount = dto.TaxAmount > 0m
                    ? Math.Round(dto.TaxAmount, 3, MidpointRounding.AwayFromZero)
                    : Math.Round(totalAmount * (taxRate / 100m), 3, MidpointRounding.AwayFromZero);
                if (dto.TaxAmount == 0m && taxRate > 0m)
                {
                    totalAmount = Math.Round(totalAmount + taxAmount, 2, MidpointRounding.AwayFromZero);
                }
            }

            var baseTotal = PricingEngine.ConvertToBaseKwd(totalAmount, currencyCheck.ExchangeRate);

            var salesOrder = new SalesOrder
            {
                OrderNumber = string.IsNullOrWhiteSpace(dto.OrderNumber)
                    ? $"ORD-{DateTime.Now:yyyyMMdd}-{Random.Shared.Next(100, 999)}"
                    : dto.OrderNumber.Trim(),
                CustomerID = dto.CustomerID,
                BranchID = effectiveBranchId,
                OrderDate = dto.OrderDate == default ? DateTime.Now : dto.OrderDate,
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "Confirmed" : dto.Status.Trim(),
                TotalAmount = totalAmount,
                SalesmanId = dto.SalesmanId > 0 ? dto.SalesmanId : ErpRoles.ResolveUserId(HttpContext),
                CurrencyCode = currencyCheck.CurrencyCode,
                ExchangeRate = currencyCheck.ExchangeRate,
                TaxRate = taxRate,
                TaxAmount = taxAmount,
                BaseCurrencyTotal = baseTotal
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.SalesOrders.Add(salesOrder);
                await _context.SaveChangesAsync();

                if (resolvedItems.Count > 0)
                {
                    foreach (var line in resolvedItems)
                    {
                        line.OrderID = salesOrder.OrderID;
                    }
                    _context.SalesOrderItems.AddRange(resolvedItems);
                    await _context.SaveChangesAsync();
                    salesOrder.Items = resolvedItems;
                }

                // Automatic Journal Entry for confirmed sales
                if (string.Equals(salesOrder.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
                {
                    await _accountingService.PostSalesOrderAsync(
                        salesOrder,
                        ErpRoles.ResolveActorName(HttpContext));
                }

                await AuditHelper.LogAsync(
                    _context,
                    "CREATE",
                    "SalesOrder",
                    salesOrder.OrderID.ToString(),
                    $"تم إنشاء أمر بيع جديد #{salesOrder.OrderNumber} للعميل #{salesOrder.CustomerID} بقيمة {salesOrder.TotalAmount:N3} {salesOrder.CurrencyCode} (المعادل: {salesOrder.BaseCurrencyTotal:N3} KWD)",
                    ErpRoles.ResolveActorName(HttpContext)
                );

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = ex.Message });
            }

            return CreatedAtAction(nameof(GetSalesOrder), new { id = salesOrder.OrderID }, salesOrder);
        }

        // 4. PUT: api/SalesOrders/5
        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.User)]
        public async Task<IActionResult> PutSalesOrder(int id, [FromBody] SalesOrderUpsertDto dto)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف أمر البيع غير صالح." });
            }

            var existing = await _context.SalesOrders.FindAsync(id);
            if (existing == null)
            {
                return NotFound(new { message = $"أمر البيع #{id} غير موجود." });
            }
            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin &&
                (!existing.BranchID.HasValue ||
                 !await _branchAccess.CanAccessBranchAsync(HttpContext, existing.BranchID.Value)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بتعديل أمر البيع هذا." });
            }
            if (string.Equals(existing.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { message = "لا يمكن تعديل أمر بيع مرحّل محاسبياً؛ أنشئ مستند تصحيح بدلاً من تعديل القيد الأصلي." });
            }
            var oldStatus = existing.Status;

            if (dto.CustomerID > 0 && dto.CustomerID != existing.CustomerID)
            {
                if (!await _context.Customers.AnyAsync(c => c.CustomerID == dto.CustomerID))
                {
                    return BadRequest(new { message = $"العميل ذو المعرّف #{dto.CustomerID} غير موجود." });
                }
                existing.CustomerID = dto.CustomerID;
            }

            if (dto.SalesmanId.HasValue)
            {
                if (dto.SalesmanId.Value > 0)
                {
                    var salesmanExists = await _context.AppUsers.AnyAsync(u => u.Id == dto.SalesmanId.Value && u.IsActive);
                    if (!salesmanExists)
                    {
                        return BadRequest(new { message = $"مندوب المبيعات #{dto.SalesmanId.Value} غير موجود أو غير نشط." });
                    }
                    existing.SalesmanId = dto.SalesmanId.Value;
                }
                else
                {
                    existing.SalesmanId = null;
                }
            }

            var currencyCheck = PricingEngine.ResolveCurrency(
                string.IsNullOrWhiteSpace(dto.CurrencyCode) ? existing.CurrencyCode : dto.CurrencyCode,
                dto.ExchangeRate ?? existing.ExchangeRate);
            if (!currencyCheck.IsValid)
            {
                return BadRequest(new { message = currencyCheck.ErrorMessage });
            }

            var branchResolution = await ResolveOrderBranchAsync(dto.BranchID ?? existing.BranchID);
            if (branchResolution.Error != null)
            {
                return branchResolution.Error;
            }
            var effectiveBranchId = branchResolution.BranchId;

            var activeRole = ErpRoles.ResolveRole(HttpContext);
            var taxRate = dto.TaxRate >= 0m ? dto.TaxRate : existing.TaxRate;
            decimal totalAmount = dto.TotalAmount > 0m ? dto.TotalAmount : existing.TotalAmount;
            decimal taxAmount = dto.TaxAmount;

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                if (dto.Items != null && dto.Items.Count > 0)
                {
                    var productIds = dto.Items.Select(x => x.ProductID).Distinct().ToList();
                    var products = await _context.Products
                        .AsNoTracking()
                        .Where(p => productIds.Contains(p.ProductID))
                        .ToDictionaryAsync(p => p.ProductID);
                    var priceOverrides = await _pricingMatrix.GetEffectivePricesAsync(
                        productIds,
                        existing.CustomerID,
                        effectiveBranchId,
                        currencyCheck.CurrencyCode,
                        currencyCheck.ExchangeRate);

                    var newItems = new List<SalesOrderItem>();
                    decimal subTotal = 0m;
                    foreach (var itemDto in dto.Items)
                    {
                        if (!products.TryGetValue(itemDto.ProductID, out var prod))
                        {
                            await transaction.RollbackAsync();
                            return BadRequest(new { message = $"المنتج #{itemDto.ProductID} غير موجود." });
                        }
                        if (itemDto.Quantity <= 0m)
                        {
                            await transaction.RollbackAsync();
                            return BadRequest(new { message = "كمية البند يجب أن تكون أكبر من صفر." });
                        }

                        var priceRes = PricingEngine.ResolveLinePrice(
                            prod,
                            itemDto.PriceTierUsed,
                            itemDto.UnitPrice,
                            activeRole,
                            dto.AllowMinPriceOverride,
                            priceOverrides.TryGetValue(
                                (itemDto.ProductID, PricingEngine.NormalizePriceTier(itemDto.PriceTierUsed).ToUpperInvariant()),
                                out var matrixPrice)
                                ? matrixPrice
                                : null);

                        if (!priceRes.IsValid)
                        {
                            await transaction.RollbackAsync();
                            return BadRequest(new
                            {
                                code = priceRes.ErrorCode,
                                message = priceRes.ErrorMessage,
                                minAllowedPrice = priceRes.MinAllowedPrice,
                                attemptedPrice = priceRes.AttemptedPrice
                            });
                        }

                        var discount = Math.Max(0m, itemDto.Discount);
                        var lineNet = Math.Max(0m, (priceRes.UnitPrice * itemDto.Quantity) - discount);
                        var lineProfit = PricingEngine.CalculateLineProfit(priceRes.UnitPrice, priceRes.UnitCostAtSale, itemDto.Quantity);

                        subTotal += lineNet;
                        newItems.Add(new SalesOrderItem
                        {
                            OrderID = id,
                            ProductID = itemDto.ProductID,
                            Quantity = itemDto.Quantity,
                            UnitPrice = priceRes.UnitPrice,
                            Discount = discount,
                            PriceTierUsed = priceRes.PriceTierUsed,
                            UnitCostAtSale = priceRes.UnitCostAtSale,
                            LineProfit = lineProfit
                        });
                    }

                    var oldItems = await _context.SalesOrderItems.Where(i => i.OrderID == id).ToListAsync();
                    if (oldItems.Count > 0)
                    {
                        _context.SalesOrderItems.RemoveRange(oldItems);
                    }
                    _context.SalesOrderItems.AddRange(newItems);

                    taxAmount = Math.Round(subTotal * (taxRate / 100m), 3, MidpointRounding.AwayFromZero);
                    totalAmount = Math.Round(subTotal + taxAmount, 2, MidpointRounding.AwayFromZero);
                }
                else if (taxAmount == 0m && taxRate > 0m)
                {
                    taxAmount = Math.Round(totalAmount * (taxRate / 100m), 3, MidpointRounding.AwayFromZero);
                }

                existing.OrderDate = dto.OrderDate == default ? existing.OrderDate : dto.OrderDate;
                existing.OrderNumber = string.IsNullOrWhiteSpace(dto.OrderNumber) ? existing.OrderNumber : dto.OrderNumber.Trim();
                existing.BranchID = effectiveBranchId;
                existing.Status = string.IsNullOrWhiteSpace(dto.Status) ? existing.Status : dto.Status.Trim();
                existing.CurrencyCode = currencyCheck.CurrencyCode;
                existing.ExchangeRate = currencyCheck.ExchangeRate;
                existing.TaxRate = taxRate;
                existing.TaxAmount = taxAmount;
                existing.TotalAmount = totalAmount;
                existing.BaseCurrencyTotal = PricingEngine.ConvertToBaseKwd(totalAmount, currencyCheck.ExchangeRate);

                await _context.SaveChangesAsync();
                if (!string.Equals(oldStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(existing.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
                {
                    await _accountingService.PostSalesOrderAsync(
                        existing,
                        ErpRoles.ResolveActorName(HttpContext));
                }

                await AuditHelper.LogAsync(
                    _context,
                    "UPDATE",
                    "SalesOrder",
                    id.ToString(),
                    $"تم تحديث أمر البيع #{existing.OrderNumber} ({existing.TotalAmount:N3} {existing.CurrencyCode}، المعادل: {existing.BaseCurrencyTotal:N3} KWD)",
                    ErpRoles.ResolveActorName(HttpContext)
                );

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = ex.Message });
            }

            return NoContent();
        }

        // 5. DELETE: api/SalesOrders/5
        [HttpDelete("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<IActionResult> DeleteSalesOrder(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف أمر البيع غير صالح." });
            }

            var order = await _context.SalesOrders.FindAsync(id);
            if (order == null)
            {
                return NotFound(new { message = $"أمر البيع #{id} غير موجود." });
            }
            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin &&
                (!order.BranchID.HasValue ||
                 !await _branchAccess.CanAccessBranchAsync(HttpContext, order.BranchID.Value)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بحذف أمر البيع هذا." });
            }
            if (string.Equals(order.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { message = "لا يمكن حذف أمر بيع مرحّل محاسبياً. استخدم إجراء الإلغاء أو مستند التصحيح للحفاظ على سجل التدقيق." });
            }

            var orderItems = await _context.SalesOrderItems.Where(i => i.OrderID == id).ToListAsync();
            if (orderItems.Count > 0)
            {
                _context.SalesOrderItems.RemoveRange(orderItems);
            }

            _context.SalesOrders.Remove(order);
            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "DELETE",
                "SalesOrder",
                id.ToString(),
                $"تم حذف أمر البيع #{order.OrderNumber}",
                ErpRoles.ResolveActorName(HttpContext)
            );

            return NoContent();
        }

        private async Task<(int? BranchId, ActionResult? Error)> ResolveOrderBranchAsync(int? requestedBranchId)
        {
            var branchId = ErpBranch.ResolveBranchId(HttpContext, requestedBranchId);
            if (!branchId.HasValue && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                if (accessibleBranchIds.Count == 0)
                {
                    return (null, StatusCode(StatusCodes.Status403Forbidden, new { message = "لا يوجد لديك فرع نشط ومصرح به." }));
                }
                if (accessibleBranchIds.Count > 1)
                {
                    return (null, BadRequest(new { message = "يرجى اختيار الفرع لأمر البيع." }));
                }
                branchId = accessibleBranchIds[0];
            }

            if (branchId.HasValue)
            {
                if (!await _context.Branches.AnyAsync(branch => branch.BranchID == branchId.Value && branch.IsActive))
                {
                    return (null, BadRequest(new { message = "الفرع المحدد غير موجود أو غير نشط." }));
                }
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, branchId.Value))
                {
                    return (null, StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك باستخدام هذا الفرع." }));
                }
            }

            return (branchId, null);
        }
    }

    public sealed class SalesOrderUpsertDto
    {
        public int OrderID { get; set; }
        public string? OrderNumber { get; set; }
        public int CustomerID { get; set; }
        public int? BranchID { get; set; }
        public DateTime OrderDate { get; set; } = DateTime.Now;
        public string? Status { get; set; }
        public decimal TotalAmount { get; set; }
        public int? SalesmanId { get; set; }
        public string? CurrencyCode { get; set; }
        public decimal? ExchangeRate { get; set; }
        public decimal TaxRate { get; set; }
        public decimal TaxAmount { get; set; }
        public bool AllowMinPriceOverride { get; set; }
        public List<SalesOrderItemInputDto>? Items { get; set; }
    }

    public sealed class SalesOrderItemInputDto
    {
        public int ProductID { get; set; }
        public decimal Quantity { get; set; }
        public string? PriceTierUsed { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Discount { get; set; }
    }
}
