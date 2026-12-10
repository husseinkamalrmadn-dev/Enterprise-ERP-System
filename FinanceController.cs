using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using System.Globalization;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales, ErpRoles.Warehouse, ErpRoles.User)]
    public class FinanceController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAccountingService _accountingService;
        private readonly BranchAccessService _branchAccess;

        public FinanceController(AppDbContext context, IAccountingService accountingService, BranchAccessService branchAccess)
        {
            _context = context;
            _accountingService = accountingService;
            _branchAccess = branchAccess;
        }

        // 1. GET: api/Finance/Summary
        [HttpGet("Summary")]
        [RequireRole(ErpRoles.Admin)]
        public async Task<ActionResult<FinanceSummaryDto>> GetFinanceSummary(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);

            // Date bounds
            var salesQuery = _context.SalesOrders.AsNoTracking().Where(s => s.Status != "Cancelled");
            var purchaseQuery = _context.PurchaseOrders.AsNoTracking().Where(p => p.Status != "Cancelled");
            var journalQuery = _context.JournalEntries.AsNoTracking().AsQueryable();
            var payrollQuery = _context.Payroll.AsNoTracking().Where(p => p.Status == "Paid");

            if (effectiveBranchId.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.BranchID == effectiveBranchId.Value);
                purchaseQuery = purchaseQuery.Where(p => p.BranchID == effectiveBranchId.Value);
                journalQuery = journalQuery.Where(j => j.BranchID == effectiveBranchId.Value);
            }

            if (startDate.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.OrderDate >= startDate.Value);
                purchaseQuery = purchaseQuery.Where(p => p.OrderDate >= startDate.Value);
                journalQuery = journalQuery.Where(j => j.TransactionDate >= startDate.Value);
                payrollQuery = payrollQuery.Where(p => p.PaymentDate >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                var eod = endDate.Value.Date.AddDays(1).AddTicks(-1);
                salesQuery = salesQuery.Where(s => s.OrderDate <= eod);
                purchaseQuery = purchaseQuery.Where(p => p.OrderDate <= eod);
                journalQuery = journalQuery.Where(j => j.TransactionDate <= eod);
                payrollQuery = payrollQuery.Where(p => p.PaymentDate <= eod);
            }

            // Sales Revenue: Total sales from SalesOrders + manual Income Journal Entries
            var salesOrdersTotal = await salesQuery.SumAsync(s => (decimal?)s.TotalAmount) ?? 0m;
            var incomeJournalTotal = await journalQuery.Where(j => j.Type == "Income").SumAsync(j => (decimal?)j.Amount) ?? 0m;
            var totalSalesRevenue = salesOrdersTotal + incomeJournalTotal;

            // Purchase Costs: Total from PurchaseOrders (Confirmed/Received) + manual Purchase Journal Entries (excluding auto-generated)
            var purchaseOrdersTotal = await purchaseQuery.SumAsync(p => (decimal?)p.TotalAmount) ?? 0m;
            var purchaseJournalTotal = await journalQuery.Where(j => j.Type == "Purchase" && (j.ReferenceNumber == null || !j.ReferenceNumber.StartsWith("PO-"))).SumAsync(j => (decimal?)j.Amount) ?? 0m;
            var totalPurchaseCosts = purchaseOrdersTotal + purchaseJournalTotal;

            // General Expenses: Journal Entries (Type: Expense) + Paid Employee Payroll
            var expensesJournalTotal = await journalQuery.Where(j => j.Type == "Expense" && (j.ReferenceNumber == null || !j.ReferenceNumber.StartsWith("PAY-"))).SumAsync(j => (decimal?)j.Amount) ?? 0m;
            var payrollTotal = await payrollQuery.SumAsync(p => (decimal?)p.NetSalary) ?? 0m;
            var totalExpenses = expensesJournalTotal + payrollTotal;

            // Calculated Net Profit / Loss = Revenue - Costs - Expenses
            var netProfit = totalSalesRevenue - totalPurchaseCosts - totalExpenses;
            var profitMargin = totalSalesRevenue > 0 
                ? Math.Round((netProfit / totalSalesRevenue) * 100, 2) 
                : 0m;

            // Monthly Trend Analysis for the last 6 months (Chart.js ready)
            var now = DateTime.Now;
            var monthlyTrends = new List<MonthlyTrendDto>();

            for (int i = 5; i >= 0; i--)
            {
                var monthStart = new DateTime(now.Year, now.Month, 1).AddMonths(-i);
                var monthEnd = monthStart.AddMonths(1).AddTicks(-1);
                var monthLabel = monthStart.ToString("MMM yyyy", new CultureInfo("ar-EG"));

                var monthlySalesQuery = _context.SalesOrders
                    .Where(s => s.Status != "Cancelled" && s.OrderDate >= monthStart && s.OrderDate <= monthEnd);
                if (effectiveBranchId.HasValue)
                {
                    monthlySalesQuery = monthlySalesQuery.Where(s => s.BranchID == effectiveBranchId.Value);
                }
                var mSales = await monthlySalesQuery.SumAsync(s => (decimal?)s.TotalAmount) ?? 0m;
                var mIncomeQuery = _context.JournalEntries
                    .Where(j => j.Type == "Income" && j.TransactionDate >= monthStart && j.TransactionDate <= monthEnd);
                if (effectiveBranchId.HasValue)
                {
                    mIncomeQuery = mIncomeQuery.Where(j => j.BranchID == effectiveBranchId.Value);
                }
                var mIncome = await mIncomeQuery.SumAsync(j => (decimal?)j.Amount) ?? 0m;

                var monthlyPurchasesQuery = _context.PurchaseOrders
                    .Where(p => p.Status != "Cancelled" && p.OrderDate >= monthStart && p.OrderDate <= monthEnd);
                if (effectiveBranchId.HasValue)
                {
                    monthlyPurchasesQuery = monthlyPurchasesQuery.Where(p => p.BranchID == effectiveBranchId.Value);
                }
                var mPurchases = await monthlyPurchasesQuery.SumAsync(p => (decimal?)p.TotalAmount) ?? 0m;

                var mExpensesQuery = _context.JournalEntries
                    .Where(j => j.Type == "Expense" && (j.ReferenceNumber == null || !j.ReferenceNumber.StartsWith("PAY-")) && j.TransactionDate >= monthStart && j.TransactionDate <= monthEnd);
                if (effectiveBranchId.HasValue)
                {
                    mExpensesQuery = mExpensesQuery.Where(j => j.BranchID == effectiveBranchId.Value);
                }
                var mExpenses = await mExpensesQuery.SumAsync(j => (decimal?)j.Amount) ?? 0m;
                var mPayroll = await _context.Payroll
                    .Where(p => p.Status == "Paid" && p.PaymentDate >= monthStart && p.PaymentDate <= monthEnd)
                    .SumAsync(p => (decimal?)p.NetSalary) ?? 0m;

                var mRev = mSales + mIncome;
                var mExp = mExpenses + mPayroll;
                var mNet = mRev - mPurchases - mExp;

                monthlyTrends.Add(new MonthlyTrendDto
                {
                    Month = monthLabel,
                    Revenue = mRev,
                    Purchases = mPurchases,
                    Expenses = mExp,
                    NetProfit = mNet
                });
            }

            // Recent 10 Journal Entries
            var recentQuery = _context.JournalEntries.AsNoTracking().AsQueryable();
            if (effectiveBranchId.HasValue)
            {
                recentQuery = recentQuery.Where(j => j.BranchID == effectiveBranchId.Value);
            }
            var recentEntries = await recentQuery
                .OrderByDescending(j => j.TransactionDate)
                .Take(10)
                .ToListAsync();

            return new FinanceSummaryDto
            {
                BranchID = effectiveBranchId,
                TotalSalesRevenue = totalSalesRevenue,
                TotalPurchaseCosts = totalPurchaseCosts,
                GeneralExpenses = totalExpenses,
                NetProfit = netProfit,
                ProfitMarginPercent = profitMargin,
                MonthlyTrends = monthlyTrends,
                RecentEntries = recentEntries
            };
        }

        // 2. GET: api/Finance/Entries - Query Journal Entries with filters
        [HttpGet("Entries")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<IEnumerable<JournalEntry>>> GetJournalEntries(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? type = null,
            [FromQuery] string? status = null,
            [FromQuery] bool? isPosted = null,
            [FromQuery] string? search = null,
            [FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            var isAdmin = ErpRoles.ResolveRole(HttpContext) == ErpRoles.Admin;
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى بيانات هذا الفرع." });
            }
            var accessibleBranchIds = isAdmin
                ? null
                : await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);

            var query = _context.JournalEntries
                .AsNoTracking()
                .Include(j => j.Lines)
                    .ThenInclude(l => l.Account)
                .Include(j => j.Lines)
                    .ThenInclude(l => l.CostCenter)
                .AsQueryable();

            if (effectiveBranchId.HasValue)
            {
                query = query.Where(j => j.BranchID == effectiveBranchId.Value);
            }
            else if (accessibleBranchIds != null)
            {
                query = query.Where(j => j.BranchID.HasValue && accessibleBranchIds.Contains(j.BranchID.Value));
            }

            if (startDate.HasValue)
            {
                query = query.Where(j => j.TransactionDate >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                var eod = endDate.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(j => j.TransactionDate <= eod);
            }

            if (!string.IsNullOrWhiteSpace(type))
            {
                var t = type.Trim().ToLower();
                query = query.Where(j => j.Type.ToLower() == t);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                var st = status.Trim().ToLower();
                query = query.Where(j => j.Status.ToLower() == st);
            }

            if (isPosted.HasValue)
            {
                query = query.Where(j => j.IsPosted == isPosted.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(j =>
                    j.Description.ToLower().Contains(s) ||
                    (j.EntryNumber != null && j.EntryNumber.ToLower().Contains(s)) ||
                    (j.ReferenceNumber != null && j.ReferenceNumber.ToLower().Contains(s)) ||
                    (j.CreatedBy != null && j.CreatedBy.ToLower().Contains(s)));
            }

            return await query.OrderByDescending(j => j.TransactionDate).ThenByDescending(j => j.EntryID).ToListAsync();
        }

        // 3. GET: api/Finance/Entries/5
        [HttpGet("Entries/{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<JournalEntry>> GetJournalEntry(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف القيد غير صالح." });
            }

            var entry = await _context.JournalEntries
                .AsNoTracking()
                .Include(j => j.Lines)
                    .ThenInclude(l => l.Account)
                .Include(j => j.Lines)
                    .ThenInclude(l => l.CostCenter)
                .FirstOrDefaultAsync(j => j.EntryID == id);

            if (entry == null)
            {
                return NotFound(new { message = $"القيد المالي #{id} غير موجود." });
            }
            if (entry.BranchID.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, entry.BranchID.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى بيانات هذا الفرع." });
            }
            if (!entry.BranchID.HasValue && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى قيد غير مرتبط بفرع." });
            }

            return Ok(entry);
        }

        // 4. POST: api/Finance/Entries - Create manual balanced double-entry journal entry
        [HttpPost("Entries")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<JournalEntry>> PostJournalEntry([FromBody] CreateJournalVoucherDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var entry = MapVoucherDto(dto);
                var (branchId, allowed, branchSelectionRequired) = await ResolveWriteBranchAsync(dto.BranchID);
                if (!allowed)
                {
                    return branchSelectionRequired
                        ? BadRequest(new { message = "يرجى اختيار الفرع قبل ترحيل القيد." })
                        : StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإنشاء قيود لهذا الفرع." });
                }
                entry.BranchID = branchId;
                var actor = ErpRoles.ResolveActorName(HttpContext);
                entry.CreatedBy = actor;
                if (string.IsNullOrWhiteSpace(entry.Description))
                {
                    return BadRequest(new { message = "بيان القيد المالي مطلوب إجبارياً." });
                }

                var posted = await _accountingService.PostJournalVoucherAsync(entry, actor);
                return CreatedAtAction(nameof(GetJournalEntry), new { id = posted.EntryID }, posted);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // 5. PUT: api/Finance/Entries/5 - Safe scalar update (legacy entries without GL lines only)
        [HttpPut("Entries/{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> PutJournalEntry(int id, [FromBody] JournalEntry entry)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف القيد غير صالح." });
            }

            var existing = await _context.JournalEntries
                .Include(j => j.Lines)
                .FirstOrDefaultAsync(j => j.EntryID == id);

            if (existing == null)
            {
                return NotFound(new { message = $"القيد المالي #{id} غير موجود." });
            }
            if (existing.BranchID.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, existing.BranchID.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بتعديل بيانات هذا الفرع." });
            }
            if (!existing.BranchID.HasValue && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بتعديل قيد غير مرتبط بفرع." });
            }

            if (existing.IsPosted && existing.Lines.Any())
            {
                return BadRequest(new { message = "لا يمكن تعديل قيد محاسبي مرحّل في دفتر الأستاذ العام. يمكنك عكس القيد وإنشاء قيد جديد بدلاً من ذلك." });
            }

            if (entry.Amount <= 0)
            {
                return BadRequest(new { message = "مبلغ القيد يجب أن يكون أكبر من صفر." });
            }

            entry.EntryID = id;
            if (entry.BranchID.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, entry.BranchID.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بنقل القيد إلى هذا الفرع." });
            }
            entry.BranchID ??= existing.BranchID;
            if (entry.TransactionDate == default)
            {
                entry.TransactionDate = existing.TransactionDate;
            }

            _context.Entry(existing).CurrentValues.SetValues(entry);
            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "JournalEntry",
                id.ToString(),
                $"تم تعديل القيد المالي #{id}: {entry.Description} بمبلغ {entry.Amount:N2} ج.م"
            );

            return NoContent();
        }

        // 6. DELETE: api/Finance/Entries/5
        [HttpDelete("Entries/{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> DeleteJournalEntry(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف القيد غير صالح." });
            }

            var entry = await _context.JournalEntries
                .Include(j => j.Lines)
                .FirstOrDefaultAsync(j => j.EntryID == id);

            if (entry == null)
            {
                return NotFound(new { message = $"القيد المالي #{id} غير موجود." });
            }
            if (entry.BranchID.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, entry.BranchID.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بحذف بيانات هذا الفرع." });
            }
            if (!entry.BranchID.HasValue && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بحذف قيد غير مرتبط بفرع." });
            }

            if (entry.IsPosted && entry.Lines.Any())
            {
                return BadRequest(new { message = "لا يمكن حذف قيد محاسبي مرحّل. يرجى استخدام وظيفة عكس القيد (Reverse) للحفاظ على سلامة التدقيق المالي." });
            }

            _context.JournalEntries.Remove(entry);
            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "DELETE",
                "JournalEntry",
                id.ToString(),
                $"تم حذف القيد المالي #{id}: {entry.Description}"
            );

            return NoContent();
        }

        // 7. GET: api/Finance/TrialBalance - ميزان المراجعة
        [HttpGet("TrialBalance")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<TrialBalanceReportDto>> GetTrialBalance(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى بيانات هذا الفرع." });
            }
            var accessibleBranchIds = ErpRoles.ResolveRole(HttpContext) == ErpRoles.Admin
                ? null
                : await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
            var report = await _accountingService.GetTrialBalanceAsync(startDate, endDate, effectiveBranchId, accessibleBranchIds);
            return Ok(report);
        }

        // 8. GET: api/Finance/IncomeStatement - قائمة الدخل
        [HttpGet("IncomeStatement")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<IncomeStatementReportDto>> GetIncomeStatement(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى بيانات هذا الفرع." });
            }
            var accessibleBranchIds = ErpRoles.ResolveRole(HttpContext) == ErpRoles.Admin
                ? null
                : await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
            var report = await _accountingService.GetIncomeStatementAsync(startDate, endDate, effectiveBranchId, accessibleBranchIds);
            return Ok(report);
        }

        // 8.1 GET: api/Finance/BalanceSheet - الميزانية العمومية
        [HttpGet("BalanceSheet")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<BalanceSheetReportDto>> GetBalanceSheet(
            [FromQuery] DateTime? asOfDate = null,
            [FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى بيانات هذا الفرع." });
            }
            var accessibleBranchIds = ErpRoles.ResolveRole(HttpContext) == ErpRoles.Admin
                ? null
                : await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
            var report = await _accountingService.GetBalanceSheetAsync(asOfDate, effectiveBranchId, accessibleBranchIds);
            return Ok(report);
        }

        [HttpGet("Forecast")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<FinanceForecastDto>> GetFinanceForecast(
            [FromQuery] int historyMonths = 12,
            [FromQuery] int forecastMonths = 3,
            [FromQuery] int? branchId = null)
        {
            var forecastingEnabled = await _context.Tenants
                .Where(tenant => tenant.TenantId == _context.TenantScopeId)
                .Select(tenant => tenant.SubscriptionPlan!.IncludesForecasting)
                .FirstOrDefaultAsync();
            if (!forecastingEnabled)
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    code = "PLAN_FEATURE_UNAVAILABLE",
                    message = "Financial forecasting is not included in the current workspace plan."
                });

            if (historyMonths < 1 || historyMonths > 36 ||
                forecastMonths < 1 || forecastMonths > 12)
            {
                return BadRequest(new { message = "الفترة التاريخية يجب أن تكون من 1 إلى 36 شهراً والتوقع من 1 إلى 12 شهراً." });
            }

            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            if (effectiveBranchId.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعرض توقعات هذا الفرع." });
            }

            var accessibleBranchIds = ErpRoles.ResolveRole(HttpContext) == ErpRoles.Admin
                ? null
                : await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
            var historyEnd = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var historyStart = historyEnd.AddMonths(-historyMonths);
            var linesQuery = _context.JournalEntryLines
                .AsNoTracking()
                .Where(line => line.JournalEntry != null &&
                               line.Account != null &&
                               (line.JournalEntry.IsPosted ||
                                line.JournalEntry.Status == "Posted" ||
                                line.JournalEntry.Status == "Reversed") &&
                               line.JournalEntry.TransactionDate >= historyStart &&
                               line.JournalEntry.TransactionDate < historyEnd);

            if (effectiveBranchId.HasValue)
            {
                linesQuery = linesQuery.Where(line => line.JournalEntry!.BranchID == effectiveBranchId.Value);
            }
            else if (accessibleBranchIds != null)
            {
                linesQuery = linesQuery.Where(line => line.JournalEntry!.BranchID.HasValue &&
                    accessibleBranchIds.Contains(line.JournalEntry.BranchID.Value));
            }

            var monthlyTotals = await linesQuery
                .GroupBy(line => new
                {
                    Year = line.JournalEntry!.TransactionDate.Year,
                    Month = line.JournalEntry.TransactionDate.Month,
                    AccountType = line.Account!.AccountType
                })
                .Select(group => new
                {
                    group.Key.Year,
                    group.Key.Month,
                    group.Key.AccountType,
                    Debit = group.Sum(line => line.Debit),
                    Credit = group.Sum(line => line.Credit)
                })
                .ToListAsync();

            var historical = Enumerable.Range(0, historyMonths)
                .Select(offset => historyStart.AddMonths(offset))
                .Select(month =>
                {
                    var monthTotals = monthlyTotals.Where(total =>
                        total.Year == month.Year && total.Month == month.Month);
                    var revenue = monthTotals
                        .Where(total => total.AccountType == "Revenue")
                        .Sum(total => total.Credit - total.Debit);
                    var expenses = monthTotals
                        .Where(total => total.AccountType == "Expense")
                        .Sum(total => total.Debit - total.Credit);
                    return new FinanceForecastMonthDto
                    {
                        Month = month.ToString("yyyy-MM"),
                        Revenue = Math.Round(revenue, 2, MidpointRounding.AwayFromZero),
                        Expenses = Math.Round(expenses, 2, MidpointRounding.AwayFromZero),
                        NetProfit = Math.Round(revenue - expenses, 2, MidpointRounding.AwayFromZero)
                    };
                })
                .ToList();

            var observedMonths = historical.Count(month => month.Revenue != 0m || month.Expenses != 0m);
            var useTrend = observedMonths >= 3 && historyMonths >= 3;
            var forecasts = new List<FinanceForecastMonthDto>();
            for (var index = 0; index < forecastMonths; index++)
            {
                var forecastDate = historyEnd.AddMonths(index);
                var revenue = ForecastValue(historical.Select(month => month.Revenue).ToArray(), index, useTrend);
                var expenses = ForecastValue(historical.Select(month => month.Expenses).ToArray(), index, useTrend);
                var projectedRevenue = Math.Round(Math.Max(0m, revenue), 2, MidpointRounding.AwayFromZero);
                var projectedExpenses = Math.Round(Math.Max(0m, expenses), 2, MidpointRounding.AwayFromZero);
                forecasts.Add(new FinanceForecastMonthDto
                {
                    Month = forecastDate.ToString("yyyy-MM"),
                    Revenue = projectedRevenue,
                    Expenses = projectedExpenses,
                    NetProfit = projectedRevenue - projectedExpenses
                });
            }

            return Ok(new FinanceForecastDto
            {
                BranchID = effectiveBranchId,
                HistoryStart = historyStart,
                HistoryEnd = historyEnd.AddDays(-1),
                HistoryMonths = historyMonths,
                ForecastMonths = forecastMonths,
                ObservedMonths = observedMonths,
                Method = observedMonths == 0 ? "NoHistory" : useTrend ? "LinearTrend" : "HistoricalAverage",
                Historical = historical,
                Forecast = forecasts
            });
        }

        // 9. POST: api/Finance/JournalVouchers - ترحيل قيد يومية متزن
        [HttpPost("JournalVouchers")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<JournalEntry>> PostJournalVoucher([FromBody] CreateJournalVoucherDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var voucher = MapVoucherDto(dto);
                var (branchId, allowed, branchSelectionRequired) = await ResolveWriteBranchAsync(dto.BranchID);
                if (!allowed)
                {
                    return branchSelectionRequired
                        ? BadRequest(new { message = "يرجى اختيار الفرع قبل ترحيل القيد." })
                        : StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإنشاء قيود لهذا الفرع." });
                }
                voucher.BranchID = branchId;
                var actor = ErpRoles.ResolveActorName(HttpContext);
                voucher.CreatedBy = actor;
                if (string.IsNullOrWhiteSpace(voucher.Description))
                {
                    return BadRequest(new { message = "بيان القيد المالي مطلوب إجبارياً." });
                }

                var posted = await _accountingService.PostJournalVoucherAsync(voucher, actor);
                return CreatedAtAction(nameof(GetJournalEntry), new { id = posted.EntryID }, posted);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // 10. GET: api/Finance/JournalVouchers/5 - تفاصيل القيد مع البنود والحسابات ومراكز التكلفة
        [HttpGet("JournalVouchers/{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<JournalEntry>> GetJournalVoucher(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف القيد غير صالح." });
            }

            var entry = await _context.JournalEntries
                .AsNoTracking()
                .Include(j => j.Lines)
                    .ThenInclude(l => l.Account)
                .Include(j => j.Lines)
                    .ThenInclude(l => l.CostCenter)
                .FirstOrDefaultAsync(j => j.EntryID == id);

            if (entry == null)
            {
                return NotFound(new { message = $"القيد المالي #{id} غير موجود." });
            }
            if (entry.BranchID.HasValue &&
                !await _branchAccess.CanAccessBranchAsync(HttpContext, entry.BranchID.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى بيانات هذا الفرع." });
            }
            if (!entry.BranchID.HasValue && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى قيد غير مرتبط بفرع." });
            }

            return Ok(entry);
        }

        // 11. POST: api/Finance/JournalVouchers/5/Reverse - عكس قيد اليومية
        [HttpPost("JournalVouchers/{id:int}/Reverse")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> ReverseJournalVoucher(int id, [FromQuery] string? reason = null)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف القيد غير صالح." });
            }

            try
            {
                var entry = await _context.JournalEntries
                    .AsNoTracking()
                    .FirstOrDefaultAsync(journal => journal.EntryID == id);
                if (entry == null)
                {
                    return NotFound(new { message = $"القيد المالي #{id} غير موجود." });
                }
                if (entry.BranchID.HasValue &&
                    !await _branchAccess.CanAccessBranchAsync(HttpContext, entry.BranchID.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعكس قيد لهذا الفرع." });
                }
                if (!entry.BranchID.HasValue && ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بعكس قيد غير مرتبط بفرع." });
                }

                var actor = ErpRoles.ResolveActorName(HttpContext);
                var revVoucher = await _accountingService.ReverseJournalVoucherAsync(id, reason, actor);
                return Ok(new
                {
                    message = "تم عكس القيد بنجاح",
                    reversedEntryId = id,
                    reversalVoucherId = revVoucher.EntryID,
                    reversalEntryNumber = revVoucher.EntryNumber
                });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // 12. POST: api/Finance/Receipts - سند قبض مالي متزن
        [HttpPost("Receipts")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<JournalEntry>> PostReceipt([FromBody] ReceiptPaymentRequestDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var actor = ErpRoles.ResolveActorName(HttpContext);
                var (branchId, allowed, branchSelectionRequired) = await ResolveWriteBranchAsync(dto.BranchID);
                if (!allowed)
                {
                    return branchSelectionRequired
                        ? BadRequest(new { message = "يرجى اختيار الفرع قبل ترحيل سند القبض." })
                        : StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإنشاء سندات لهذا الفرع." });
                }
                dto.BranchID = branchId;
                dto.CreatedBy = actor;
                var posted = await _accountingService.PostReceiptAsync(dto, actor);
                return CreatedAtAction(nameof(GetJournalEntry), new { id = posted.EntryID }, posted);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // 13. POST: api/Finance/Payments - سند صرف مالي متزن
        [HttpPost("Payments")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<JournalEntry>> PostPayment([FromBody] ReceiptPaymentRequestDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var actor = ErpRoles.ResolveActorName(HttpContext);
                var (branchId, allowed, branchSelectionRequired) = await ResolveWriteBranchAsync(dto.BranchID);
                if (!allowed)
                {
                    return branchSelectionRequired
                        ? BadRequest(new { message = "يرجى اختيار الفرع قبل ترحيل سند الصرف." })
                        : StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بإنشاء سندات لهذا الفرع." });
                }
                dto.BranchID = branchId;
                dto.CreatedBy = actor;
                var posted = await _accountingService.PostPaymentAsync(dto, actor);
                return CreatedAtAction(nameof(GetJournalEntry), new { id = posted.EntryID }, posted);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        private async Task<(int? BranchId, bool Allowed, bool BranchSelectionRequired)> ResolveWriteBranchAsync(int? requestedBranchId)
        {
            var branchId = ErpBranch.ResolveBranchId(HttpContext, requestedBranchId);
            if (branchId.HasValue)
            {
                return (branchId, await _branchAccess.CanAccessBranchAsync(HttpContext, branchId.Value), false);
            }

            if (ErpRoles.ResolveRole(HttpContext) == ErpRoles.Admin)
            {
                return (null, true, false);
            }

            var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
            if (accessibleBranchIds.Count == 1)
            {
                return (accessibleBranchIds[0], true, false);
            }

            return (null, false, accessibleBranchIds.Count > 1);
        }

        private static decimal ForecastValue(decimal[] values, int monthsAhead, bool useTrend)
        {
            if (values.Length == 0)
            {
                return 0m;
            }

            var average = values.Average();
            if (!useTrend || values.Length < 3)
            {
                return average;
            }

            var meanX = (values.Length - 1) / 2d;
            var meanY = (double)average;
            var numerator = 0d;
            var denominator = 0d;
            for (var index = 0; index < values.Length; index++)
            {
                var xDelta = index - meanX;
                numerator += xDelta * ((double)values[index] - meanY);
                denominator += xDelta * xDelta;
            }

            var slope = denominator == 0d ? 0d : numerator / denominator;
            var projected = meanY + slope * (values.Length + monthsAhead - meanX);
            return (decimal)projected;
        }

        private static JournalEntry MapVoucherDto(CreateJournalVoucherDto dto)
        {
            var entryDate = dto.TransactionDate ?? dto.EntryDate ?? DateTime.Now;
            var sourceDoc = dto.SourceDocument ?? dto.ReferenceType ?? "Manual";
            var sourceDocId = dto.SourceDocumentID ?? dto.ReferenceId;

            return new JournalEntry
            {
                EntryNumber = dto.EntryNumber,
                TransactionDate = entryDate == default ? DateTime.Now : entryDate,
                Description = dto.Description?.Trim() ?? string.Empty,
                Type = string.IsNullOrWhiteSpace(dto.Type) ? "General" : dto.Type.Trim(),
                Status = "Posted",
                IsPosted = true,
                ReferenceNumber = dto.ReferenceNumber,
                SourceDocument = sourceDoc,
                SourceDocumentID = sourceDocId,
                BranchID = dto.BranchID,
                CreatedBy = string.IsNullOrWhiteSpace(dto.CreatedBy) ? "System Admin" : dto.CreatedBy.Trim(),
                Lines = (dto.Lines ?? new List<CreateJournalVoucherLineDto>()).Select(l => new JournalEntryLine
                {
                    AccountID = l.AccountID ?? 0,
                    Debit = l.Debit,
                    Credit = l.Credit,
                    Description = l.Description ?? l.Memo,
                    CostCenterID = l.CostCenterID
                }).ToList()
            };
        }
    }

    public class CreateJournalVoucherDto
    {
        public string? EntryNumber { get; set; }
        public DateTime? TransactionDate { get; set; }
        public DateTime? EntryDate { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Type { get; set; }
        public string? ReferenceNumber { get; set; }
        public string? SourceDocument { get; set; }
        public string? ReferenceType { get; set; }
        public int? SourceDocumentID { get; set; }
        public int? ReferenceId { get; set; }
        public int? BranchID { get; set; }
        public string? CreatedBy { get; set; }
        public List<CreateJournalVoucherLineDto> Lines { get; set; } = new();
    }

    public class CreateJournalVoucherLineDto
    {
        // Case-insensitive JSON binding maps client payloads like "accountId" / "costCenterId" here.
        public int? AccountID { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public string? Description { get; set; }
        public string? Memo { get; set; }
        public int? CostCenterID { get; set; }
    }

    public class FinanceSummaryDto
    {
        public int? BranchID { get; set; }
        public decimal TotalSalesRevenue { get; set; }
        public decimal TotalPurchaseCosts { get; set; }
        public decimal GeneralExpenses { get; set; }
        public decimal NetProfit { get; set; }
        public decimal ProfitMarginPercent { get; set; }
        public List<MonthlyTrendDto> MonthlyTrends { get; set; } = new();
        public List<JournalEntry> RecentEntries { get; set; } = new();
    }

    public class MonthlyTrendDto
    {
        public string Month { get; set; } = string.Empty;
        public decimal Revenue { get; set; }
        public decimal Purchases { get; set; }
        public decimal Expenses { get; set; }
        public decimal NetProfit { get; set; }
    }

    public class FinanceForecastDto
    {
        public int? BranchID { get; set; }
        public DateTime HistoryStart { get; set; }
        public DateTime HistoryEnd { get; set; }
        public int HistoryMonths { get; set; }
        public int ForecastMonths { get; set; }
        public int ObservedMonths { get; set; }
        public string Method { get; set; } = string.Empty;
        public List<FinanceForecastMonthDto> Historical { get; set; } = new();
        public List<FinanceForecastMonthDto> Forecast { get; set; } = new();
    }

    public class FinanceForecastMonthDto
    {
        public string Month { get; set; } = string.Empty;
        public decimal Revenue { get; set; }
        public decimal Expenses { get; set; }
        public decimal NetProfit { get; set; }
    }
}
