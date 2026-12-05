using EnterpriseERP.API.Data;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Services
{
    public interface IAccountingService
    {
        Task<JournalEntry> PostJournalVoucherAsync(JournalEntry entry, string performedBy = "System Admin");
        Task<JournalEntry> PostPurchaseOrderAsync(PurchaseOrder order, string supplierName, string performedBy = "System Admin");
        Task<JournalEntry> PostSalesOrderAsync(SalesOrder order, string performedBy = "System Admin");
        Task<JournalEntry> PostPayrollAsync(Payroll payroll, string employeeName, string performedBy = "System Admin");
        Task<JournalEntry?> PostSalesInvoiceAsync(Invoice invoice, string performedBy = "System Admin");
        Task<JournalEntry?> PostSalesReturnAsync(Invoice returnInvoice, string performedBy = "System Admin");
        Task<JournalEntry?> PostInvoicePaymentAsync(Invoice invoice, decimal amount, string paymentMethod = "Cash", string performedBy = "System Admin");
        Task<JournalEntry> PostReceiptAsync(ReceiptPaymentRequestDto request, string performedBy = "System Admin");
        Task<JournalEntry> PostPaymentAsync(ReceiptPaymentRequestDto request, string performedBy = "System Admin");
        Task<JournalEntry> ReverseJournalVoucherAsync(int entryId, string? reason = null, string performedBy = "System Accountant");
        Task<TrialBalanceReportDto> GetTrialBalanceAsync(DateTime? startDate = null, DateTime? endDate = null, int? branchId = null, IReadOnlyCollection<int>? allowedBranchIds = null);
        Task<IncomeStatementReportDto> GetIncomeStatementAsync(DateTime? startDate = null, DateTime? endDate = null, int? branchId = null, IReadOnlyCollection<int>? allowedBranchIds = null);
        Task<BalanceSheetReportDto> GetBalanceSheetAsync(DateTime? asOfDate = null, int? branchId = null, IReadOnlyCollection<int>? allowedBranchIds = null);
    }

    public class AccountingService : IAccountingService
    {
        private readonly AppDbContext _context;

        public AccountingService(AppDbContext context)
        {
            _context = context;
        }

        private async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> operation)
        {
            if (_context.Database.CurrentTransaction != null)
            {
                return await operation();
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var result = await operation();
                await transaction.CommitAsync();
                return result;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        private async Task<string> GenerateUniqueEntryNumberAsync(string prefix = "JV")
        {
            var datePart = DateTime.Now.ToString("yyyyMM");
            var seq = (await _context.JournalEntries.CountAsync()) + 1;
            string candidate;
            do
            {
                candidate = $"{prefix}-{datePart}-{seq:D4}";
                seq++;
            }
            while (await _context.JournalEntries.AnyAsync(e => e.EntryNumber == candidate));

            return candidate;
        }

        public async Task<JournalEntry> PostJournalVoucherAsync(JournalEntry entry, string performedBy = "System Admin")
        {
            return await ExecuteInTransactionAsync(async () =>
            {
                if (entry.Lines == null || entry.Lines.Count < 2)
                {
                    throw new InvalidOperationException("يجب أن يحتوي القيد المحاسبي على طرفين على الأقل (مدين ودائن).");
                }

                foreach (var line in entry.Lines)
                {
                    if (line.Debit < 0 || line.Credit < 0)
                    {
                        throw new InvalidOperationException("لا يمكن أن تكون قيم المدين أو الدائن سالبة.");
                    }

                    if (line.Debit == 0 && line.Credit == 0)
                    {
                        throw new InvalidOperationException("يجب إدخال قيمة مدينة أو دائنة لكل سطر في القيد المحاسبي.");
                    }

                    if (line.Debit > 0 && line.Credit > 0)
                    {
                        throw new InvalidOperationException("لا يمكن أن يحتوي السطر الواحد على قيمة مدينة ودائنة معاً.");
                    }

                    line.Debit = Math.Round(line.Debit, 2, MidpointRounding.AwayFromZero);
                    line.Credit = Math.Round(line.Credit, 2, MidpointRounding.AwayFromZero);
                    if (line.Debit == 0 && line.Credit == 0)
                    {
                        throw new InvalidOperationException("يجب أن تبقى قيمة المدين أو الدائن أكبر من صفر بعد التقريب إلى منزلتين.");
                    }
                }

                var totalDebit = entry.Lines.Sum(l => l.Debit);
                var totalCredit = entry.Lines.Sum(l => l.Credit);

                if (totalDebit != totalCredit)
                {
                    throw new InvalidOperationException($"القيد غير متزن! إجمالي المدين ({totalDebit:N2}) لا يساوي إجمالي الدائن ({totalCredit:N2}). الفرق: {Math.Abs(totalDebit - totalCredit):N2}");
                }

                if (totalDebit <= 0)
                {
                    throw new InvalidOperationException("يجب أن يكون إجمالي مبالغ القيد أكبر من صفر.");
                }

                // Verify all accounts exist, are active, and allow direct posting
                var accountIds = entry.Lines.Select(l => l.AccountID).Distinct().ToList();
                var accounts = await _context.Accounts
                    .Where(a => accountIds.Contains(a.AccountID))
                    .ToDictionaryAsync(a => a.AccountID);

                foreach (var line in entry.Lines)
                {
                    if (!accounts.TryGetValue(line.AccountID, out var acc))
                    {
                        throw new InvalidOperationException($"الحساب المحاسبي رقم #{line.AccountID} غير موجود.");
                    }

                    if (!acc.IsActive)
                    {
                        throw new InvalidOperationException($"الحساب المحاسبي ({acc.AccountCode} - {acc.AccountNameAr}) معطل ولا يقبل العمليات.");
                    }

                    if (!acc.IsPostingAllowed)
                    {
                        throw new InvalidOperationException($"الحساب المحاسبي ({acc.AccountCode} - {acc.AccountNameAr}) حساب تجميعي رئيسي ولا يقبل القيود المباشرة.");
                    }
                }

                // Verify all referenced cost centers exist and are active
                var costCenterIds = entry.Lines
                    .Where(l => l.CostCenterID.HasValue && l.CostCenterID.Value > 0)
                    .Select(l => l.CostCenterID!.Value)
                    .Distinct()
                    .ToList();

                if (costCenterIds.Count > 0)
                {
                    var costCenters = await _context.CostCenters
                        .Where(cc => costCenterIds.Contains(cc.CostCenterID))
                        .ToDictionaryAsync(cc => cc.CostCenterID);

                    foreach (var ccId in costCenterIds)
                    {
                        if (!costCenters.TryGetValue(ccId, out var cc))
                        {
                            throw new InvalidOperationException($"مركز التكلفة رقم #{ccId} غير موجود.");
                        }

                        if (!cc.IsActive)
                        {
                            throw new InvalidOperationException($"مركز التكلفة ({cc.Code} - {cc.Name}) معطل ولا يمكن استخدامه.");
                        }
                    }
                }

                foreach (var line in entry.Lines)
                {
                    if (line.CostCenterID <= 0)
                    {
                        line.CostCenterID = null;
                    }
                }

                if (entry.BranchID.HasValue && entry.BranchID.Value <= 0)
                {
                    throw new InvalidOperationException("معرّف الفرع غير صالح.");
                }

                if (entry.BranchID.HasValue)
                {
                    var branch = await _context.Branches.FindAsync(entry.BranchID.Value);
                    if (branch == null)
                    {
                        throw new InvalidOperationException($"الفرع رقم #{entry.BranchID.Value} غير موجود.");
                    }
                    if (!branch.IsActive)
                    {
                        throw new InvalidOperationException($"الفرع ({branch.Code} - {branch.NameAr}) معطل ولا يقبل القيود.");
                    }
                }
                else
                {
                    entry.BranchID = null;
                }

                if (string.IsNullOrWhiteSpace(entry.EntryNumber))
                {
                    entry.EntryNumber = await GenerateUniqueEntryNumberAsync("JV");
                }
                else
                {
                    entry.EntryNumber = entry.EntryNumber.Trim();
                    var duplicateNumber = await _context.JournalEntries.AnyAsync(e => e.EntryNumber == entry.EntryNumber);
                    if (duplicateNumber)
                    {
                        throw new InvalidOperationException($"رقم القيد '{entry.EntryNumber}' مستخدم مسبقاً.");
                    }
                }

                if (entry.TransactionDate == default)
                {
                    entry.TransactionDate = DateTime.Now;
                }

                if (string.IsNullOrWhiteSpace(entry.Type))
                {
                    entry.Type = "General";
                }

                entry.Amount = totalDebit;
                entry.Status = "Posted";
                entry.IsPosted = true;
                entry.CreatedBy = string.IsNullOrWhiteSpace(performedBy) ? "System Admin" : performedBy;

                _context.JournalEntries.Add(entry);
                await _context.SaveChangesAsync();

                await AuditHelper.LogAsync(
                    _context,
                    "CREATE",
                    "JournalEntry",
                    entry.EntryID.ToString(),
                    $"تم ترحيل قيد يومية متزن #{entry.EntryNumber}: {entry.Description} بمبلغ {entry.Amount:N2} ج.م",
                    entry.CreatedBy
                );

                return entry;
            });
        }

        public async Task<JournalEntry> PostPurchaseOrderAsync(PurchaseOrder order, string supplierName, string performedBy = "System Admin")
        {
            return await ExecuteInTransactionAsync(async () =>
            {
                if (order.TotalAmount <= 0m)
                {
                    throw new InvalidOperationException("قيمة أمر الشراء المؤكد يجب أن تكون أكبر من صفر.");
                }

                if (await _context.JournalEntries.AnyAsync(entry =>
                        entry.SourceDocument == "PurchaseOrder" && entry.SourceDocumentID == order.PurchaseOrderID))
                {
                    throw new InvalidOperationException($"تم ترحيل أمر الشراء #{order.OrderNumber} محاسبياً مسبقاً.");
                }

                var inventoryAccount = await GetAccountByCodeAsync("101040", "مخزون البضاعة بالمستودعات", "Inventory", "Asset", "Debit");
                var payableAccount = await GetAccountByCodeAsync("201010", "حسابات الموردين والدائنون", "Accounts Payable", "Liability", "Credit");
                var amount = Math.Round(order.TotalAmount, 2, MidpointRounding.AwayFromZero);
                var entry = new JournalEntry
                {
                    TransactionDate = order.OrderDate,
                    Description = $"قيد فاتورة مشتريات #{order.OrderNumber} من {supplierName}",
                    Type = "Purchase",
                    ReferenceNumber = order.OrderNumber,
                    SourceDocument = "PurchaseOrder",
                    SourceDocumentID = order.PurchaseOrderID,
                    BranchID = order.BranchID,
                    Lines = new List<JournalEntryLine>
                    {
                        new() { AccountID = inventoryAccount.AccountID, Debit = amount, Description = $"إضافة مخزون من أمر الشراء #{order.OrderNumber}" },
                        new() { AccountID = payableAccount.AccountID, Credit = amount, Description = $"مستحق للمورد {supplierName}" }
                    }
                };

                return await PostJournalVoucherAsync(entry, performedBy);
            });
        }

        public async Task<JournalEntry> PostSalesOrderAsync(SalesOrder order, string performedBy = "System Admin")
        {
            return await ExecuteInTransactionAsync(async () =>
            {
                if (await _context.JournalEntries.AnyAsync(entry =>
                        entry.SourceDocument == "SalesOrder" && entry.SourceDocumentID == order.OrderID))
                {
                    throw new InvalidOperationException($"تم ترحيل أمر البيع #{order.OrderNumber} محاسبياً مسبقاً.");
                }

                var rate = order.ExchangeRate > 0m ? order.ExchangeRate : 1m;
                var total = Math.Round(order.BaseCurrencyTotal > 0m ? order.BaseCurrencyTotal : order.TotalAmount * rate, 2, MidpointRounding.AwayFromZero);
                var tax = Math.Round(order.TaxAmount * rate, 2, MidpointRounding.AwayFromZero);
                if (total <= 0m || tax < 0m || tax > total)
                {
                    throw new InvalidOperationException("إجمالي أمر البيع أو الضريبة غير صالح للترحيل المحاسبي.");
                }

                var receivableAccount = await GetAccountByCodeAsync("101030", "حسابات العملاء والمدينون", "Accounts Receivable", "Asset", "Debit");
                var revenueAccount = await GetAccountByCodeAsync("401000", "إيرادات مبيعات الأجهزة والبرمجيات", "Sales Revenue", "Revenue", "Credit");
                var vatAccount = await GetAccountByCodeAsync("201020", "ضريبة القيمة المضافة مخرجات مستحقة", "VAT Output Payable", "Liability", "Credit");
                var lines = new List<JournalEntryLine>
                {
                    new() { AccountID = receivableAccount.AccountID, Debit = total, Description = $"مستحق أمر البيع #{order.OrderNumber}" }
                };
                var netRevenue = total - tax;
                if (netRevenue > 0m)
                {
                    lines.Add(new JournalEntryLine
                    {
                        AccountID = revenueAccount.AccountID,
                        Credit = netRevenue,
                        Description = $"إيراد أمر البيع #{order.OrderNumber}"
                    });
                }
                if (tax > 0m)
                {
                    lines.Add(new JournalEntryLine
                    {
                        AccountID = vatAccount.AccountID,
                        Credit = tax,
                        Description = $"ضريبة أمر البيع #{order.OrderNumber}"
                    });
                }

                var entry = new JournalEntry
                {
                    TransactionDate = order.OrderDate,
                    Description = $"قيد إيراد أمر بيع #{order.OrderNumber} ({order.CurrencyCode})",
                    Type = "Sale",
                    ReferenceNumber = order.OrderNumber,
                    SourceDocument = "SalesOrder",
                    SourceDocumentID = order.OrderID,
                    BranchID = order.BranchID,
                    Lines = lines
                };
                return await PostJournalVoucherAsync(entry, performedBy);
            });
        }

        public async Task<JournalEntry> PostPayrollAsync(Payroll payroll, string employeeName, string performedBy = "System Admin")
        {
            return await ExecuteInTransactionAsync(async () =>
            {
                if (payroll.NetSalary <= 0m)
                {
                    throw new InvalidOperationException("صافي الراتب يجب أن يكون أكبر من صفر لترحيله محاسبياً.");
                }

                if (await _context.JournalEntries.AnyAsync(entry =>
                        entry.SourceDocument == "Payroll" && entry.SourceDocumentID == payroll.PayrollID))
                {
                    throw new InvalidOperationException($"تم ترحيل مسير الراتب #{payroll.PayrollID} محاسبياً مسبقاً.");
                }

                var salaryAccount = await GetAccountByCodeAsync("601000", "مصروفات الرواتب والأجور", "Salaries & Wages Expense", "Expense", "Debit");
                var cashAccount = await GetAccountByCodeAsync("101010", "الخزينة والصندوق الرئيسي", "Cash on Hand", "Asset", "Debit");
                var amount = Math.Round(payroll.NetSalary, 2, MidpointRounding.AwayFromZero);
                var entry = new JournalEntry
                {
                    TransactionDate = payroll.PaymentDate,
                    Description = $"صرف راتب الموظف: {employeeName} عن شهر {payroll.PaymentDate:yyyy-MM}",
                    Amount = amount,
                    Type = "Expense",
                    ReferenceNumber = $"PAY-{payroll.PayrollID}",
                    SourceDocument = "Payroll",
                    SourceDocumentID = payroll.PayrollID,
                    Lines = new List<JournalEntryLine>
                    {
                        new() { AccountID = salaryAccount.AccountID, Debit = amount, Description = $"مصروف راتب {employeeName}" },
                        new() { AccountID = cashAccount.AccountID, Credit = amount, Description = $"صرف راتب {employeeName}" }
                    }
                };
                return await PostJournalVoucherAsync(entry, performedBy);
            });
        }

        public async Task<JournalEntry?> PostSalesInvoiceAsync(Invoice invoice, string performedBy = "System Admin")
        {
            return await ExecuteInTransactionAsync(async () =>
            {
                var arAccount = await GetAccountByCodeAsync("101030", "حسابات العملاء والمدينون", "Accounts Receivable", "Asset", "Debit");
                var cashAccount = await GetAccountByCodeAsync("101010", "الخزينة والصندوق الرئيسي", "Cash on Hand", "Asset", "Debit");
                var salesRevenueAccount = await GetAccountByCodeAsync("401000", "إيرادات مبيعات الأجهزة والبرمجيات", "Sales Revenue", "Revenue", "Credit");
                var vatPayableAccount = await GetAccountByCodeAsync("201020", "ضريبة القيمة المضافة مخرجات مستحقة", "VAT Output Payable", "Liability", "Credit");
                var cogsAccount = await GetAccountByCodeAsync("501000", "تكلفة مبيعات البضائع والعتاد", "Cost of Goods Sold", "Expense", "Debit");
                var inventoryAccount = await GetAccountByCodeAsync("101040", "مخزون البضاعة بالمستودعات", "Inventory", "Asset", "Debit");

                var entry = new JournalEntry
                {
                    TransactionDate = invoice.IssueDate == default ? DateTime.Now : invoice.IssueDate,
                    Description = $"قيد إثبات فاتورة مبيعات #{invoice.InvoiceNumber} - العميل #{invoice.CustomerID}",
                    Type = "Sale",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = invoice.InvoiceNumber,
                    SourceDocument = "SalesInvoice",
                    SourceDocumentID = invoice.InvoiceID,
                    BranchID = invoice.BranchID,
                    CreatedBy = performedBy,
                    Lines = new List<JournalEntryLine>()
                };

                // 1. Debit Cash and/or Accounts Receivable (converted to Base Currency KWD via ExchangeRate)
                var rate = invoice.ExchangeRate > 0m ? invoice.ExchangeRate : 1m;
                var grandTotal = Math.Round(invoice.GrandTotal * rate, 2, MidpointRounding.AwayFromZero);
                var isCashFull = invoice.PaymentTerms.Equals("Cash", StringComparison.OrdinalIgnoreCase) ||
                                 (invoice.Status == "Paid" && invoice.RemainingBalance == 0m);

                if (grandTotal > 0m)
                {
                    if (isCashFull)
                    {
                        entry.Lines.Add(new JournalEntryLine
                        {
                            AccountID = cashAccount.AccountID,
                            Debit = grandTotal,
                            Credit = 0m,
                            Description = $"تحصيل نقدي فوري فاتورة #{invoice.InvoiceNumber}",
                            CostCenterID = invoice.CostCenterID
                        });
                    }
                    else if (invoice.PaidAmount > 0m && invoice.RemainingBalance > 0m)
                    {
                        var paid = Math.Round(invoice.PaidAmount * rate, 2, MidpointRounding.AwayFromZero);
                        var remaining = Math.Round(grandTotal - paid, 2, MidpointRounding.AwayFromZero);

                        if (paid > 0m)
                        {
                            entry.Lines.Add(new JournalEntryLine
                            {
                                AccountID = cashAccount.AccountID,
                                Debit = paid,
                                Credit = 0m,
                                Description = $"دفعة مقدمة مستلمة لفاتورة #{invoice.InvoiceNumber}",
                                CostCenterID = invoice.CostCenterID
                            });
                        }

                        if (remaining > 0m)
                        {
                            entry.Lines.Add(new JournalEntryLine
                            {
                                AccountID = arAccount.AccountID,
                                Debit = remaining,
                                Credit = 0m,
                                Description = $"مستحق آجل على العميل لفاتورة #{invoice.InvoiceNumber}",
                                CostCenterID = invoice.CostCenterID
                            });
                        }
                    }
                    else
                    {
                        entry.Lines.Add(new JournalEntryLine
                        {
                            AccountID = arAccount.AccountID,
                            Debit = grandTotal,
                            Credit = 0m,
                            Description = $"مستحق مبيعات آجلة فاتورة #{invoice.InvoiceNumber}",
                            CostCenterID = invoice.CostCenterID
                        });
                    }

                    // 2. Credit Sales Revenue & VAT Payable
                    var rawTax = invoice.TaxAmount > 0m ? invoice.TaxAmount : invoice.TotalTax;
                    var taxAmount = Math.Round(Math.Max(0m, rawTax * rate), 2, MidpointRounding.AwayFromZero);
                    var netSales = Math.Round(Math.Max(0m, grandTotal - taxAmount), 2, MidpointRounding.AwayFromZero);

                    if (netSales > 0m)
                    {
                        entry.Lines.Add(new JournalEntryLine
                        {
                            AccountID = salesRevenueAccount.AccountID,
                            Debit = 0m,
                            Credit = netSales,
                            Description = $"إيراد مبيعات فاتورة #{invoice.InvoiceNumber}",
                            CostCenterID = invoice.CostCenterID
                        });
                    }

                    if (taxAmount > 0m)
                    {
                        entry.Lines.Add(new JournalEntryLine
                        {
                            AccountID = vatPayableAccount.AccountID,
                            Debit = 0m,
                            Credit = taxAmount,
                            Description = $"ضريبة القيمة المضافة لفاتورة #{invoice.InvoiceNumber}",
                            CostCenterID = invoice.CostCenterID
                        });
                    }
                }

                // 3. COGS & Inventory impact
                var totalCost = Math.Round(invoice.Items?.Sum(i => i.Quantity * i.CostPrice) ?? 0m, 2, MidpointRounding.AwayFromZero);
                if (totalCost > 0m)
                {
                    entry.Lines.Add(new JournalEntryLine
                    {
                        AccountID = cogsAccount.AccountID,
                        Debit = totalCost,
                        Credit = 0m,
                        Description = $"تكلفة البضاعة المباعة لفاتورة #{invoice.InvoiceNumber}",
                        CostCenterID = invoice.CostCenterID
                    });

                    entry.Lines.Add(new JournalEntryLine
                    {
                        AccountID = inventoryAccount.AccountID,
                        Debit = 0m,
                        Credit = totalCost,
                        Description = $"صرف مخزون بضاعة مباعة لفاتورة #{invoice.InvoiceNumber}",
                        CostCenterID = invoice.CostCenterID
                    });
                }

                if (entry.Lines.Count < 2)
                {
                    return null;
                }

                return await PostJournalVoucherAsync(entry, performedBy);
            });
        }

        public async Task<JournalEntry?> PostSalesReturnAsync(Invoice returnInvoice, string performedBy = "System Admin")
        {
            return await ExecuteInTransactionAsync(async () =>
            {
                var arAccount = await GetAccountByCodeAsync("101030", "حسابات العملاء والمدينون", "Accounts Receivable", "Asset", "Debit");
                var cashAccount = await GetAccountByCodeAsync("101010", "الخزينة والصندوق الرئيسي", "Cash on Hand", "Asset", "Debit");
                var salesReturnAccount = await GetAccountByCodeAsync("403000", "مردودات ومسموحات المبيعات", "Sales Returns & Allowances", "Revenue", "Debit");
                var vatPayableAccount = await GetAccountByCodeAsync("201020", "ضريبة القيمة المضافة مخرجات مستحقة", "VAT Output Payable", "Liability", "Credit");
                var cogsAccount = await GetAccountByCodeAsync("501000", "تكلفة مبيعات البضائع والعتاد", "Cost of Goods Sold", "Expense", "Debit");
                var inventoryAccount = await GetAccountByCodeAsync("101040", "مخزون البضاعة بالمستودعات", "Inventory", "Asset", "Debit");

                var entry = new JournalEntry
                {
                    TransactionDate = returnInvoice.IssueDate == default ? DateTime.Now : returnInvoice.IssueDate,
                    Description = $"قيد مردودات مبيعات / إشعار دائن #{returnInvoice.InvoiceNumber} (أصل فاتورة #{returnInvoice.ReferenceNumber ?? "N/A"})",
                    Type = "SaleReturn",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = returnInvoice.InvoiceNumber,
                    SourceDocument = "SalesReturn",
                    SourceDocumentID = returnInvoice.InvoiceID,
                    BranchID = returnInvoice.BranchID,
                    CreatedBy = performedBy,
                    Lines = new List<JournalEntryLine>()
                };

                var rate = returnInvoice.ExchangeRate > 0m ? returnInvoice.ExchangeRate : 1m;
                var grandTotal = Math.Round(returnInvoice.GrandTotal * rate, 2, MidpointRounding.AwayFromZero);
                if (grandTotal > 0m)
                {
                    var rawTax = returnInvoice.TaxAmount > 0m ? returnInvoice.TaxAmount : returnInvoice.TotalTax;
                    var taxAmount = Math.Round(Math.Max(0m, rawTax * rate), 2, MidpointRounding.AwayFromZero);
                    var netSubtotal = Math.Round(Math.Max(0m, grandTotal - taxAmount), 2, MidpointRounding.AwayFromZero);

                    // 1. Debit Sales Returns (Reverse Revenue)
                    if (netSubtotal > 0m)
                    {
                        entry.Lines.Add(new JournalEntryLine
                        {
                            AccountID = salesReturnAccount.AccountID,
                            Debit = netSubtotal,
                            Credit = 0m,
                            Description = $"مردودات مبيعات إشعار #{returnInvoice.InvoiceNumber}",
                            CostCenterID = returnInvoice.CostCenterID
                        });
                    }

                    // 2. Debit VAT Payable (Reverse VAT Output)
                    if (taxAmount > 0m)
                    {
                        entry.Lines.Add(new JournalEntryLine
                        {
                            AccountID = vatPayableAccount.AccountID,
                            Debit = taxAmount,
                            Credit = 0m,
                            Description = $"تسوية ضريبة مبيعات مرتجعة #{returnInvoice.InvoiceNumber}",
                            CostCenterID = returnInvoice.CostCenterID
                        });
                    }

                    // 3. Credit Cash or Receivable (Refund / Balance Reduction)
                    var isCashRefund = returnInvoice.PaymentTerms.Equals("Cash", StringComparison.OrdinalIgnoreCase);
                    if (isCashRefund)
                    {
                        entry.Lines.Add(new JournalEntryLine
                        {
                            AccountID = cashAccount.AccountID,
                            Debit = 0m,
                            Credit = grandTotal,
                            Description = $"رد نقدية للعميل لإشعار دائن #{returnInvoice.InvoiceNumber}",
                            CostCenterID = returnInvoice.CostCenterID
                        });
                    }
                    else if (returnInvoice.PaidAmount > 0m && returnInvoice.RemainingBalance > 0m)
                    {
                        var cashRefund = Math.Round(returnInvoice.PaidAmount * rate, 2, MidpointRounding.AwayFromZero);
                        var arReduction = Math.Round(grandTotal - cashRefund, 2, MidpointRounding.AwayFromZero);

                        if (cashRefund > 0m)
                        {
                            entry.Lines.Add(new JournalEntryLine
                            {
                                AccountID = cashAccount.AccountID,
                                Debit = 0m,
                                Credit = cashRefund,
                                Description = $"رد نقدي جزئي لإشعار دائن #{returnInvoice.InvoiceNumber}",
                                CostCenterID = returnInvoice.CostCenterID
                            });
                        }

                        if (arReduction > 0m)
                        {
                            entry.Lines.Add(new JournalEntryLine
                            {
                                AccountID = arAccount.AccountID,
                                Debit = 0m,
                                Credit = arReduction,
                                Description = $"تخفيض مديونية العميل لإشعار دائن #{returnInvoice.InvoiceNumber}",
                                CostCenterID = returnInvoice.CostCenterID
                            });
                        }
                    }
                    else
                    {
                        entry.Lines.Add(new JournalEntryLine
                        {
                            AccountID = arAccount.AccountID,
                            Debit = 0m,
                            Credit = grandTotal,
                            Description = $"تخفيض مديونية العميل لإشعار دائن #{returnInvoice.InvoiceNumber}",
                            CostCenterID = returnInvoice.CostCenterID
                        });
                    }
                }

                // 4. Reverse COGS & Restore Inventory
                var totalCost = Math.Round(returnInvoice.Items?.Sum(i => i.Quantity * i.CostPrice) ?? 0m, 2, MidpointRounding.AwayFromZero);
                if (totalCost > 0m)
                {
                    entry.Lines.Add(new JournalEntryLine
                    {
                        AccountID = inventoryAccount.AccountID,
                        Debit = totalCost,
                        Credit = 0m,
                        Description = $"استعادة بضاعة مرتجعة للمستودع #{returnInvoice.InvoiceNumber}",
                        CostCenterID = returnInvoice.CostCenterID
                    });

                    entry.Lines.Add(new JournalEntryLine
                    {
                        AccountID = cogsAccount.AccountID,
                        Debit = 0m,
                        Credit = totalCost,
                        Description = $"تخفيض تكلفة بضاعة مباعة لمرتجع #{returnInvoice.InvoiceNumber}",
                        CostCenterID = returnInvoice.CostCenterID
                    });
                }

                if (entry.Lines.Count < 2)
                {
                    return null;
                }

                return await PostJournalVoucherAsync(entry, performedBy);
            });
        }

        public async Task<JournalEntry?> PostInvoicePaymentAsync(Invoice invoice, decimal amount, string paymentMethod = "Cash", string performedBy = "System Admin")
        {
            return await ExecuteInTransactionAsync(async () =>
            {
                var arAccount = await GetAccountByCodeAsync("101030", "حسابات العملاء والمدينون", "Accounts Receivable", "Asset", "Debit");

                var rate = invoice.ExchangeRate > 0m ? invoice.ExchangeRate : 1m;
                var baseAmount = Math.Round(amount * rate, 2, MidpointRounding.AwayFromZero);
                var request = new ReceiptPaymentRequestDto
                {
                    Amount = baseAmount,
                    PaymentMethod = paymentMethod,
                    CounterAccountId = arAccount.AccountID,
                    CostCenterId = invoice.CostCenterID,
                    EntryDate = DateTime.Now,
                    ReferenceNumber = $"RCT-{invoice.InvoiceNumber}-{DateTime.Now:MMddHHmm}",
                    SourceDocument = "Payment",
                    SourceDocumentID = invoice.InvoiceID,
                    Description = $"سند تحصيل / دفعة مسددة لفاتورة #{invoice.InvoiceNumber} - العميل #{invoice.CustomerID}"
                };

                return (JournalEntry?)await PostReceiptAsync(request, performedBy);
            });
        }

        public async Task<JournalEntry> PostReceiptAsync(ReceiptPaymentRequestDto request, string performedBy = "System Admin")
        {
            if (request.Amount <= 0)
            {
                throw new InvalidOperationException("مبلغ سند القبض يجب أن يكون أكبر من صفر.");
            }

            return await ExecuteInTransactionAsync(async () =>
            {
                var treasuryAccount = await ResolveTreasuryAccountAsync(request.CashOrBankAccountId, request.PaymentMethod);
                var creditAccount = request.CounterAccountId.HasValue && request.CounterAccountId.Value > 0
                    ? await RequirePostingAccountAsync(request.CounterAccountId.Value)
                    : await GetAccountByCodeAsync("101030", "حسابات العملاء والمدينون", "Accounts Receivable", "Asset", "Debit");

                var amount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
                var entryDate = request.EntryDate == default ? DateTime.Now : request.EntryDate;
                var desc = string.IsNullOrWhiteSpace(request.Description)
                    ? $"سند قبض ({request.PaymentMethod}) - {creditAccount.AccountNameAr}"
                    : request.Description.Trim();

                var entry = new JournalEntry
                {
                    TransactionDate = entryDate,
                    Description = desc,
                    Type = "Receipt",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? $"RCT-{DateTime.Now:yyyyMMddHHmmss}" : request.ReferenceNumber.Trim(),
                    SourceDocument = string.IsNullOrWhiteSpace(request.SourceDocument) ? "Receipt" : request.SourceDocument.Trim(),
                    SourceDocumentID = request.SourceDocumentID,
                    BranchID = request.BranchID,
                    CreatedBy = performedBy,
                    Lines = new List<JournalEntryLine>
                    {
                        new JournalEntryLine
                        {
                            AccountID = treasuryAccount.AccountID,
                            Debit = amount,
                            Credit = 0m,
                            Description = $"استلام نقدي/بنكي - {desc}",
                            CostCenterID = request.CostCenterId
                        },
                        new JournalEntryLine
                        {
                            AccountID = creditAccount.AccountID,
                            Debit = 0m,
                            Credit = amount,
                            Description = $"تسوية حساب {creditAccount.AccountNameAr}",
                            CostCenterID = request.CostCenterId
                        }
                    }
                };

                return await PostJournalVoucherAsync(entry, performedBy);
            });
        }

        public async Task<JournalEntry> PostPaymentAsync(ReceiptPaymentRequestDto request, string performedBy = "System Admin")
        {
            if (request.Amount <= 0)
            {
                throw new InvalidOperationException("مبلغ سند الصرف يجب أن يكون أكبر من صفر.");
            }

            return await ExecuteInTransactionAsync(async () =>
            {
                var treasuryAccount = await ResolveTreasuryAccountAsync(request.CashOrBankAccountId, request.PaymentMethod);
                var debitAccount = request.CounterAccountId.HasValue && request.CounterAccountId.Value > 0
                    ? await RequirePostingAccountAsync(request.CounterAccountId.Value)
                    : await GetAccountByCodeAsync("201010", "حسابات الموردين والدائنون", "Accounts Payable", "Liability", "Credit");

                var amount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
                var entryDate = request.EntryDate == default ? DateTime.Now : request.EntryDate;
                var desc = string.IsNullOrWhiteSpace(request.Description)
                    ? $"سند صرف ({request.PaymentMethod}) - {debitAccount.AccountNameAr}"
                    : request.Description.Trim();

                var entry = new JournalEntry
                {
                    TransactionDate = entryDate,
                    Description = desc,
                    Type = "Payment",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? $"PAY-{DateTime.Now:yyyyMMddHHmmss}" : request.ReferenceNumber.Trim(),
                    SourceDocument = string.IsNullOrWhiteSpace(request.SourceDocument) ? "Payment" : request.SourceDocument.Trim(),
                    SourceDocumentID = request.SourceDocumentID,
                    BranchID = request.BranchID,
                    CreatedBy = performedBy,
                    Lines = new List<JournalEntryLine>
                    {
                        new JournalEntryLine
                        {
                            AccountID = debitAccount.AccountID,
                            Debit = amount,
                            Credit = 0m,
                            Description = $"سداد حساب {debitAccount.AccountNameAr}",
                            CostCenterID = request.CostCenterId
                        },
                        new JournalEntryLine
                        {
                            AccountID = treasuryAccount.AccountID,
                            Debit = 0m,
                            Credit = amount,
                            Description = $"صرف نقدي/بنكي - {desc}",
                            CostCenterID = request.CostCenterId
                        }
                    }
                };

                return await PostJournalVoucherAsync(entry, performedBy);
            });
        }

        public async Task<JournalEntry> ReverseJournalVoucherAsync(int entryId, string? reason = null, string performedBy = "System Accountant")
        {
            return await ExecuteInTransactionAsync(async () =>
            {
                var entry = await _context.JournalEntries
                    .Include(j => j.Lines)
                    .FirstOrDefaultAsync(j => j.EntryID == entryId);

                if (entry == null)
                {
                    throw new KeyNotFoundException($"القيد المالي #{entryId} غير موجود.");
                }

                if (entry.Status == "Reversed")
                {
                    throw new InvalidOperationException("هذا القيد تم عكسه مسبقاً.");
                }

                if (!entry.IsPosted)
                {
                    throw new InvalidOperationException("لا يمكن عكس قيد غير مرحّل.");
                }

                if (!entry.Lines.Any())
                {
                    throw new InvalidOperationException("لا يمكن عكس قيد لا يحتوي على بنود محاسبية تفصيلية.");
                }

                var baseRevNumber = $"REV-{entry.EntryNumber ?? entry.EntryID.ToString()}";
                var revNumber = baseRevNumber;
                var suffix = 1;
                while (await _context.JournalEntries.AnyAsync(e => e.EntryNumber == revNumber))
                {
                    revNumber = $"{baseRevNumber}-{suffix++}";
                }

                var revVoucher = new JournalEntry
                {
                    EntryNumber = revNumber,
                    TransactionDate = DateTime.Now,
                    Description = $"عكس قيد #{entry.EntryNumber ?? entry.EntryID.ToString()}: {reason ?? "عكس يدوي مصرح"}",
                    Amount = entry.Amount,
                    Type = "General",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = entry.ReferenceNumber,
                    SourceDocument = "ManualReverse",
                    SourceDocumentID = entry.EntryID,
                    BranchID = entry.BranchID,
                    CreatedBy = performedBy,
                    Lines = new List<JournalEntryLine>()
                };

                foreach (var line in entry.Lines)
                {
                    revVoucher.Lines.Add(new JournalEntryLine
                    {
                        AccountID = line.AccountID,
                        Debit = line.Credit,
                        Credit = line.Debit,
                        Description = $"عكس: {line.Description}",
                        CostCenterID = line.CostCenterID
                    });
                }

                // Keep original entry IsPosted = true so original + reversal net to 0 in General Ledger,
                // while Status = "Reversed" prevents duplicate reversal.
                entry.Status = "Reversed";
                _context.JournalEntries.Add(revVoucher);
                await _context.SaveChangesAsync();

                await AuditHelper.LogAsync(
                    _context,
                    "REVERSE",
                    "JournalEntry",
                    entryId.ToString(),
                    $"تم عكس القيد المحاسبي #{entry.EntryNumber ?? entryId.ToString()} بالقيد العكسي #{revVoucher.EntryNumber}",
                    performedBy
                );

                return revVoucher;
            });
        }

        public async Task<TrialBalanceReportDto> GetTrialBalanceAsync(DateTime? startDate = null, DateTime? endDate = null, int? branchId = null, IReadOnlyCollection<int>? allowedBranchIds = null)
        {
            var accounts = await _context.Accounts
                .AsNoTracking()
                .OrderBy(a => a.AccountCode)
                .ToListAsync();

            var linesQuery = _context.JournalEntryLines
                .AsNoTracking()
                .Include(l => l.JournalEntry)
                .Where(l => l.JournalEntry != null &&
                            (l.JournalEntry.IsPosted || l.JournalEntry.Status == "Posted" || l.JournalEntry.Status == "Reversed"));

            if (branchId.HasValue && branchId.Value > 0)
            {
                linesQuery = linesQuery.Where(l => l.JournalEntry!.BranchID == branchId.Value);
            }
            else if (allowedBranchIds != null)
            {
                linesQuery = linesQuery.Where(l => l.JournalEntry!.BranchID.HasValue && allowedBranchIds.Contains(l.JournalEntry.BranchID.Value));
            }

            var allLines = await linesQuery.Select(l => new
            {
                l.AccountID,
                l.Debit,
                l.Credit,
                Date = l.JournalEntry!.TransactionDate
            }).ToListAsync();

            var rows = new List<TrialBalanceRowDto>();
            decimal totalDebit = 0m;
            decimal totalCredit = 0m;

            var sDate = startDate?.Date ?? DateTime.MinValue;
            var eDate = endDate.HasValue ? endDate.Value.Date.AddDays(1).AddTicks(-1) : DateTime.MaxValue;

            foreach (var acc in accounts)
            {
                var accLines = allLines.Where(l => l.AccountID == acc.AccountID).ToList();

                var openingDebit = accLines.Where(l => l.Date < sDate).Sum(l => l.Debit);
                var openingCredit = accLines.Where(l => l.Date < sDate).Sum(l => l.Credit);

                var periodDebit = accLines.Where(l => l.Date >= sDate && l.Date <= eDate).Sum(l => l.Debit);
                var periodCredit = accLines.Where(l => l.Date >= sDate && l.Date <= eDate).Sum(l => l.Credit);

                var netBalance = (openingDebit + periodDebit) - (openingCredit + periodCredit);

                // Keep active posting accounts visible even at zero, and always include
                // accounts that carry a historical/opening balance so an inactive account
                // can never silently unbalance the report.
                var hasActivity = accLines.Count > 0 || netBalance != 0m;
                if (!hasActivity && (!acc.IsActive || !acc.IsPostingAllowed))
                {
                    continue;
                }

                decimal endingDebit = 0m;
                decimal endingCredit = 0m;

                if (netBalance >= 0)
                {
                    endingDebit = netBalance;
                }
                else
                {
                    endingCredit = Math.Abs(netBalance);
                }

                totalDebit += endingDebit;
                totalCredit += endingCredit;

                rows.Add(new TrialBalanceRowDto
                {
                    AccountID = acc.AccountID,
                    AccountCode = acc.AccountCode,
                    AccountNameAr = acc.AccountNameAr,
                    AccountNameEn = acc.AccountNameEn,
                    AccountType = acc.AccountType,
                    NormalBalance = acc.NormalBalance,
                    IsActive = acc.IsActive,
                    IsPostingAllowed = acc.IsPostingAllowed,
                    OpeningDebit = openingDebit,
                    OpeningCredit = openingCredit,
                    PeriodDebit = periodDebit,
                    PeriodCredit = periodCredit,
                    EndingDebit = endingDebit,
                    EndingCredit = endingCredit
                });
            }

            return new TrialBalanceReportDto
            {
                GeneratedAt = DateTime.Now,
                StartDate = startDate,
                EndDate = endDate,
                BranchID = branchId,
                TotalDebit = totalDebit,
                TotalCredit = totalCredit,
                IsBalanced = Math.Abs(totalDebit - totalCredit) < 0.01m,
                Accounts = rows
            };
        }

        public async Task<IncomeStatementReportDto> GetIncomeStatementAsync(DateTime? startDate = null, DateTime? endDate = null, int? branchId = null, IReadOnlyCollection<int>? allowedBranchIds = null)
        {
            var sDate = startDate?.Date ?? new DateTime(DateTime.Now.Year, 1, 1);
            var eDate = endDate.HasValue ? endDate.Value.Date.AddDays(1).AddTicks(-1) : DateTime.Today.AddDays(1).AddTicks(-1);

            var linesQuery = _context.JournalEntryLines
                .AsNoTracking()
                .Include(l => l.JournalEntry)
                .Include(l => l.Account)
                .Where(l => l.JournalEntry != null &&
                            (l.JournalEntry.IsPosted || l.JournalEntry.Status == "Posted" || l.JournalEntry.Status == "Reversed") &&
                            l.JournalEntry.TransactionDate >= sDate &&
                            l.JournalEntry.TransactionDate <= eDate);

            if (branchId.HasValue && branchId.Value > 0)
            {
                linesQuery = linesQuery.Where(l => l.JournalEntry!.BranchID == branchId.Value);
            }
            else if (allowedBranchIds != null)
            {
                linesQuery = linesQuery.Where(l => l.JournalEntry!.BranchID.HasValue && allowedBranchIds.Contains(l.JournalEntry.BranchID.Value));
            }

            var lines = await linesQuery.ToListAsync();

            var revenueItems = new List<FinancialStatementItemDto>();
            var cogsItems = new List<FinancialStatementItemDto>();
            var expenseItems = new List<FinancialStatementItemDto>();

            var grouped = lines.GroupBy(l => l.AccountID);

            foreach (var grp in grouped)
            {
                var sample = grp.First();
                if (sample.Account == null) continue;

                var acc = sample.Account;

                if (acc.AccountType == "Revenue")
                {
                    var revAmount = grp.Sum(l => l.Credit) - grp.Sum(l => l.Debit);
                    if (revAmount != 0)
                    {
                        revenueItems.Add(new FinancialStatementItemDto
                        {
                            AccountCode = acc.AccountCode,
                            AccountName = acc.AccountNameAr,
                            AccountNameEn = acc.AccountNameEn,
                            Amount = revAmount
                        });
                    }
                }
                else if (acc.AccountType == "Expense")
                {
                    var expAmount = grp.Sum(l => l.Debit) - grp.Sum(l => l.Credit);
                    if (expAmount != 0)
                    {
                        if (acc.AccountCode.StartsWith("5"))
                        {
                            cogsItems.Add(new FinancialStatementItemDto
                            {
                                AccountCode = acc.AccountCode,
                                AccountName = acc.AccountNameAr,
                                AccountNameEn = acc.AccountNameEn,
                                Amount = expAmount
                            });
                        }
                        else
                        {
                            expenseItems.Add(new FinancialStatementItemDto
                            {
                                AccountCode = acc.AccountCode,
                                AccountName = acc.AccountNameAr,
                                AccountNameEn = acc.AccountNameEn,
                                Amount = expAmount
                            });
                        }
                    }
                }
            }

            revenueItems = revenueItems.OrderBy(r => r.AccountCode).ToList();
            cogsItems = cogsItems.OrderBy(c => c.AccountCode).ToList();
            expenseItems = expenseItems.OrderBy(e => e.AccountCode).ToList();

            var totalRevenue = revenueItems.Sum(r => r.Amount);
            var totalCogs = cogsItems.Sum(c => c.Amount);
            var grossProfit = totalRevenue - totalCogs;
            var totalExpenses = expenseItems.Sum(e => e.Amount);
            var netIncome = grossProfit - totalExpenses;

            return new IncomeStatementReportDto
            {
                StartDate = sDate,
                EndDate = eDate,
                BranchID = branchId,
                TotalRevenue = totalRevenue,
                TotalCogs = totalCogs,
                GrossProfit = grossProfit,
                TotalOperatingExpenses = totalExpenses,
                NetIncome = netIncome,
                GrossMarginPercent = totalRevenue != 0 ? Math.Round((grossProfit / totalRevenue) * 100m, 2) : 0m,
                NetProfitMarginPercent = totalRevenue != 0 ? Math.Round((netIncome / totalRevenue) * 100m, 2) : 0m,
                Revenues = revenueItems,
                CostOfGoodsSold = cogsItems,
                OperatingExpenses = expenseItems
            };
        }

        public async Task<BalanceSheetReportDto> GetBalanceSheetAsync(DateTime? asOfDate = null, int? branchId = null, IReadOnlyCollection<int>? allowedBranchIds = null)
        {
            var asOf = (asOfDate ?? DateTime.Now).Date;
            var cutoff = asOf.AddDays(1).AddTicks(-1);

            var linesQuery = _context.JournalEntryLines
                .AsNoTracking()
                .Include(l => l.JournalEntry)
                .Include(l => l.Account)
                .Where(l => l.JournalEntry != null &&
                            (l.JournalEntry.IsPosted || l.JournalEntry.Status == "Posted" || l.JournalEntry.Status == "Reversed") &&
                            l.JournalEntry.TransactionDate <= cutoff);

            if (branchId.HasValue && branchId.Value > 0)
            {
                linesQuery = linesQuery.Where(l => l.JournalEntry!.BranchID == branchId.Value);
            }
            else if (allowedBranchIds != null)
            {
                linesQuery = linesQuery.Where(l => l.JournalEntry!.BranchID.HasValue && allowedBranchIds.Contains(l.JournalEntry.BranchID.Value));
            }

            var lines = await linesQuery.ToListAsync();

            var assetItems = new List<FinancialStatementItemDto>();
            var liabilityItems = new List<FinancialStatementItemDto>();
            var equityItems = new List<FinancialStatementItemDto>();

            decimal currentEarnings = 0m;

            foreach (var grp in lines.Where(l => l.Account != null).GroupBy(l => l.AccountID))
            {
                var acc = grp.First().Account!;
                var debitTotal = grp.Sum(l => l.Debit);
                var creditTotal = grp.Sum(l => l.Credit);

                var item = new FinancialStatementItemDto
                {
                    AccountCode = acc.AccountCode,
                    AccountName = acc.AccountNameAr,
                    AccountNameEn = acc.AccountNameEn
                };

                switch (acc.AccountType)
                {
                    case "Asset":
                        item.Amount = debitTotal - creditTotal;
                        if (item.Amount != 0m) assetItems.Add(item);
                        break;

                    case "Liability":
                        item.Amount = creditTotal - debitTotal;
                        if (item.Amount != 0m) liabilityItems.Add(item);
                        break;

                    case "Equity":
                        item.Amount = creditTotal - debitTotal;
                        if (item.Amount != 0m) equityItems.Add(item);
                        break;

                    case "Revenue":
                        currentEarnings += creditTotal - debitTotal;
                        break;

                    case "Expense":
                        currentEarnings += creditTotal - debitTotal;
                        break;
                }
            }

            if (currentEarnings != 0m)
            {
                equityItems.Add(new FinancialStatementItemDto
                {
                    AccountCode = "390000",
                    AccountName = "صافي الربح / الخسارة (الفترة حتى تاريخ الميزانية)",
                    AccountNameEn = "Current Period Earnings",
                    Amount = currentEarnings
                });
            }

            assetItems = assetItems.OrderBy(a => a.AccountCode).ToList();
            liabilityItems = liabilityItems.OrderBy(a => a.AccountCode).ToList();
            equityItems = equityItems.OrderBy(a => a.AccountCode).ToList();

            var totalAssets = assetItems.Sum(a => a.Amount);
            var totalLiabilities = liabilityItems.Sum(a => a.Amount);
            var totalEquity = equityItems.Sum(a => a.Amount);
            var totalLiabilitiesAndEquity = totalLiabilities + totalEquity;

            return new BalanceSheetReportDto
            {
                GeneratedAt = DateTime.Now,
                AsOfDate = asOf,
                BranchID = branchId,
                TotalAssets = totalAssets,
                TotalLiabilities = totalLiabilities,
                TotalEquity = totalEquity,
                TotalLiabilitiesAndEquity = totalLiabilitiesAndEquity,
                Difference = totalAssets - totalLiabilitiesAndEquity,
                IsBalanced = Math.Abs(totalAssets - totalLiabilitiesAndEquity) < 0.01m,
                CurrentEarnings = currentEarnings,
                Assets = assetItems,
                Liabilities = liabilityItems,
                Equity = equityItems
            };
        }

        private async Task<Account> ResolveTreasuryAccountAsync(int? cashOrBankAccountId, string paymentMethod)
        {
            if (cashOrBankAccountId.HasValue && cashOrBankAccountId.Value > 0)
            {
                return await RequirePostingAccountAsync(cashOrBankAccountId.Value);
            }

            var isBank = paymentMethod.Equals("Bank", StringComparison.OrdinalIgnoreCase) ||
                         paymentMethod.Equals("Transfer", StringComparison.OrdinalIgnoreCase) ||
                         paymentMethod.Equals("Check", StringComparison.OrdinalIgnoreCase);

            return isBank
                ? await GetAccountByCodeAsync("101020", "البنك التجاري الدولي CIB", "Commercial Bank", "Asset", "Debit")
                : await GetAccountByCodeAsync("101010", "الخزينة والصندوق الرئيسي", "Cash on Hand", "Asset", "Debit");
        }

        private async Task<Account> RequirePostingAccountAsync(int accountId)
        {
            var account = await _context.Accounts.FindAsync(accountId);
            if (account == null)
            {
                throw new InvalidOperationException($"الحساب المحاسبي رقم #{accountId} غير موجود.");
            }
            if (!account.IsActive)
            {
                throw new InvalidOperationException($"الحساب المحاسبي ({account.AccountCode} - {account.AccountNameAr}) معطل.");
            }
            if (!account.IsPostingAllowed)
            {
                throw new InvalidOperationException($"الحساب المحاسبي ({account.AccountCode} - {account.AccountNameAr}) حساب تجميعي لا يقبل القيود.");
            }
            return account;
        }

        private async Task<Account> GetAccountByCodeAsync(string code, string defaultNameAr, string defaultNameEn, string accountType, string normalBalance)
        {
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == code);
            if (account == null)
            {
                account = await _context.Accounts.FirstOrDefaultAsync(a => a.AccountNameAr.Contains(defaultNameAr));
                if (account == null)
                {
                    account = new Account
                    {
                        AccountCode = code,
                        AccountNameAr = defaultNameAr,
                        AccountNameEn = defaultNameEn,
                        AccountType = accountType,
                        NormalBalance = normalBalance,
                        IsPostingAllowed = true,
                        IsActive = true,
                        CreatedAt = DateTime.Now
                    };
                    _context.Accounts.Add(account);
                    await _context.SaveChangesAsync();
                }
            }
            return account;
        }
    }

    public class ReceiptPaymentRequestDto
    {
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "Cash"; // Cash, Bank, Transfer, Check
        public int? CashOrBankAccountId { get; set; }
        public int? CounterAccountId { get; set; } // AR for Receipt, AP or Expense for Payment
        public int? CostCenterId { get; set; }
        public DateTime EntryDate { get; set; } = DateTime.Now;
        public string? ReferenceNumber { get; set; }
        public string? SourceDocument { get; set; }
        public int? SourceDocumentID { get; set; }
        public string? Description { get; set; }
        public int? BranchID { get; set; }
        public string? CreatedBy { get; set; }
    }

    public class TrialBalanceReportDto
    {
        public DateTime GeneratedAt { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int? BranchID { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public bool IsBalanced { get; set; }
        public List<TrialBalanceRowDto> Accounts { get; set; } = new();
    }

    public class TrialBalanceRowDto
    {
        public int AccountID { get; set; }
        public string AccountCode { get; set; } = string.Empty;
        public string AccountNameAr { get; set; } = string.Empty;
        public string AccountNameEn { get; set; } = string.Empty;
        public string AccountType { get; set; } = string.Empty;
        public string NormalBalance { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool IsPostingAllowed { get; set; }
        public decimal OpeningDebit { get; set; }
        public decimal OpeningCredit { get; set; }
        public decimal PeriodDebit { get; set; }
        public decimal PeriodCredit { get; set; }
        public decimal EndingDebit { get; set; }
        public decimal EndingCredit { get; set; }
    }

    public class IncomeStatementReportDto
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int? BranchID { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal TotalCogs { get; set; }
        public decimal GrossProfit { get; set; }
        public decimal TotalOperatingExpenses { get; set; }
        public decimal NetIncome { get; set; }
        public decimal GrossMarginPercent { get; set; }
        public decimal NetProfitMarginPercent { get; set; }
        public List<FinancialStatementItemDto> Revenues { get; set; } = new();
        public List<FinancialStatementItemDto> CostOfGoodsSold { get; set; } = new();
        public List<FinancialStatementItemDto> OperatingExpenses { get; set; } = new();
    }

    public class FinancialStatementItemDto
    {
        public string AccountCode { get; set; } = string.Empty;
        public string AccountName { get; set; } = string.Empty;
        public string AccountNameEn { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public class BalanceSheetReportDto
    {
        public DateTime GeneratedAt { get; set; }
        public DateTime AsOfDate { get; set; }
        public int? BranchID { get; set; }
        public decimal TotalAssets { get; set; }
        public decimal TotalLiabilities { get; set; }
        public decimal TotalEquity { get; set; }
        public decimal TotalLiabilitiesAndEquity { get; set; }
        public decimal Difference { get; set; }
        public decimal CurrentEarnings { get; set; }
        public bool IsBalanced { get; set; }
        public List<FinancialStatementItemDto> Assets { get; set; } = new();
        public List<FinancialStatementItemDto> Liabilities { get; set; } = new();
        public List<FinancialStatementItemDto> Equity { get; set; } = new();
    }
}
