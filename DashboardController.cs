using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly BranchAccessService _branchAccess;

        public DashboardController(AppDbContext context, BranchAccessService branchAccess)
        {
            _context = context;
            _branchAccess = branchAccess;
        }

        // GET: api/dashboard/kpis
        [HttpGet("kpis")]
        public async Task<IActionResult> GetExecutiveKpis(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? branchId = null)
        {
            var role = ErpRoles.ResolveRole(HttpContext);
            var canViewMargins = ErpRoles.IsPrivilegedMarginViewer(role);
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى بيانات هذا الفرع." });
            }
            var accessibleBranchIds = role == ErpRoles.Admin
                ? null
                : await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);

            var invoicesQuery = _context.Invoices
                .AsNoTracking()
                .Include(i => i.Items)
                .Include(i => i.Salesman)
                .Where(i => (i.DocumentType == "Invoice" || i.DocumentType == "CreditNote") && i.Status != "Draft");

            if (effectiveBranchId.HasValue)
            {
                invoicesQuery = invoicesQuery.Where(i => i.BranchID == effectiveBranchId.Value);
            }
            else if (accessibleBranchIds != null)
            {
                invoicesQuery = invoicesQuery.Where(i => i.BranchID.HasValue && accessibleBranchIds.Contains(i.BranchID.Value));
            }

            if (startDate.HasValue)
            {
                invoicesQuery = invoicesQuery.Where(i => i.IssueDate >= startDate.Value);
            }
            if (endDate.HasValue)
            {
                var eod = endDate.Value.Date.AddDays(1).AddTicks(-1);
                invoicesQuery = invoicesQuery.Where(i => i.IssueDate <= eod);
            }

            var docs = await invoicesQuery.ToListAsync();

            var activeInvoices = docs.Where(i => i.DocumentType == "Invoice" && i.Status != "Voided/Returned" && i.Status != "Returned").ToList();
            var creditNotes = docs.Where(i => i.DocumentType == "CreditNote").ToList();

            decimal invoiceSignBase(Invoice inv) => inv.ExchangeRate > 0m ? inv.ExchangeRate : 1m;
            decimal resolveBaseTotal(Invoice inv) => inv.BaseCurrencyTotal > 0m
                ? inv.BaseCurrencyTotal
                : Math.Round(inv.GrandTotal * invoiceSignBase(inv), 3, MidpointRounding.AwayFromZero);

            decimal resolveTaxBase(Invoice inv)
            {
                var taxOrig = inv.TaxAmount > 0m ? inv.TaxAmount : inv.TotalTax;
                return Math.Round(taxOrig * invoiceSignBase(inv), 3, MidpointRounding.AwayFromZero);
            }

            decimal resolveNetExclTaxBase(Invoice inv) =>
                Math.Max(0m, resolveBaseTotal(inv) - resolveTaxBase(inv));

            decimal resolveCostBase(Invoice inv)
            {
                var rate = invoiceSignBase(inv);
                var rawCost = inv.Items.Sum(x =>
                {
                    var unitCost = x.UnitCostAtSale > 0m ? x.UnitCostAtSale : x.CostPrice;
                    return x.Quantity * unitCost;
                });
                // CostPrice / UnitCostAtSale are tracked in base currency (KWD) unless zero; keep consistent
                return Math.Round(rawCost, 3, MidpointRounding.AwayFromZero);
            }

            decimal resolveLineProfitBase(Invoice inv)
            {
                var rate = invoiceSignBase(inv);
                var sum = inv.Items.Sum(x =>
                {
                    var unitCost = x.UnitCostAtSale > 0m ? x.UnitCostAtSale : x.CostPrice;
                    return ((x.UnitPrice * rate) - unitCost) * x.Quantity;
                });
                return Math.Round(sum, 3, MidpointRounding.AwayFromZero);
            }

            var totalRevenueBase = Math.Round(
                activeInvoices.Sum(resolveBaseTotal) - creditNotes.Sum(resolveBaseTotal),
                3, MidpointRounding.AwayFromZero);

            var netSalesExclVatBase = Math.Round(
                activeInvoices.Sum(resolveNetExclTaxBase) - creditNotes.Sum(resolveNetExclTaxBase),
                3, MidpointRounding.AwayFromZero);

            var vatCollected = Math.Round(
                activeInvoices.Sum(resolveTaxBase) - creditNotes.Sum(resolveTaxBase),
                3, MidpointRounding.AwayFromZero);

            var totalCostBase = Math.Round(
                activeInvoices.Sum(resolveCostBase) - creditNotes.Sum(resolveCostBase),
                3, MidpointRounding.AwayFromZero);

            var netGrossProfit = Math.Round(
                netSalesExclVatBase - totalCostBase,
                3, MidpointRounding.AwayFromZero);

            var totalLineProfitBase = Math.Round(
                activeInvoices.Sum(resolveLineProfitBase) - creditNotes.Sum(resolveLineProfitBase),
                3, MidpointRounding.AwayFromZero);

            var profitMarginPercent = netSalesExclVatBase > 0m
                ? Math.Round((netGrossProfit / netSalesExclVatBase) * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;

            // Sales breakdown by currency
            var salesByCurrency = activeInvoices
                .GroupBy(i => string.IsNullOrWhiteSpace(i.CurrencyCode) ? "KWD" : i.CurrencyCode.ToUpperInvariant())
                .Select(g => new
                {
                    currencyCode = g.Key,
                    invoicesCount = g.Count(),
                    originalTotal = Math.Round(g.Sum(i => i.GrandTotal), 3, MidpointRounding.AwayFromZero),
                    baseCurrencyTotal = Math.Round(g.Sum(resolveBaseTotal), 3, MidpointRounding.AwayFromZero),
                    vatTotal = Math.Round(g.Sum(i => i.TaxAmount > 0m ? i.TaxAmount : i.TotalTax), 3, MidpointRounding.AwayFromZero)
                })
                .OrderByDescending(x => x.baseCurrencyTotal)
                .ToList();

            // Top-performing salesmen
            var topSalesmen = activeInvoices
                .GroupBy(i => new
                {
                    SalesmanId = i.SalesmanId ?? 0,
                    SalesmanName = i.Salesman != null ? i.Salesman.FullName : (string.IsNullOrWhiteSpace(i.CreatedBy) ? "غير محدد" : i.CreatedBy),
                    SalesmanRole = i.Salesman != null ? i.Salesman.Role : "Staff"
                })
                .Select(g => new
                {
                    salesmanId = g.Key.SalesmanId,
                    salesmanName = g.Key.SalesmanName,
                    role = g.Key.SalesmanRole,
                    invoicesCount = g.Count(),
                    totalSalesBase = Math.Round(g.Sum(resolveBaseTotal), 3, MidpointRounding.AwayFromZero),
                    totalProfitBase = canViewMargins
                        ? (decimal?)Math.Round(g.Sum(resolveLineProfitBase), 3, MidpointRounding.AwayFromZero)
                        : null
                })
                .OrderByDescending(x => x.totalSalesBase)
                .Take(10)
                .ToList();

            // Low-stock alerts
            var lowStockAlerts = await _context.Products
                .AsNoTracking()
                .Where(p => p.IsActive && (p.StockQuantity <= p.ReorderLevel || p.StockQuantity < 10))
                .OrderBy(p => p.StockQuantity)
                .Take(15)
                .Select(p => new
                {
                    p.ProductID,
                    p.SKU,
                    p.ProductName,
                    p.StockQuantity,
                    p.ReorderLevel,
                    retailPrice = p.RetailPrice ?? p.UnitPrice
                })
                .ToListAsync();

            var productsCount = await _context.Products.CountAsync(p => p.IsActive);
            var customersCount = await _context.Customers.CountAsync();
            var salesOrdersCount = await _context.SalesOrders.CountAsync();

            return Ok(new
            {
                company = "New Trina Company",
                baseCurrency = "KWD",
                branchId = effectiveBranchId,
                canViewMargins,
                totalRevenueBase,
                netSalesExclVatBase,
                vatCollected,
                netGrossProfit = canViewMargins ? (decimal?)netGrossProfit : null,
                totalLineProfitBase = canViewMargins ? (decimal?)totalLineProfitBase : null,
                totalCostBase = canViewMargins ? (decimal?)totalCostBase : null,
                profitMarginPercent = canViewMargins ? (decimal?)profitMarginPercent : null,
                activeInvoicesCount = activeInvoices.Count,
                creditNotesCount = creditNotes.Count,
                productsCount,
                customersCount,
                salesOrdersCount,
                lowStockCount = lowStockAlerts.Count,
                salesByCurrency,
                topSalesmen,
                lowStockAlerts
            });
        }
    }
}
