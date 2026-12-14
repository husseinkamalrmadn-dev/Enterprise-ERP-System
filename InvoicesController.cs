using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using System.Data;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireInvoiceBranchAccess]
    public class InvoicesController : ControllerBase
    {
        private static readonly HashSet<string> ValidDocumentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "Quotation", "SalesOrder", "Invoice", "CreditNote"
        };

        private readonly AppDbContext _context;
        private readonly IAccountingService _accountingService;
        private readonly BranchAccessService _branchAccess;
        private readonly PricingMatrixService _pricingMatrix;

        public InvoicesController(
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

        // 1. GET: api/Invoices
        [HttpGet]
        public async Task<ActionResult<IEnumerable<InvoiceSummaryDto>>> GetInvoices(
            [FromQuery] string? documentType = null,
            [FromQuery] string? status = null,
            [FromQuery] int? customerId = null,
            [FromQuery] int? warehouseId = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? search = null,
            [FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);

            var query = _context.Invoices
                .AsNoTracking()
                .Include(i => i.Customer)
                .Include(i => i.Warehouse)
                .Include(i => i.CostCenter)
                .Include(i => i.Salesman)
                .Include(i => i.Items)
                .AsQueryable();

            if (effectiveBranchId.HasValue)
            {
                query = query.Where(i => i.BranchID == effectiveBranchId.Value);
            }
            else if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                query = query.Where(invoice => invoice.BranchID.HasValue && accessibleBranchIds.Contains(invoice.BranchID.Value));
            }

            if (!string.IsNullOrWhiteSpace(documentType))
            {
                var dt = documentType.Trim().ToLower();
                query = query.Where(i => i.DocumentType.ToLower() == dt);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                var st = NormalizeStatus(status).ToLower();
                if (st == "voided/returned")
                {
                    query = query.Where(i => i.Status.ToLower() == "voided/returned" || i.Status.ToLower() == "returned");
                }
                else
                {
                    query = query.Where(i => i.Status.ToLower() == st);
                }
            }

            if (customerId.HasValue && customerId > 0)
            {
                query = query.Where(i => i.CustomerID == customerId.Value);
            }

            if (warehouseId.HasValue && warehouseId > 0)
            {
                query = query.Where(i => i.WarehouseID == warehouseId.Value);
            }

            if (startDate.HasValue)
            {
                query = query.Where(i => i.IssueDate >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                var eod = endDate.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(i => i.IssueDate <= eod);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(i =>
                    i.InvoiceNumber.ToLower().Contains(s) ||
                    (i.ReferenceNumber != null && i.ReferenceNumber.ToLower().Contains(s)) ||
                    (i.Customer != null && i.Customer.CustomerName.ToLower().Contains(s)));
            }

            var rawInvoices = await query
                .OrderByDescending(i => i.IssueDate)
                .ThenByDescending(i => i.InvoiceID)
                .ToListAsync();

            var callerRole = ErpRoles.ResolveRole(HttpContext);
            var canViewMargins = ErpRoles.IsPrivilegedMarginViewer(callerRole);

            var list = rawInvoices.Select(i =>
            {
                var rate = i.ExchangeRate > 0m ? i.ExchangeRate : 1m;
                var totalCost = Math.Round(i.Items.Sum(x => x.Quantity * (x.UnitCostAtSale > 0m ? x.UnitCostAtSale : x.CostPrice)), 3);
                var netSalesBase = Math.Max(0m, (i.SubTotal - i.TotalDiscount) * rate);
                var profit = Math.Round(netSalesBase - totalCost, 3);
                var totalLineProfit = Math.Round(i.Items.Sum(x => x.LineProfit), 3);
                var marginPct = netSalesBase > 0 ? Math.Round((profit / netSalesBase) * 100m, 2) : 0m;

                return new InvoiceSummaryDto
                {
                    InvoiceID = i.InvoiceID,
                    InvoiceNumber = i.InvoiceNumber,
                    DocumentType = i.DocumentType,
                    ReferenceNumber = i.ReferenceNumber,
                    CustomerID = i.CustomerID,
                    CustomerName = i.Customer != null ? i.Customer.CustomerName : "عميل نقدي",
                    CustomerTier = i.Customer != null ? i.Customer.CustomerTier : "Retail",
                    CustomerTaxNumber = i.CustomerTaxNumber ?? i.Customer?.TaxNumber,
                    BranchID = i.BranchID,
                    WarehouseID = i.WarehouseID,
                    WarehouseName = i.Warehouse != null ? i.Warehouse.WarehouseName : "المستودع الرئيسي",
                    CostCenterName = i.CostCenter != null ? i.CostCenter.Name : null,
                    SalesmanId = i.SalesmanId,
                    SalesmanName = i.Salesman != null ? i.Salesman.FullName : i.CreatedBy,
                    CurrencyCode = string.IsNullOrWhiteSpace(i.CurrencyCode) ? "KWD" : i.CurrencyCode,
                    ExchangeRate = rate,
                    TaxRate = i.TaxRate,
                    TaxAmount = i.TaxAmount > 0m ? i.TaxAmount : i.TotalTax,
                    BaseCurrencyTotal = i.BaseCurrencyTotal > 0m ? i.BaseCurrencyTotal : Math.Round(i.GrandTotal * rate, 3),
                    IssueDate = i.IssueDate,
                    DueDate = i.DueDate,
                    PaymentTerms = i.PaymentTerms,
                    Status = i.Status,
                    SubTotal = i.SubTotal,
                    TotalDiscount = i.TotalDiscount,
                    TotalTax = i.TotalTax,
                    GrandTotal = i.GrandTotal,
                    PaidAmount = i.PaidAmount,
                    RemainingBalance = i.RemainingBalance,
                    TotalCost = canViewMargins ? totalCost : 0m,
                    EstimatedProfit = canViewMargins ? profit : 0m,
                    TotalLineProfit = canViewMargins ? totalLineProfit : 0m,
                    ProfitMarginPercent = canViewMargins ? marginPct : 0m,
                    ItemsCount = i.Items.Count
                };
            }).ToList();

            return Ok(list);
        }

        // 2. GET: api/Invoices/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Invoice>> GetInvoice(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الفاتورة غير صالح." });
            }

            var invoice = await _context.Invoices
                .AsNoTracking()
                .Include(i => i.Customer)
                .Include(i => i.Warehouse)
                .Include(i => i.CostCenter)
                .Include(i => i.Salesman)
                .Include(i => i.RelatedInvoice)
                .Include(i => i.Items)
                    .ThenInclude(ii => ii.Product)
                .FirstOrDefaultAsync(i => i.InvoiceID == id);

            if (invoice == null)
            {
                return NotFound(new { message = $"المستند / الفاتورة #{id} غير موجود." });
            }

            return Ok(invoice);
        }

        // 2b. GET: api/Invoices/5/Insights - Available Stock, Profit Margin & Customer Credit Insights
        [HttpGet("{id:int}/Insights")]
        public async Task<ActionResult<object>> GetInvoiceInsights(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الفاتورة غير صالح." });
            }

            var invoice = await _context.Invoices
                .AsNoTracking()
                .Include(i => i.Customer)
                .Include(i => i.Warehouse)
                .Include(i => i.Items)
                    .ThenInclude(ii => ii.Product)
                .FirstOrDefaultAsync(i => i.InvoiceID == id);

            if (invoice == null)
            {
                return NotFound(new { message = $"المستند #{id} غير موجود." });
            }

            var productIds = invoice.Items.Select(i => i.ProductID).Distinct().ToList();
            var stockMap = await _context.ProductStock
                .AsNoTracking()
                .Where(ps => ps.WarehouseID == invoice.WarehouseID && productIds.Contains(ps.ProductID))
                .ToDictionaryAsync(ps => ps.ProductID);

            var openCreditBalance = await GetCustomerOpenBalanceAsync(invoice.CustomerID);

            var lineInsights = invoice.Items.Select(line =>
            {
                stockMap.TryGetValue(line.ProductID, out var whStock);
                var netLineRevenue = Math.Max(0m, (line.Quantity * line.UnitPrice) - line.DiscountAmount);
                var lineCost = Math.Round(line.Quantity * line.CostPrice, 2);
                var lineProfit = Math.Round(netLineRevenue - lineCost, 2);
                var whAvailable = whStock != null ? Math.Max(0m, whStock.QuantityOnHand - whStock.QuantityReserved) : (decimal)(line.Product?.StockQuantity ?? 0);

                return new
                {
                    line.ProductID,
                    productName = line.Product?.ProductName ?? line.Description,
                    sku = line.Product?.SKU,
                    requestedQuantity = line.Quantity,
                    globalStockQuantity = line.Product?.StockQuantity ?? 0,
                    warehouseOnHand = whStock?.QuantityOnHand ?? 0m,
                    warehouseReserved = whStock?.QuantityReserved ?? 0m,
                    warehouseAvailable = whAvailable,
                    isStockSufficient = (line.Product?.StockQuantity ?? 0) >= line.Quantity,
                    unitPrice = line.UnitPrice,
                    costPrice = line.CostPrice,
                    lineCost,
                    lineNetRevenue = netLineRevenue,
                    lineProfit,
                    profitMarginPercent = line.ProfitMargin
                };
            }).ToList();

            var totalCost = lineInsights.Sum(x => x.lineCost);
            var netSales = Math.Max(0m, invoice.SubTotal - invoice.TotalDiscount);
            var grossProfit = Math.Round(netSales - totalCost, 2);
            var profitMarginPercent = netSales > 0 ? Math.Round((grossProfit / netSales) * 100m, 2) : 0m;

            return Ok(new
            {
                invoice.InvoiceID,
                invoice.InvoiceNumber,
                invoice.DocumentType,
                invoice.Status,
                customer = new
                {
                    invoice.CustomerID,
                    customerName = invoice.Customer?.CustomerName,
                    customerTier = invoice.Customer?.CustomerTier,
                    taxNumber = invoice.CustomerTaxNumber ?? invoice.Customer?.TaxNumber,
                    creditLimit = invoice.Customer?.CreditLimit ?? 0m,
                    currentOpenBalance = openCreditBalance,
                    availableCredit = invoice.Customer != null ? Math.Max(0m, invoice.Customer.CreditLimit - openCreditBalance) : 0m
                },
                totals = new
                {
                    invoice.SubTotal,
                    invoice.TotalDiscount,
                    invoice.TotalTax,
                    invoice.GrandTotal,
                    totalCost,
                    grossProfit,
                    profitMarginPercent
                },
                lines = lineInsights
            });
        }

        // 2c. POST: api/Invoices/Simulate - Pre-flight Credit Control, Available Stock & Profit Margin Preview
        [HttpPost("Simulate")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.User)]
        public async Task<ActionResult<object>> SimulateInvoice([FromBody] CreateInvoiceDto dto)
        {
            var requestedBranchId = ErpBranch.ResolveBranchId(HttpContext, dto.BranchID ?? dto.BranchId);
            if (requestedBranchId.HasValue)
            {
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, requestedBranchId.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بمعاينة مستندات هذا الفرع." });
                }
            }
            else if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                if (accessibleBranchIds.Count == 0)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "لا يوجد لديك فرع نشط ومصرح به." });
                }
                if (accessibleBranchIds.Count > 1)
                {
                    return BadRequest(new { message = "يرجى اختيار الفرع لمعاينة المستند." });
                }
                requestedBranchId = accessibleBranchIds[0];
            }

            if (dto.Items == null || !dto.Items.Any())
            {
                return BadRequest(new { message = "يجب إضافة بند واحد على الأقل للمعاينة." });
            }

            var customer = await _context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerID == dto.CustomerID);
            if (customer == null)
            {
                return BadRequest(new { message = $"العميل المحدد #{dto.CustomerID} غير موجود." });
            }

            var warehouse = await _context.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.WarehouseID == dto.WarehouseID);
            if (warehouse == null)
            {
                return BadRequest(new { message = $"المستودع المحدد #{dto.WarehouseID} غير موجود." });
            }
            if (warehouse.BranchID.HasValue)
            {
                if (requestedBranchId.HasValue && requestedBranchId.Value != warehouse.BranchID.Value)
                {
                    return BadRequest(new { message = "المستودع لا يتبع الفرع المحدد." });
                }
                requestedBranchId = warehouse.BranchID;
            }
            else if (requestedBranchId.HasValue || ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                return BadRequest(new { message = "يجب ربط المستودع بفرع قبل إصدار مستندات الفرع." });
            }
            if (requestedBranchId.HasValue &&
                !await _context.Branches.AnyAsync(branch => branch.BranchID == requestedBranchId.Value && branch.IsActive))
            {
                return BadRequest(new { message = "الفرع المرتبط بالمستودع غير نشط." });
            }

            var productIds = dto.Items.Select(x => x.ProductID).Distinct().ToList();
            var products = await _context.Products.AsNoTracking().Where(p => productIds.Contains(p.ProductID)).ToDictionaryAsync(p => p.ProductID);
            var whStocks = await _context.ProductStock.AsNoTracking()
                .Where(ps => ps.WarehouseID == dto.WarehouseID && productIds.Contains(ps.ProductID))
                .ToDictionaryAsync(ps => ps.ProductID);

            foreach (var item in dto.Items)
            {
                if (!products.ContainsKey(item.ProductID))
                {
                    return BadRequest(new { message = $"المنتج #{item.ProductID} غير موجود." });
                }
                if (item.Quantity <= 0 || decimal.Truncate(item.Quantity) != item.Quantity)
                {
                    return BadRequest(new { message = "كمية البند يجب أن تكون عدداً صحيحاً أكبر من صفر." });
                }
            }

            var currencyCheck = PricingEngine.ResolveCurrency(dto.CurrencyCode, dto.ExchangeRate);
            if (!currencyCheck.IsValid)
            {
                return BadRequest(new { message = currencyCheck.ErrorMessage });
            }

            var role = ErpRoles.ResolveRole(HttpContext);
            var canViewMargins = ErpRoles.IsPrivilegedMarginViewer(role);
            var priceOverrides = await _pricingMatrix.GetEffectivePricesAsync(
                productIds,
                dto.CustomerID,
                requestedBranchId,
                currencyCheck.CurrencyCode,
                currencyCheck.ExchangeRate);
            var calc = CalculateInvoiceTotals(dto, products, role, priceOverrides);
            if (!calc.IsValid)
            {
                return BadRequest(new
                {
                    code = calc.ErrorCode,
                    message = calc.ErrorMessage,
                    minAllowedPrice = calc.MinAllowedPrice,
                    attemptedPrice = calc.AttemptedPrice
                });
            }

            var isCash = dto.PaymentTerms.Equals("Cash", StringComparison.OrdinalIgnoreCase);
            var paidAmount = isCash ? calc.GrandTotal : Math.Min(Math.Max(0m, dto.PaidAmount), calc.GrandTotal);
            var remainingBalance = Math.Max(0m, calc.GrandTotal - paidAmount);
            var baseCurrencyTotal = PricingEngine.ConvertToBaseKwd(calc.GrandTotal, currencyCheck.ExchangeRate);

            var creditCheck = await CheckCreditLimitAsync(customer, dto.DocumentType, isCash, remainingBalance, dto.AllowCreditOverride, role);

            var lineInsights = calc.Items.Select(line =>
            {
                var prod = products[line.ProductID];
                whStocks.TryGetValue(line.ProductID, out var whs);
                var warehouseAvailable = whs != null
                    ? Math.Max(0m, whs.QuantityOnHand - whs.QuantityReserved)
                    : warehouse.BranchID.HasValue ? 0m : prod.StockQuantity;
                return new
                {
                    line.ProductID,
                    prod.ProductName,
                    prod.SKU,
                    requestedQuantity = line.Quantity,
                    globalAvailableStock = prod.StockQuantity,
                    warehouseOnHand = whs?.QuantityOnHand ?? 0m,
                    warehouseAvailable,
                    isStockSufficient = prod.StockQuantity >= line.Quantity && warehouseAvailable >= line.Quantity,
                    priceTierUsed = line.PriceTierUsed,
                    unitPrice = line.UnitPrice,
                    costPrice = canViewMargins ? line.CostPrice : 0m,
                    unitCostAtSale = canViewMargins ? line.UnitCostAtSale : 0m,
                    lineProfit = canViewMargins ? line.LineProfit : 0m,
                    lineTotal = line.LineTotal,
                    profitMarginPercent = canViewMargins ? line.ProfitMargin : 0m
                };
            }).ToList();

            var totalCost = Math.Round(calc.Items.Sum(i => i.Quantity * i.UnitCostAtSale), 3);
            var totalLineProfit = Math.Round(calc.Items.Sum(i => i.LineProfit), 3);
            var netSalesBase = Math.Max(0m, (calc.SubTotal - calc.GrandTotalDiscount) * currencyCheck.ExchangeRate);
            var grossProfit = Math.Round(netSalesBase - totalCost, 3);

            return Ok(new
            {
                customer.CustomerID,
                customer.CustomerName,
                customer.CustomerTier,
                customer.CreditLimit,
                currentOpenBalance = creditCheck.CurrentOpenBalance,
                projectedBalance = creditCheck.ProjectedBalance,
                creditLimitExceeded = creditCheck.IsExceeded,
                canOverrideCredit = creditCheck.CanOverride,
                currencyCode = currencyCheck.CurrencyCode,
                exchangeRate = currencyCheck.ExchangeRate,
                taxRate = calc.HeaderTaxRate,
                taxAmount = calc.TotalTax,
                baseCurrencyTotal,
                calc.SubTotal,
                totalDiscount = calc.GrandTotalDiscount,
                calc.TotalTax,
                calc.GrandTotal,
                paidAmount,
                remainingBalance,
                canViewMargins,
                totalCost = canViewMargins ? totalCost : 0m,
                grossProfit = canViewMargins ? grossProfit : 0m,
                totalLineProfit = canViewMargins ? totalLineProfit : 0m,
                profitMarginPercent = canViewMargins && netSalesBase > 0 ? Math.Round((grossProfit / netSalesBase) * 100m, 2) : 0m,
                allStockSufficient = lineInsights.All(l => l.isStockSufficient),
                lines = lineInsights
            });
        }

        // 3. POST: api/Invoices - معالجة الفاتورة مع فحص الائتمان وحجز المخزون والقيود المحاسبية التلقائية
        [HttpPost]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.User)]
        public async Task<ActionResult<Invoice>> PostInvoice([FromBody] CreateInvoiceDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var docType = NormalizeDocumentType(dto.DocumentType);
            if (docType == null)
            {
                return BadRequest(new { message = "نوع المستند غير صالح. القيم المسموحة: Quotation, SalesOrder, Invoice, CreditNote." });
            }

            if (dto.Items == null || !dto.Items.Any())
            {
                return BadRequest(new { message = "يجب إضافة بند واحد على الأقل في الفاتورة." });
            }

            var customer = await _context.Customers.FindAsync(dto.CustomerID);
            if (customer == null)
            {
                return BadRequest(new { message = $"العميل المحدد #{dto.CustomerID} غير موجود." });
            }

            var warehouse = await _context.Warehouses.FindAsync(dto.WarehouseID);
            if (warehouse == null)
            {
                return BadRequest(new { message = $"المستودع المحدد #{dto.WarehouseID} غير موجود." });
            }

            if (dto.CostCenterID.HasValue && dto.CostCenterID.Value > 0)
            {
                var cc = await _context.CostCenters.FindAsync(dto.CostCenterID.Value);
                if (cc == null || !cc.IsActive)
                {
                    return BadRequest(new { message = $"مركز التكلفة #{dto.CostCenterID.Value} غير موجود أو معطل." });
                }
            }

            int? salesmanId = dto.SalesmanId > 0 ? dto.SalesmanId : ErpRoles.ResolveUserId(HttpContext);
            if (salesmanId.HasValue && salesmanId.Value > 0)
            {
                var salesmanExists = await _context.AppUsers.AnyAsync(u => u.Id == salesmanId.Value && u.IsActive);
                if (!salesmanExists)
                {
                    return BadRequest(new { message = $"مندوب المبيعات #{salesmanId.Value} غير موجود أو غير نشط." });
                }
            }

            var currencyCheck = PricingEngine.ResolveCurrency(dto.CurrencyCode, dto.ExchangeRate);
            if (!currencyCheck.IsValid)
            {
                return BadRequest(new { message = currencyCheck.ErrorMessage });
            }

            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, dto.BranchID ?? dto.BranchId);
            if (!effectiveBranchId.HasValue && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                if (accessibleBranchIds.Count == 1)
                {
                    effectiveBranchId = accessibleBranchIds[0];
                }
                else if (accessibleBranchIds.Count == 0)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "لا يوجد لديك فرع نشط ومصرح به لإصدار المستندات." });
                }
                else
                {
                    return BadRequest(new { message = "يرجى اختيار الفرع لإصدار المستند." });
                }
            }

            if (effectiveBranchId.HasValue)
            {
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإصدار مستندات لهذا الفرع." });
                }

                var branch = await _context.Branches.FindAsync(effectiveBranchId.Value);
                if (branch == null)
                {
                    return BadRequest(new { message = $"الفرع المحدد #{effectiveBranchId.Value} غير موجود." });
                }
                if (!branch.IsActive)
                {
                    return BadRequest(new { message = $"الفرع ({branch.Code} - {branch.NameAr}) معطل ولا يمكن إصدار مستندات عليه." });
                }
            }
            if (warehouse.BranchID.HasValue)
            {
                if (effectiveBranchId.HasValue && effectiveBranchId.Value != warehouse.BranchID.Value)
                {
                    return BadRequest(new { message = "المستودع لا يتبع الفرع المحدد." });
                }
                effectiveBranchId ??= warehouse.BranchID;
            }
            else if (effectiveBranchId.HasValue || ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                return BadRequest(new { message = "يجب ربط المستودع بفرع قبل إصدار مستندات الفرع." });
            }
            if (effectiveBranchId.HasValue &&
                !await _context.Branches.AnyAsync(branch => branch.BranchID == effectiveBranchId.Value && branch.IsActive))
            {
                return BadRequest(new { message = "الفرع المرتبط بالمستودع غير نشط." });
            }
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإصدار مستندات لهذا الفرع." });
            }

            Invoice? relatedInvoice = null;
            if (dto.RelatedInvoiceID.HasValue && dto.RelatedInvoiceID.Value > 0)
            {
                relatedInvoice = await _context.Invoices.FindAsync(dto.RelatedInvoiceID.Value);
                if (relatedInvoice == null)
                {
                    return BadRequest(new { message = $"المستند المرجعي #{dto.RelatedInvoiceID.Value} غير موجود." });
                }
            }

            var productIds = dto.Items.Select(x => x.ProductID).Distinct().ToList();
            var products = await _context.Products.Where(p => productIds.Contains(p.ProductID)).ToDictionaryAsync(p => p.ProductID);

            foreach (var item in dto.Items)
            {
                if (!products.ContainsKey(item.ProductID))
                {
                    return BadRequest(new { message = $"المنتج #{item.ProductID} غير موجود." });
                }
                if (item.Quantity <= 0 || decimal.Truncate(item.Quantity) != item.Quantity)
                {
                    return BadRequest(new { message = "كمية البند يجب أن تكون عدداً صحيحاً أكبر من صفر." });
                }
            }

            var activeRole = ErpRoles.ResolveRole(HttpContext);
            var actorName = ErpRoles.ResolveActorName(HttpContext);
            if (!dto.AffectStock && activeRole != ErpRoles.Admin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "إيقاف تأثير الفاتورة على المخزون متاح لمدير النظام فقط." });
            }

            var priceOverrides = await _pricingMatrix.GetEffectivePricesAsync(
                productIds,
                dto.CustomerID,
                effectiveBranchId,
                currencyCheck.CurrencyCode,
                currencyCheck.ExchangeRate);
            var calc = CalculateInvoiceTotals(dto, products, activeRole, priceOverrides);
            if (!calc.IsValid)
            {
                return BadRequest(new
                {
                    code = calc.ErrorCode,
                    message = calc.ErrorMessage,
                    minAllowedPrice = calc.MinAllowedPrice,
                    attemptedPrice = calc.AttemptedPrice
                });
            }

            var isCash = dto.PaymentTerms.Equals("Cash", StringComparison.OrdinalIgnoreCase);
            var paidAmount = isCash ? calc.GrandTotal : Math.Min(Math.Max(0m, dto.PaidAmount), calc.GrandTotal);
            var remainingBalance = Math.Max(0m, calc.GrandTotal - paidAmount);
            var baseCurrencyTotal = PricingEngine.ConvertToBaseKwd(calc.GrandTotal, currencyCheck.ExchangeRate);

            var status = string.IsNullOrWhiteSpace(dto.Status) ? null : NormalizeStatus(dto.Status);
            if (string.IsNullOrWhiteSpace(status))
            {
                if (docType == "Quotation") status = "Draft";
                else if (docType == "SalesOrder") status = "Confirmed";
                else if (isCash || remainingBalance == 0) status = "Paid";
                else if (paidAmount > 0) status = "Partially Paid";
                else status = "Issued";
            }

            // CREDIT LIMIT CHECK (Commercial Control Rule)
            if (docType == "Invoice" && status != "Draft")
            {
                var creditCheck = await CheckCreditLimitAsync(customer, docType, isCash, remainingBalance, dto.AllowCreditOverride, activeRole);
                if (creditCheck.IsBlocked)
                {
                    return BadRequest(new
                    {
                        code = "CREDIT_LIMIT_EXCEEDED",
                        message = $"تنبيه ائتماني: العميل ({customer.CustomerName}) سيتجاوز الحد الائتماني المسموح به! الحد: {customer.CreditLimit:N2}، الرصيد المفتوح الحالي: {creditCheck.CurrentOpenBalance:N2}، المطلوب بهذه الفاتورة: {remainingBalance:N2}، الإجمالي الجديد المتوقع: {creditCheck.ProjectedBalance:N2}.",
                        creditLimit = customer.CreditLimit,
                        currentBalance = creditCheck.CurrentOpenBalance,
                        projectedBalance = creditCheck.ProjectedBalance,
                        canOverride = creditCheck.CanOverride
                    });
                }
            }

            var invoiceNumber = !string.IsNullOrWhiteSpace(dto.InvoiceNumber)
                ? dto.InvoiceNumber.Trim()
                : await GenerateUniqueInvoiceNumberAsync(docType);

            if (await _context.Invoices.AnyAsync(i => i.InvoiceNumber == invoiceNumber))
            {
                return BadRequest(new { message = $"رقم المستند '{invoiceNumber}' مستخدم مسبقاً." });
            }

            var invoice = new Invoice
            {
                InvoiceNumber = invoiceNumber,
                DocumentType = docType,
                ReferenceNumber = dto.ReferenceNumber ?? relatedInvoice?.InvoiceNumber,
                RelatedInvoiceID = relatedInvoice?.InvoiceID,
                CustomerID = dto.CustomerID,
                CustomerTaxNumber = !string.IsNullOrWhiteSpace(dto.CustomerTaxNumber) ? dto.CustomerTaxNumber.Trim() : customer.TaxNumber,
                BranchID = effectiveBranchId,
                WarehouseID = dto.WarehouseID,
                CostCenterID = dto.CostCenterID > 0 ? dto.CostCenterID : null,
                SalesmanId = salesmanId,
                CurrencyCode = currencyCheck.CurrencyCode,
                ExchangeRate = currencyCheck.ExchangeRate,
                TaxRate = calc.HeaderTaxRate,
                TaxAmount = calc.TotalTax,
                BaseCurrencyTotal = baseCurrencyTotal,
                IssueDate = dto.IssueDate != default ? dto.IssueDate : DateTime.Now,
                DueDate = dto.DueDate != default ? dto.DueDate : (isCash ? DateTime.Now : DateTime.Now.AddDays(30)),
                PaymentTerms = dto.PaymentTerms,
                Status = status,
                SubTotal = calc.SubTotal,
                DiscountType = dto.InvoiceDiscountRate > 0 ? "Percentage" : "Fixed",
                DiscountRate = dto.InvoiceDiscountRate,
                TotalDiscount = calc.GrandTotalDiscount,
                TotalTax = calc.TotalTax,
                GrandTotal = calc.GrandTotal,
                PaidAmount = paidAmount,
                RemainingBalance = remainingBalance,
                Notes = dto.Notes,
                CreatedBy = actorName,
                CreatedAt = DateTime.Now,
                Items = calc.Items
            };

            // Transactional Execution
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                if (invoice.DocumentType == "Invoice" && invoice.Status != "Draft" && dto.AffectStock)
                {
                    await DeductStockAsync(invoice);
                }
                else if (invoice.DocumentType == "CreditNote")
                {
                    await RestoreStockAsync(invoice);

                    if (relatedInvoice != null && relatedInvoice.DocumentType == "Invoice" && relatedInvoice.RemainingBalance > 0 && !isCash)
                    {
                        var creditApplied = Math.Min(relatedInvoice.RemainingBalance, invoice.GrandTotal);
                        relatedInvoice.RemainingBalance = Math.Max(0m, relatedInvoice.RemainingBalance - creditApplied);
                        if (relatedInvoice.RemainingBalance == 0m && invoice.GrandTotal >= relatedInvoice.GrandTotal)
                        {
                            relatedInvoice.Status = "Voided/Returned";
                        }
                    }
                }

                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();

                // Auto-Journal Double Entry Engine Posting
                if (invoice.DocumentType == "Invoice" && invoice.Status != "Draft")
                {
                    await _accountingService.PostSalesInvoiceAsync(invoice, actorName);
                }
                else if (invoice.DocumentType == "CreditNote")
                {
                    await _accountingService.PostSalesReturnAsync(invoice, actorName);
                }

                await AuditHelper.LogAsync(
                    _context,
                    "CREATE",
                    "Invoice",
                    invoice.InvoiceID.ToString(),
                    $"تم إنشاء مستند {invoice.DocumentType} #{invoice.InvoiceNumber} للعميل {customer.CustomerName} بقيمة {invoice.GrandTotal:N3} {invoice.CurrencyCode} (المعادل: {invoice.BaseCurrencyTotal:N3} KWD)",
                    actorName
                );

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = ex.Message });
            }

            return CreatedAtAction(nameof(GetInvoice), new { id = invoice.InvoiceID }, invoice);
        }

        // 3b. PUT: api/Invoices/5 - تحديث مسودة أو عرض سعر أو أمر بيع مع إعادة احتساب الأسعار والعملة والضريبة
        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.User)]
        public async Task<ActionResult<Invoice>> PutInvoice(int id, [FromBody] CreateInvoiceDto dto)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف المستند غير صالح." });
            }

            var existing = await _context.Invoices
                .Include(i => i.Items)
                .FirstOrDefaultAsync(i => i.InvoiceID == id);
            if (existing == null)
            {
                return NotFound(new { message = $"المستند #{id} غير موجود." });
            }

            if (existing.DocumentType == "Invoice" && existing.Status != "Draft")
            {
                return BadRequest(new { message = "لا يمكن تعديل فاتورة رسمية مصدرة. يمكنك إصدار إشعار دائن (Credit Note) أو تعديل المسودات فقط." });
            }

            if (dto.Items == null || !dto.Items.Any())
            {
                return BadRequest(new { message = "يجب إضافة بند واحد على الأقل في المستند." });
            }

            var customer = await _context.Customers.FindAsync(dto.CustomerID);
            if (customer == null)
            {
                return BadRequest(new { message = $"العميل المحدد #{dto.CustomerID} غير موجود." });
            }

            var warehouse = await _context.Warehouses.FindAsync(dto.WarehouseID);
            if (warehouse == null)
            {
                return BadRequest(new { message = $"المستودع المحدد #{dto.WarehouseID} غير موجود." });
            }

            var currencyCheck = PricingEngine.ResolveCurrency(
                string.IsNullOrWhiteSpace(dto.CurrencyCode) ? existing.CurrencyCode : dto.CurrencyCode,
                dto.ExchangeRate ?? existing.ExchangeRate);
            if (!currencyCheck.IsValid)
            {
                return BadRequest(new { message = currencyCheck.ErrorMessage });
            }

            var productIds = dto.Items.Select(x => x.ProductID).Distinct().ToList();
            var products = await _context.Products.Where(p => productIds.Contains(p.ProductID)).ToDictionaryAsync(p => p.ProductID);

            foreach (var item in dto.Items)
            {
                if (!products.ContainsKey(item.ProductID))
                {
                    return BadRequest(new { message = $"المنتج #{item.ProductID} غير موجود." });
                }
                if (item.Quantity <= 0 || decimal.Truncate(item.Quantity) != item.Quantity)
                {
                    return BadRequest(new { message = "كمية البند يجب أن تكون عدداً صحيحاً أكبر من صفر." });
                }
            }

            var activeRole = ErpRoles.ResolveRole(HttpContext);
            var actorName = ErpRoles.ResolveActorName(HttpContext, dto.CreatedBy);
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, dto.BranchID ?? dto.BranchId) ?? existing.BranchID;
            if (warehouse.BranchID.HasValue)
            {
                if (effectiveBranchId.HasValue && effectiveBranchId.Value != warehouse.BranchID.Value)
                {
                    return BadRequest(new { message = "المستودع لا يتبع الفرع المحدد." });
                }
                effectiveBranchId ??= warehouse.BranchID;
            }
            else if (effectiveBranchId.HasValue || ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                return BadRequest(new { message = "يجب ربط المستودع بفرع قبل تعديل مستندات الفرع." });
            }
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بتعديل مستندات هذا الفرع." });
            }
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بتعديل مستندات هذا الفرع." });
            }
            var priceOverrides = await _pricingMatrix.GetEffectivePricesAsync(
                productIds,
                dto.CustomerID,
                effectiveBranchId,
                currencyCheck.CurrencyCode,
                currencyCheck.ExchangeRate);
            var calc = CalculateInvoiceTotals(dto, products, activeRole, priceOverrides);
            if (!calc.IsValid)
            {
                return BadRequest(new
                {
                    code = calc.ErrorCode,
                    message = calc.ErrorMessage,
                    minAllowedPrice = calc.MinAllowedPrice,
                    attemptedPrice = calc.AttemptedPrice
                });
            }

            var isCash = dto.PaymentTerms.Equals("Cash", StringComparison.OrdinalIgnoreCase);
            var paidAmount = isCash ? calc.GrandTotal : Math.Min(Math.Max(0m, dto.PaidAmount), calc.GrandTotal);
            var remainingBalance = Math.Max(0m, calc.GrandTotal - paidAmount);

            existing.CustomerID = dto.CustomerID;
            existing.CustomerTaxNumber = !string.IsNullOrWhiteSpace(dto.CustomerTaxNumber) ? dto.CustomerTaxNumber.Trim() : customer.TaxNumber;
            existing.BranchID = effectiveBranchId;
            existing.WarehouseID = dto.WarehouseID;
            existing.CostCenterID = dto.CostCenterID > 0 ? dto.CostCenterID : null;
            existing.SalesmanId = dto.SalesmanId > 0 ? dto.SalesmanId : existing.SalesmanId;
            existing.CurrencyCode = currencyCheck.CurrencyCode;
            existing.ExchangeRate = currencyCheck.ExchangeRate;
            existing.TaxRate = calc.HeaderTaxRate;
            existing.TaxAmount = calc.TotalTax;
            existing.TotalTax = calc.TotalTax;
            existing.SubTotal = calc.SubTotal;
            existing.DiscountType = dto.InvoiceDiscountRate > 0 ? "Percentage" : "Fixed";
            existing.DiscountRate = dto.InvoiceDiscountRate;
            existing.TotalDiscount = calc.GrandTotalDiscount;
            existing.GrandTotal = calc.GrandTotal;
            existing.BaseCurrencyTotal = PricingEngine.ConvertToBaseKwd(calc.GrandTotal, currencyCheck.ExchangeRate);
            existing.PaidAmount = paidAmount;
            existing.RemainingBalance = remainingBalance;
            existing.PaymentTerms = dto.PaymentTerms;
            existing.Notes = dto.Notes;
            if (dto.IssueDate != default) existing.IssueDate = dto.IssueDate;
            if (dto.DueDate != default) existing.DueDate = dto.DueDate;

            _context.InvoiceItems.RemoveRange(existing.Items);
            existing.Items = calc.Items;

            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "Invoice",
                existing.InvoiceID.ToString(),
                $"تم تحديث المستند #{existing.InvoiceNumber} بقيمة {existing.GrandTotal:N3} {existing.CurrencyCode} (المعادل: {existing.BaseCurrencyTotal:N3} KWD)",
                actorName
            );

            return Ok(existing);
        }

        // 4. POST: api/Invoices/5/Convert - Quotation -> SalesOrder -> Invoice
        [HttpPost("{id:int}/Convert")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<IActionResult> ConvertDocument(
            int id,
            [FromQuery] string targetType = "Invoice",
            [FromQuery] bool allowCreditOverride = false)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف المستند غير صالح." });
            }

            var normalizedTarget = NormalizeDocumentType(targetType);
            if (normalizedTarget == null)
            {
                return BadRequest(new { message = $"نوع المستند المستهدف '{targetType}' غير صالح." });
            }

            var invoice = await _context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.Items)
                .FirstOrDefaultAsync(i => i.InvoiceID == id);

            if (invoice == null)
            {
                return NotFound(new { message = $"المستند #{id} غير موجود." });
            }

            var currentType = invoice.DocumentType;
            if (currentType == normalizedTarget)
            {
                return BadRequest(new { message = $"المستند محول بالفعل إلى نوع {normalizedTarget}." });
            }

            var activeRole = ErpRoles.ResolveRole(HttpContext);
            var actorName = ErpRoles.ResolveActorName(HttpContext);

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                if (currentType == "Quotation" && normalizedTarget == "SalesOrder")
                {
                    invoice.DocumentType = "SalesOrder";
                    invoice.ReferenceNumber = invoice.InvoiceNumber;
                    invoice.InvoiceNumber = await GenerateUniqueInvoiceNumberAsync("SalesOrder", invoice.InvoiceID);
                    invoice.Status = "Confirmed";
                }
                else if ((currentType == "Quotation" || currentType == "SalesOrder") && normalizedTarget == "Invoice")
                {
                    var isCashConversion = invoice.PaymentTerms.Equals("Cash", StringComparison.OrdinalIgnoreCase);
                    var effectiveRemaining = isCashConversion ? 0m : Math.Max(0m, invoice.GrandTotal - invoice.PaidAmount);

                    if (invoice.Customer != null)
                    {
                        var creditCheck = await CheckCreditLimitAsync(invoice.Customer, "Invoice", isCashConversion, effectiveRemaining, allowCreditOverride, activeRole);
                        if (creditCheck.IsBlocked)
                        {
                            await transaction.RollbackAsync();
                            return BadRequest(new
                            {
                                code = "CREDIT_LIMIT_EXCEEDED",
                                message = $"تنبيه ائتماني: العميل ({invoice.Customer.CustomerName}) سيتجاوز الحد الائتماني ({invoice.Customer.CreditLimit:N2} ج.م) عند تحويل المستند إلى فاتورة آجلة.",
                                creditLimit = invoice.Customer.CreditLimit,
                                currentBalance = creditCheck.CurrentOpenBalance,
                                projectedBalance = creditCheck.ProjectedBalance,
                                canOverride = creditCheck.CanOverride
                            });
                        }
                    }

                    await DeductStockAsync(invoice);

                    invoice.DocumentType = "Invoice";
                    invoice.ReferenceNumber = invoice.InvoiceNumber;
                    invoice.InvoiceNumber = await GenerateUniqueInvoiceNumberAsync("Invoice", invoice.InvoiceID);
                    invoice.Status = isCashConversion ? "Paid" : (invoice.PaidAmount > 0 ? "Partially Paid" : "Issued");
                    if (isCashConversion)
                    {
                        invoice.PaidAmount = invoice.GrandTotal;
                        invoice.RemainingBalance = 0m;
                    }
                    else
                    {
                        invoice.RemainingBalance = effectiveRemaining;
                    }

                    await _accountingService.PostSalesInvoiceAsync(invoice, actorName);
                }
                else
                {
                    return BadRequest(new { message = $"مسار التحويل من {currentType} إلى {normalizedTarget} غير مدعوم." });
                }

                await _context.SaveChangesAsync();

                await AuditHelper.LogAsync(
                    _context,
                    "CONVERT",
                    "Invoice",
                    invoice.InvoiceID.ToString(),
                    $"تم تحويل المستند بنجاح من {currentType} إلى {normalizedTarget} برقم جديد #{invoice.InvoiceNumber}",
                    actorName
                );

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = ex.Message });
            }

            return Ok(new
            {
                message = $"تم تحويل المستند بنجاح إلى {normalizedTarget}",
                invoiceId = invoice.InvoiceID,
                newInvoiceNumber = invoice.InvoiceNumber,
                documentType = invoice.DocumentType,
                status = invoice.Status
            });
        }

        // 4b. POST: api/Invoices/5/Issue - اعتماد وإصدار فاتورة مسودة (Draft -> Issued/Paid)
        [HttpPost("{id:int}/Issue")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<IActionResult> IssueDraftInvoice(
            int id,
            [FromQuery] bool allowCreditOverride = false)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الفاتورة غير صالح." });
            }

            var invoice = await _context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.Items)
                .FirstOrDefaultAsync(i => i.InvoiceID == id);

            if (invoice == null)
            {
                return NotFound(new { message = $"الفاتورة #{id} غير موجودة." });
            }

            if (invoice.DocumentType != "Invoice" || invoice.Status != "Draft")
            {
                return BadRequest(new { message = "يمكن إصدار الفواتير التي في حالة المسودة (Draft) فقط." });
            }

            var activeRole = ErpRoles.ResolveRole(HttpContext);
            var actorName = ErpRoles.ResolveActorName(HttpContext);
            var isCash = invoice.PaymentTerms.Equals("Cash", StringComparison.OrdinalIgnoreCase);

            if (invoice.Customer != null)
            {
                var creditCheck = await CheckCreditLimitAsync(invoice.Customer, "Invoice", isCash, invoice.RemainingBalance, allowCreditOverride, activeRole);
                if (creditCheck.IsBlocked)
                {
                    return BadRequest(new
                    {
                        code = "CREDIT_LIMIT_EXCEEDED",
                        message = $"تنبيه ائتماني: العميل ({invoice.Customer.CustomerName}) سيتجاوز الحد الائتماني المسموح به ({invoice.Customer.CreditLimit:N2} ج.م).",
                        creditLimit = invoice.Customer.CreditLimit,
                        currentBalance = creditCheck.CurrentOpenBalance,
                        projectedBalance = creditCheck.ProjectedBalance,
                        canOverride = creditCheck.CanOverride
                    });
                }
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                await DeductStockAsync(invoice);

                invoice.Status = (isCash || invoice.RemainingBalance == 0m)
                    ? "Paid"
                    : (invoice.PaidAmount > 0m ? "Partially Paid" : "Issued");

                await _context.SaveChangesAsync();
                await _accountingService.PostSalesInvoiceAsync(invoice, actorName);

                await AuditHelper.LogAsync(
                    _context,
                    "APPROVE",
                    "Invoice",
                    invoice.InvoiceID.ToString(),
                    $"تم اعتماد وإصدار الفاتورة #{invoice.InvoiceNumber} (الحالة: {invoice.Status}) وترحيل القيد المحاسبي",
                    actorName
                );

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = ex.Message });
            }

            return Ok(new
            {
                message = "تم اعتماد وإصدار الفاتورة بنجاح.",
                invoiceId = invoice.InvoiceID,
                invoiceNumber = invoice.InvoiceNumber,
                status = invoice.Status
            });
        }

        // 4c. POST: api/Invoices/5/Approve - اعتماد عرض سعر أو أمر بيع أو مسودة فاتورة
        [HttpPost("{id:int}/Approve")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<IActionResult> ApproveDocument(
            int id,
            [FromQuery] bool allowCreditOverride = false)
        {
            var invoice = await _context.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.InvoiceID == id);
            if (invoice == null)
            {
                return NotFound(new { message = $"المستند #{id} غير موجود." });
            }

            if (invoice.DocumentType == "Quotation")
            {
                return await ConvertDocument(id, "SalesOrder", allowCreditOverride);
            }

            if (invoice.DocumentType == "SalesOrder")
            {
                return await ConvertDocument(id, "Invoice", allowCreditOverride);
            }

            if (invoice.DocumentType == "Invoice" && invoice.Status == "Draft")
            {
                return await IssueDraftInvoice(id, allowCreditOverride);
            }

            return BadRequest(new { message = $"المستند #{invoice.InvoiceNumber} معتمد مسبقاً (الحالة: {invoice.Status})." });
        }

        // 4d. POST: api/Invoices/5/Return - إنشاء إشعار دائن / مرتجع مبيعات من فاتورة قائمة
        [HttpPost("{id:int}/Return")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<ActionResult<Invoice>> CreateReturnFromInvoice(int id, [FromBody] CreateReturnRequestDto? dto = null)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الفاتورة غير صالح." });
            }

            var original = await _context.Invoices
                .Include(i => i.Items)
                .FirstOrDefaultAsync(i => i.InvoiceID == id);

            if (original == null)
            {
                return NotFound(new { message = $"الفاتورة #{id} غير موجودة." });
            }

            if (original.DocumentType != "Invoice" || original.Status == "Draft")
            {
                return BadRequest(new { message = "يمكن عمل مرتجع مبيعات للفواتير الرسمية المصدرة فقط." });
            }

            var returnItems = (dto?.Items != null && dto.Items.Any())
                ? dto.Items
                : original.Items.Select(i => new CreateInvoiceItemDto
                {
                    ProductID = i.ProductID,
                    Description = i.Description,
                    Quantity = i.Quantity,
                    PriceTierUsed = i.PriceTierUsed,
                    UnitPrice = i.UnitPrice,
                    DiscountRate = i.DiscountRate,
                    DiscountAmount = i.DiscountAmount,
                    TaxRate = i.TaxRate
                }).ToList();

            var createDto = new CreateInvoiceDto
            {
                DocumentType = "CreditNote",
                ReferenceNumber = original.InvoiceNumber,
                RelatedInvoiceID = original.InvoiceID,
                CustomerID = original.CustomerID,
                CustomerTaxNumber = original.CustomerTaxNumber,
                BranchID = original.BranchID,
                WarehouseID = original.WarehouseID,
                CostCenterID = original.CostCenterID,
                SalesmanId = original.SalesmanId,
                CurrencyCode = original.CurrencyCode,
                ExchangeRate = original.ExchangeRate,
                TaxRate = original.TaxRate,
                AllowMinPriceOverride = true,
                IssueDate = DateTime.Now,
                DueDate = DateTime.Now,
                PaymentTerms = dto?.PaymentTerms ?? original.PaymentTerms,
                Notes = dto?.Notes ?? $"مرتجع مبيعات للفاتورة #{original.InvoiceNumber}",
                CreatedBy = ErpRoles.ResolveActorName(HttpContext, dto?.CreatedBy),
                Items = returnItems
            };

            return await PostInvoice(createDto);
        }

        // 5. POST: api/Invoices/5/Payment - سداد دفعات الفواتير وتوليد سند قبض مالي
        [HttpPost("{id:int}/Payment")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<IActionResult> RecordInvoicePayment(int id, [FromBody] InvoicePaymentDto dto)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الفاتورة غير صالح." });
            }

            if (dto.Amount <= 0)
            {
                return BadRequest(new { message = "مبلغ السداد يجب أن يكون أكبر من صفر." });
            }

            var invoice = await _context.Invoices.FindAsync(id);
            if (invoice == null)
            {
                return NotFound(new { message = $"الفاتورة #{id} غير موجودة." });
            }

            if (invoice.DocumentType != "Invoice" || invoice.Status == "Draft" || invoice.Status == "Voided/Returned")
            {
                return BadRequest(new { message = "لا يمكن تسجيل سداد إلا على فاتورة مبيعات مصدرة ونشطة." });
            }

            if (invoice.RemainingBalance <= 0 || invoice.Status == "Paid")
            {
                return BadRequest(new { message = "هذه الفاتورة مسددة بالكامل ولا يوجد عليها رصيد متبقي." });
            }

            if (dto.Amount > invoice.RemainingBalance)
            {
                return BadRequest(new { message = $"مبلغ السداد ({dto.Amount:N2} ج.م) أكبر من الرصيد المتبقي على الفاتورة ({invoice.RemainingBalance:N2} ج.م)." });
            }

            var actorName = ErpRoles.ResolveActorName(HttpContext, dto.ReceivedBy);

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                invoice.PaidAmount += dto.Amount;
                invoice.RemainingBalance -= dto.Amount;
                invoice.Status = invoice.RemainingBalance <= 0 ? "Paid" : "Partially Paid";

                await _context.SaveChangesAsync();

                // Post Cash/Bank Receipt Journal Entry
                await _accountingService.PostInvoicePaymentAsync(invoice, dto.Amount, dto.PaymentMethod, actorName);

                await AuditHelper.LogAsync(
                    _context,
                    "PAYMENT",
                    "Invoice",
                    invoice.InvoiceID.ToString(),
                    $"تم تسجيل دفعة بقيمة {dto.Amount:N2} ج.م بطريقة ({dto.PaymentMethod}) للفاتورة #{invoice.InvoiceNumber}. المتبقي: {invoice.RemainingBalance:N2} ج.م",
                    actorName
                );

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = ex.Message });
            }

            return Ok(new
            {
                message = "تم تسجيل السداد وترحيل سند القبض بنجاح.",
                invoiceId = invoice.InvoiceID,
                paidAmount = invoice.PaidAmount,
                remainingBalance = invoice.RemainingBalance,
                status = invoice.Status
            });
        }

        // 6. DELETE: api/Invoices/5
        [HttpDelete("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<IActionResult> DeleteInvoice(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف المستند غير صالح." });
            }

            var invoice = await _context.Invoices
                .Include(i => i.Items)
                .FirstOrDefaultAsync(i => i.InvoiceID == id);

            if (invoice == null)
            {
                return NotFound(new { message = $"المستند #{id} غير موجود." });
            }

            if (invoice.Status == "Paid" || (invoice.DocumentType == "Invoice" && invoice.Status != "Draft"))
            {
                return BadRequest(new { message = "لا يمكن حذف فاتورة رسمية تم ترحيلها أو تسديدها تجنباً للإخلال بالسجلات المحاسبية والضريبية. يمكنك عمل مرتجع مبيعات (Credit Note) بدلاً من ذلك." });
            }

            _context.Invoices.Remove(invoice);
            await _context.SaveChangesAsync();

            var actorName = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "DELETE",
                "Invoice",
                id.ToString(),
                $"تم حذف مستند مسودة #{invoice.InvoiceNumber} ({invoice.DocumentType})",
                actorName
            );

            return NoContent();
        }

        private async Task<decimal> GetCustomerOpenBalanceAsync(int customerId)
        {
            return await _context.Invoices
                .Where(i => i.CustomerID == customerId &&
                            i.DocumentType == "Invoice" &&
                            i.Status != "Paid" &&
                            i.Status != "Voided/Returned" &&
                            i.Status != "Returned" &&
                            i.Status != "Draft")
                .SumAsync(i => (decimal?)i.RemainingBalance) ?? 0m;
        }

        private async Task<CreditCheckResult> CheckCreditLimitAsync(
            Customer customer,
            string docType,
            bool isCash,
            decimal remainingBalance,
            bool allowCreditOverride,
            string activeRole)
        {
            var existingOpenBalance = await GetCustomerOpenBalanceAsync(customer.CustomerID);
            var projectedBalance = existingOpenBalance + (docType == "Invoice" && !isCash ? remainingBalance : 0m);
            var isExceeded = docType == "Invoice" && !isCash && remainingBalance > 0 && customer.CreditLimit > 0 && projectedBalance > customer.CreditLimit;
            var canOverride = string.Equals(activeRole, ErpRoles.Admin, StringComparison.OrdinalIgnoreCase);

            return new CreditCheckResult
            {
                CurrentOpenBalance = existingOpenBalance,
                ProjectedBalance = projectedBalance,
                IsExceeded = isExceeded,
                CanOverride = canOverride,
                IsBlocked = isExceeded && (!allowCreditOverride || !canOverride)
            };
        }

        private async Task DeductStockAsync(Invoice invoice)
        {
            var movements = new List<StockMovement>();
            foreach (var line in invoice.Items)
            {
                var prod = await _context.Products.FindAsync(line.ProductID);
                if (prod == null)
                {
                    throw new InvalidOperationException($"الصنف #{line.ProductID} غير موجود أثناء صرف المخزون.");
                }

                if (prod.StockQuantity < line.Quantity)
                {
                    throw new InvalidOperationException($"الرصيد المتاح من الصنف '{prod.ProductName}' ({prod.StockQuantity}) غير كافٍ لصرف الكمية المطلوبة ({line.Quantity}).");
                }

                var whStock = await _context.ProductStock
                    .FirstOrDefaultAsync(ps => ps.ProductID == line.ProductID && ps.WarehouseID == invoice.WarehouseID);

                if (whStock != null)
                {
                    var available = whStock.QuantityOnHand - whStock.QuantityReserved;
                    if (available < line.Quantity)
                    {
                        throw new InvalidOperationException($"الرصيد المتاح في المستودع غير كافٍ للصنف '{prod.ProductName}'.");
                    }
                    whStock.QuantityOnHand -= line.Quantity;
                }
                else if (await _context.Warehouses.AnyAsync(warehouse =>
                             warehouse.WarehouseID == invoice.WarehouseID && warehouse.BranchID.HasValue))
                {
                    throw new InvalidOperationException($"لا يوجد رصيد مسجل للصنف '{prod.ProductName}' في المستودع المحدد.");
                }

                prod.StockQuantity -= (int)line.Quantity;
                movements.Add(new StockMovement
                {
                    ProductID = line.ProductID,
                    MovementType = "StockOut",
                    SourceWarehouseID = invoice.WarehouseID,
                    Quantity = line.Quantity,
                    Reference = invoice.InvoiceNumber,
                    Reason = "Sales invoice issue",
                    CreatedBy = invoice.CreatedBy
                });
            }

            await AddInventoryMovementAuditAsync(movements);
        }

        private async Task RestoreStockAsync(Invoice creditNote)
        {
            var movements = new List<StockMovement>();
            foreach (var line in creditNote.Items)
            {
                var prod = await _context.Products.FindAsync(line.ProductID);
                if (prod == null)
                {
                    throw new InvalidOperationException($"الصنف #{line.ProductID} غير موجود أثناء إعادة المخزون.");
                }

                prod.StockQuantity += (int)line.Quantity;

                var whStock = await _context.ProductStock
                    .FirstOrDefaultAsync(ps => ps.ProductID == line.ProductID && ps.WarehouseID == creditNote.WarehouseID);

                if (whStock != null)
                {
                    whStock.QuantityOnHand += line.Quantity;
                }
                else
                {
                    _context.ProductStock.Add(new ProductStock
                    {
                        ProductID = line.ProductID,
                        WarehouseID = creditNote.WarehouseID,
                        QuantityOnHand = line.Quantity,
                        QuantityReserved = 0m
                    });
                }

                movements.Add(new StockMovement
                {
                    ProductID = line.ProductID,
                    MovementType = "StockIn",
                    DestinationWarehouseID = creditNote.WarehouseID,
                    Quantity = line.Quantity,
                    Reference = creditNote.InvoiceNumber,
                    Reason = "Sales return",
                    CreatedBy = creditNote.CreatedBy
                });
            }

            await AddInventoryMovementAuditAsync(movements);
        }

        private async Task AddInventoryMovementAuditAsync(IReadOnlyCollection<StockMovement> movements)
        {
            if (movements.Count == 0)
            {
                return;
            }

            _context.StockMovements.AddRange(movements);
            await _context.SaveChangesAsync();
            _context.AuditLogs.AddRange(movements.Select(movement => new AuditLog
            {
                Action = movement.MovementType.ToUpperInvariant(),
                EntityName = "StockMovement",
                EntityID = movement.StockMovementID.ToString(),
                Timestamp = movement.CreatedAt,
                PerformedBy = movement.CreatedBy,
                Details = $"{movement.Reason}: product #{movement.ProductID}, quantity {movement.Quantity}, " +
                          $"warehouse #{movement.SourceWarehouseID ?? movement.DestinationWarehouseID}."
            }));
            await _context.SaveChangesAsync();
        }

        private async Task<string> GenerateUniqueInvoiceNumberAsync(string docType, int? preferredSeq = null)
        {
            var prefix = docType switch
            {
                "Quotation" => "QT",
                "SalesOrder" => "SO",
                "CreditNote" => "CRN",
                _ => "INV"
            };

            var seq = preferredSeq ?? ((await _context.Invoices.CountAsync(i => i.DocumentType == docType)) + 1);
            string candidate;
            do
            {
                candidate = $"{prefix}-{DateTime.Now:yyyyMM}-{seq:D4}";
                seq++;
            }
            while (await _context.Invoices.AnyAsync(i => i.InvoiceNumber == candidate));

            return candidate;
        }

        private static InvoiceCalculationResult CalculateInvoiceTotals(
            CreateInvoiceDto dto,
            Dictionary<int, Product> products,
            string activeRole,
            IReadOnlyDictionary<(int ProductID, string PriceTier), decimal>? priceOverrides = null)
        {
            decimal subTotal = 0m;
            decimal totalLineDiscount = 0m;
            decimal totalTax = 0m;
            var invoiceItems = new List<InvoiceItem>();
            decimal headerTaxRate = dto.TaxRate ?? 0m;

            foreach (var itemDto in dto.Items)
            {
                var prod = products[itemDto.ProductID];
                decimal? matrixPrice = null;
                if (priceOverrides != null &&
                    priceOverrides.TryGetValue(
                        (itemDto.ProductID, PricingEngine.NormalizePriceTier(itemDto.PriceTierUsed).ToUpperInvariant()),
                        out var resolvedMatrixPrice))
                {
                    matrixPrice = resolvedMatrixPrice;
                }
                var priceResolution = PricingEngine.ResolveLinePrice(
                    prod,
                    itemDto.PriceTierUsed,
                    itemDto.UnitPrice,
                    activeRole,
                    dto.AllowMinPriceOverride,
                    matrixPrice);

                if (!priceResolution.IsValid)
                {
                    return new InvoiceCalculationResult
                    {
                        IsValid = false,
                        ErrorCode = priceResolution.ErrorCode,
                        ErrorMessage = priceResolution.ErrorMessage,
                        MinAllowedPrice = priceResolution.MinAllowedPrice,
                        AttemptedPrice = priceResolution.AttemptedPrice
                    };
                }

                var unitPrice = priceResolution.UnitPrice;
                var costPrice = priceResolution.UnitCostAtSale;
                var quantity = itemDto.Quantity;

                var lineGross = Math.Round(quantity * unitPrice, 3, MidpointRounding.AwayFromZero);
                var rawDiscount = itemDto.DiscountAmount > 0 ? itemDto.DiscountAmount : itemDto.LineDiscount;
                var lineDiscount = itemDto.DiscountRate > 0
                    ? Math.Round(lineGross * (itemDto.DiscountRate / 100m), 3, MidpointRounding.AwayFromZero)
                    : Math.Round(Math.Max(0m, rawDiscount), 3, MidpointRounding.AwayFromZero);

                var lineTaxable = Math.Max(0m, lineGross - lineDiscount);
                var taxRate = itemDto.TaxRate.HasValue
                    ? (itemDto.TaxRate.Value >= 0m ? itemDto.TaxRate.Value : 0m)
                    : Math.Max(0m, headerTaxRate);

                if (!dto.TaxRate.HasValue && itemDto.TaxRate.HasValue)
                {
                    headerTaxRate = taxRate;
                }

                var lineTax = Math.Round(lineTaxable * (taxRate / 100m), 3, MidpointRounding.AwayFromZero);
                var lineTotal = Math.Round(lineTaxable + lineTax, 3, MidpointRounding.AwayFromZero);

                var netUnitPrice = quantity > 0 ? (lineTaxable / quantity) : unitPrice;
                var lineProfitMargin = netUnitPrice > 0
                    ? Math.Round(((netUnitPrice - costPrice) / netUnitPrice) * 100m, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                var lineProfit = PricingEngine.CalculateLineProfit(unitPrice, costPrice, quantity);

                subTotal += lineGross;
                totalLineDiscount += lineDiscount;
                totalTax += lineTax;

                invoiceItems.Add(new InvoiceItem
                {
                    ProductID = itemDto.ProductID,
                    Description = !string.IsNullOrWhiteSpace(itemDto.Description) ? itemDto.Description : prod.ProductName,
                    Quantity = quantity,
                    UnitPrice = unitPrice,
                    CostPrice = costPrice,
                    PriceTierUsed = priceResolution.PriceTierUsed,
                    UnitCostAtSale = costPrice,
                    LineProfit = lineProfit,
                    DiscountRate = itemDto.DiscountRate,
                    DiscountAmount = lineDiscount,
                    TaxRate = taxRate,
                    TaxAmount = lineTax,
                    LineTotal = lineTotal,
                    ProfitMargin = lineProfitMargin
                });
            }

            var netAfterLines = Math.Max(0m, subTotal - totalLineDiscount);
            var invoiceDiscount = dto.InvoiceDiscountRate > 0
                ? Math.Round(netAfterLines * (dto.InvoiceDiscountRate / 100m), 3, MidpointRounding.AwayFromZero)
                : Math.Round(Math.Max(0m, dto.InvoiceDiscountAmount), 3, MidpointRounding.AwayFromZero);

            invoiceDiscount = Math.Min(invoiceDiscount, netAfterLines);
            if (invoiceDiscount > 0 && netAfterLines > 0 && totalTax > 0)
            {
                var factor = (netAfterLines - invoiceDiscount) / netAfterLines;
                totalTax = Math.Round(totalTax * factor, 3, MidpointRounding.AwayFromZero);
            }

            var grandTotalDiscount = Math.Round(totalLineDiscount + invoiceDiscount, 3, MidpointRounding.AwayFromZero);
            var grandTotal = Math.Round(Math.Max(0m, subTotal - grandTotalDiscount + totalTax), 2, MidpointRounding.AwayFromZero);

            return new InvoiceCalculationResult
            {
                IsValid = true,
                HeaderTaxRate = headerTaxRate,
                SubTotal = Math.Round(subTotal, 2, MidpointRounding.AwayFromZero),
                GrandTotalDiscount = Math.Round(grandTotalDiscount, 2, MidpointRounding.AwayFromZero),
                TotalTax = Math.Round(totalTax, 2, MidpointRounding.AwayFromZero),
                GrandTotal = grandTotal,
                Items = invoiceItems
            };
        }

        private static string? NormalizeDocumentType(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            foreach (var valid in ValidDocumentTypes)
            {
                if (valid.Equals(raw.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return valid;
                }
            }
            return null;
        }

        private static string NormalizeStatus(string raw)
        {
            var trimmed = raw.Trim();
            if (trimmed.Equals("PartiallyPaid", StringComparison.OrdinalIgnoreCase))
            {
                return "Partially Paid";
            }
            if (trimmed.Equals("Returned", StringComparison.OrdinalIgnoreCase))
            {
                return "Voided/Returned";
            }
            return trimmed;
        }

        private sealed class CreditCheckResult
        {
            public decimal CurrentOpenBalance { get; set; }
            public decimal ProjectedBalance { get; set; }
            public bool IsExceeded { get; set; }
            public bool CanOverride { get; set; }
            public bool IsBlocked { get; set; }
        }

        private sealed class InvoiceCalculationResult
        {
            public bool IsValid { get; set; } = true;
            public string? ErrorCode { get; set; }
            public string? ErrorMessage { get; set; }
            public decimal MinAllowedPrice { get; set; }
            public decimal AttemptedPrice { get; set; }
            public decimal HeaderTaxRate { get; set; }
            public decimal SubTotal { get; set; }
            public decimal GrandTotalDiscount { get; set; }
            public decimal TotalTax { get; set; }
            public decimal GrandTotal { get; set; }
            public List<InvoiceItem> Items { get; set; } = new();
        }
    }

    public class InvoiceSummaryDto
    {
        public int InvoiceID { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public string DocumentType { get; set; } = string.Empty;
        public string? ReferenceNumber { get; set; }
        public int CustomerID { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerTier { get; set; } = string.Empty;
        public string? CustomerTaxNumber { get; set; }
        public int? BranchID { get; set; }
        public int WarehouseID { get; set; }
        public string WarehouseName { get; set; } = string.Empty;
        public string? CostCenterName { get; set; }
        public int? SalesmanId { get; set; }
        public string? SalesmanName { get; set; }
        public string CurrencyCode { get; set; } = "KWD";
        public decimal ExchangeRate { get; set; } = 1m;
        public decimal TaxRate { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal BaseCurrencyTotal { get; set; }
        public DateTime IssueDate { get; set; }
        public DateTime DueDate { get; set; }
        public string PaymentTerms { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal SubTotal { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalTax { get; set; }
        public decimal GrandTotal { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingBalance { get; set; }
        public decimal TotalCost { get; set; }
        public decimal EstimatedProfit { get; set; }
        public decimal TotalLineProfit { get; set; }
        public decimal ProfitMarginPercent { get; set; }
        public int ItemsCount { get; set; }
    }

    public class CreateInvoiceDto
    {
        public string DocumentType { get; set; } = "Invoice"; // Quotation, SalesOrder, Invoice, CreditNote
        public string? InvoiceNumber { get; set; }
        public string? ReferenceNumber { get; set; }
        public int? RelatedInvoiceID { get; set; }
        public int CustomerID { get; set; }
        public string? CustomerTaxNumber { get; set; }
        public int? BranchID { get; set; }
        public int? BranchId { get; set; }
        public int WarehouseID { get; set; }
        public int? CostCenterID { get; set; }
        public int? SalesmanId { get; set; }
        public string? CurrencyCode { get; set; } = "KWD";
        public decimal? ExchangeRate { get; set; }
        public decimal? TaxRate { get; set; }
        public DateTime IssueDate { get; set; } = DateTime.Now;
        public DateTime DueDate { get; set; } = DateTime.Now.AddDays(30);
        public string PaymentTerms { get; set; } = "Cash"; // Cash, Net15, Net30, Net60
        public string? Status { get; set; }
        public decimal InvoiceDiscountRate { get; set; }
        public decimal InvoiceDiscountAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public bool AllowCreditOverride { get; set; } = false;
        public bool AllowMinPriceOverride { get; set; } = false;
        public bool AffectStock { get; set; } = true;
        public string? Notes { get; set; }
        public string? CreatedBy { get; set; }
        public List<CreateInvoiceItemDto> Items { get; set; } = new();
    }

    public class CreateInvoiceItemDto
    {
        public int ProductID { get; set; }
        public string? Description { get; set; }
        public decimal Quantity { get; set; }
        public string? PriceTierUsed { get; set; } = "Retail";
        public decimal UnitPrice { get; set; }
        public decimal DiscountRate { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal LineDiscount { get; set; }
        public decimal? TaxRate { get; set; }
    }

    public class CreateReturnRequestDto
    {
        public string? PaymentTerms { get; set; }
        public string? Notes { get; set; }
        public string? CreatedBy { get; set; }
        public List<CreateInvoiceItemDto>? Items { get; set; }
    }

    public class InvoicePaymentDto
    {
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "Cash"; // Cash, Bank, Check
        public string? ReceivedBy { get; set; }
        public string? Notes { get; set; }
    }
}
