using System.Data;
using System.Globalization;
using System.Text;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [RequireRole(ErpRoles.Admin)]
    public sealed class TestDataController : ControllerBase
    {
        private const string SeedMarker = "DEMO-SAMPLE-V1";
        private const string BranchCode = "NT-DEMO-01";
        private const string WarehouseName = "Demo Main Warehouse";
        private readonly AppDbContext _context;
        private readonly IAccountingService _accounting;
        private readonly ILogger<TestDataController> _logger;

        public TestDataController(
            AppDbContext context,
            IAccountingService accounting,
            ILogger<TestDataController> logger)
        {
            _context = context;
            _accounting = accounting;
            _logger = logger;
        }

        [HttpPost("generate")]
        public async Task<IActionResult> Generate([FromBody] GenerateTestDataRequest request)
        {
            if (!string.Equals(request.Confirmation, "GENERATE_SAMPLE_DATA", StringComparison.Ordinal))
                return BadRequest(new { message = "لتأكيد إنشاء بيانات الاختبار أرسل رمز التأكيد المطلوب." });

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                if (await _context.AuditLogs.AnyAsync(log => log.Action == "TEST_DATA_SEED" && log.EntityID == SeedMarker))
                {
                    await transaction.CommitAsync();
                    return Ok(await GetExistingSeedSummaryAsync());
                }

                var salesUsers = await _context.AppUsers
                    .Where(user => user.IsActive && user.Role == ErpRoles.Sales)
                    .OrderBy(user => user.Id)
                    .ToListAsync();
                if (salesUsers.Count == 0)
                    return Conflict(new { message = "No active Sales-role account exists. Seed or activate a Sales account before generating sample data." });

                if (await _context.Branches.AnyAsync(branch => branch.Code == BranchCode))
                    return Conflict(new { message = "رمز فرع بيانات الاختبار مستخدم مسبقاً، ولم تُجرَ أي تغييرات." });

                if (await _context.Products.AnyAsync(product => product.SKU.StartsWith("DEMO-V1-")) ||
                    await _context.Accounts.CountAsync(account =>
                        new[] { "101010", "101030", "101040", "201020", "301000", "401000", "501000" }
                            .Contains(account.AccountCode)) < 7)
                    return Conflict(new { message = "تعذر ضمان سلامة بيانات الاختبار. تحقق من عدم وجود رموز DEMO-V1 مسبقاً واكتمال دليل الحسابات الأساسي." });

                var branch = new Branch
                {
                    Code = BranchCode,
                    NameAr = "فرع بيانات الاختبار",
                    NameEn = "Demo Test Branch",
                    Address = "بيانات تجريبية فقط",
                    IsActive = true
                };
                _context.Branches.Add(branch);
                await _context.SaveChangesAsync();

                foreach (var salesUser in salesUsers)
                {
                    if (!await _context.AppUserBranches.AnyAsync(access =>
                            access.AppUserId == salesUser.Id && access.BranchID == branch.BranchID))
                    {
                        _context.AppUserBranches.Add(new AppUserBranch
                        {
                            AppUserId = salesUser.Id,
                            BranchID = branch.BranchID
                        });
                    }
                }

                var warehouse = new Warehouse
                {
                    WarehouseName = WarehouseName,
                    Location = "Demo data",
                    BranchID = branch.BranchID
                };
                _context.Warehouses.Add(warehouse);
                await _context.SaveChangesAsync();

                var products = Enumerable.Range(1, 5).Select(index =>
                {
                    var retail = 12m + index * 3m;
                    var wholesale = retail * 0.85m;
                    var cost = retail * 0.55m;
                    return new Product
                    {
                        SKU = $"DEMO-V1-{index:D3}",
                        ProductName = $"صنف تجريبي {index:D2}",
                        UnitPrice = retail,
                        RetailPrice = retail,
                        WholesalePrice = wholesale,
                        SpecialPrice = retail * 0.95m,
                        CostPrice = cost,
                        MinAllowedPrice = cost,
                        AllowCustomPrice = true,
                        StockQuantity = 1000,
                        ReorderLevel = 25,
                        IsActive = true
                    };
                }).ToList();
                _context.Products.AddRange(products);

                var customers = Enumerable.Range(1, 5).Select(index => new Customer
                {
                    CustomerName = $"عميل تجريبي {index:D2}",
                    CustomerTier = index % 2 == 0 ? "Wholesale" : "Retail",
                    CreditLimit = 10000m,
                    Email = $"demo-customer-{index:D2}@example.invalid",
                    Phone = $"+9655000{index:D3}"
                }).ToList();
                _context.Customers.AddRange(customers);

                var suppliers = Enumerable.Range(1, 3).Select(index => new Supplier
                {
                    SupplierName = $"مورد تجريبي {index:D2}",
                    ContactPerson = "Demo Contact",
                    Email = $"demo-supplier-{index:D2}@example.invalid",
                    Phone = $"+9656000{index:D3}",
                    Address = "بيانات تجريبية فقط"
                }).ToList();
                _context.Suppliers.AddRange(suppliers);

                var employees = Enumerable.Range(1, 3).Select(index => new Employee
                {
                    FullName = $"موظف تجريبي {index:D2}",
                    JobTitle = index == 1 ? "Sales Representative" : "Operations",
                    Department = index == 1 ? "Sales" : "Operations",
                    BasicSalary = 650m + index * 75m,
                    HireDate = DateTime.Today.AddYears(-index),
                    Phone = $"+9657000{index:D3}",
                    Email = $"demo-employee-{index:D2}@example.invalid",
                    IsActive = true
                }).ToList();
                _context.Employees.AddRange(employees);
                await _context.SaveChangesAsync();

                var prices = products.SelectMany(product => new[]
                {
                    new ProductPrice
                    {
                        ProductID = product.ProductID,
                        BranchID = branch.BranchID,
                        PriceTier = "Retail",
                        CurrencyCode = "KWD",
                        UnitPrice = product.RetailPrice!.Value,
                        CreatedBy = "Demo Data Generator"
                    },
                    new ProductPrice
                    {
                        ProductID = product.ProductID,
                        BranchID = branch.BranchID,
                        PriceTier = "Wholesale",
                        CurrencyCode = "KWD",
                        UnitPrice = product.WholesalePrice!.Value,
                        CreatedBy = "Demo Data Generator"
                    }
                }).ToList();
                _context.ProductPrices.AddRange(prices);

                var productStocks = products.Select(product => new ProductStock
                {
                    ProductID = product.ProductID,
                    WarehouseID = warehouse.WarehouseID,
                    QuantityOnHand = product.StockQuantity,
                    QuantityReserved = 0
                }).ToList();
                _context.ProductStock.AddRange(productStocks);

                for (var index = 0; index < employees.Count; index++)
                {
                    _context.Payroll.Add(new Payroll
                    {
                        EmployeeID = employees[index].EmployeeID,
                        PaymentDate = DateTime.Today.AddMonths(-1),
                        NetSalary = employees[index].BasicSalary,
                        Status = "Paid",
                        Notes = "سجل رواتب تجريبي"
                    });
                }

                for (var index = 0; index < suppliers.Count; index++)
                {
                    var product = products[index % products.Count];
                    _context.PurchaseOrders.Add(new PurchaseOrder
                    {
                        OrderNumber = $"DEMO-V1-PO-{index + 1:D3}",
                        SupplierID = suppliers[index].SupplierID,
                        BranchID = branch.BranchID,
                        WarehouseID = warehouse.WarehouseID,
                        OrderDate = DateTime.Today.AddDays(-index * 5),
                        TotalAmount = product.UnitPrice * 10m,
                        Status = "Pending",
                        ProductID = product.ProductID,
                        Quantity = 10,
                        UnitPrice = product.UnitPrice,
                        Notes = "طلب شراء تجريبي؛ لا يؤثر على أرصدة المخزون."
                    });
                }

                for (var index = 0; index < products.Count; index++)
                {
                    _context.StockMovements.Add(new StockMovement
                    {
                        ProductID = products[index].ProductID,
                        MovementType = "StockIn",
                        DestinationWarehouseID = warehouse.WarehouseID,
                        Quantity = products[index].StockQuantity,
                        Reference = $"DEMO-V1-OPEN-{index + 1:D3}",
                        Reason = "رصيد افتتاحي تجريبي",
                        CreatedAt = DateTime.Today.AddMonths(-12),
                        CreatedBy = "Demo Data Generator"
                    });
                }

                await _context.SaveChangesAsync();

                var inventoryAccount = await GetAccountAsync("101040");
                var equityAccount = await GetAccountAsync("301000");
                var openingCost = products.Sum(product => product.CostPrice * product.StockQuantity);
                await _accounting.PostJournalVoucherAsync(new JournalEntry
                {
                    TransactionDate = DateTime.Today.AddMonths(-12),
                    Description = "قيد مخزون افتتاحي لبيانات الاختبار",
                    Type = "General",
                    Status = "Posted",
                    IsPosted = true,
                    BranchID = branch.BranchID,
                    SourceDocument = "DemoDataSeed",
                    ReferenceNumber = SeedMarker,
                    CreatedBy = "Demo Data Generator",
                    Lines =
                    [
                        new JournalEntryLine { AccountID = inventoryAccount.AccountID, Debit = openingCost, Description = "مخزون تجريبي افتتاحي" },
                        new JournalEntryLine { AccountID = equityAccount.AccountID, Credit = openingCost, Description = "مقابل مخزون تجريبي افتتاحي" }
                    ]
                }, "Demo Data Generator");

                var invoicesCreated = 0;
                for (var index = 0; index < 12; index++)
                {
                    var issueDate = DateTime.Today.AddMonths(index - 11).AddDays(-2);
                    var customer = customers[index % customers.Count];
                    var productOne = products[index % products.Count];
                    var productTwo = products[(index + 2) % products.Count];
                    var itemOne = MakeInvoiceItem(productOne, 1 + index % 2);
                    var itemTwo = MakeInvoiceItem(productTwo, 1);
                    var items = new List<InvoiceItem> { itemOne, itemTwo };
                    var subtotal = items.Sum(item => item.Quantity * item.UnitPrice);
                    var tax = 0m;
                    var total = Math.Round(subtotal + tax, 2, MidpointRounding.AwayFromZero);
                    var isPartial = index % 4 == 1;
                    var paid = isPartial ? Math.Round(total * 0.4m, 2, MidpointRounding.AwayFromZero) : total;
                    var invoice = new Invoice
                    {
                        InvoiceNumber = $"DEMO-V1-INV-{index + 1:D3}",
                        DocumentType = "Invoice",
                        CustomerID = customer.CustomerID,
                        BranchID = branch.BranchID,
                        WarehouseID = warehouse.WarehouseID,
                        SalesmanId = salesUsers[index % salesUsers.Count].Id,
                        CurrencyCode = "KWD",
                        ExchangeRate = 1m,
                        TaxRate = 0m,
                        TaxAmount = tax,
                        BaseCurrencyTotal = total,
                        IssueDate = issueDate,
                        DueDate = issueDate.AddDays(30),
                        PaymentTerms = isPartial ? "Net30" : "Cash",
                        Status = isPartial ? "Partially Paid" : "Paid",
                        SubTotal = subtotal,
                        TotalTax = tax,
                        GrandTotal = total,
                        PaidAmount = paid,
                        RemainingBalance = total - paid,
                        Notes = "فاتورة عينة مولّدة للاختبار",
                        CreatedBy = "Demo Data Generator",
                        CreatedAt = issueDate,
                        Items = items
                    };

                    foreach (var item in items)
                    {
                        var product = products.Single(candidate => candidate.ProductID == item.ProductID);
                        var quantity = decimal.ToInt32(item.Quantity);
                        product.StockQuantity -= quantity;
                        var stock = productStocks.Single(candidate => candidate.ProductID == product.ProductID);
                        stock.QuantityOnHand -= quantity;
                        _context.StockMovements.Add(new StockMovement
                        {
                            ProductID = product.ProductID,
                            MovementType = "StockOut",
                            SourceWarehouseID = warehouse.WarehouseID,
                            Quantity = quantity,
                            Reference = invoice.InvoiceNumber,
                            Reason = "صرف مخزون لفاتورة عينة",
                            CreatedAt = issueDate,
                            CreatedBy = "Demo Data Generator"
                        });
                    }

                    _context.Invoices.Add(invoice);
                    await _context.SaveChangesAsync();
                    await _accounting.PostSalesInvoiceAsync(invoice, "Demo Data Generator");
                    invoicesCreated++;
                }

                await AuditHelper.LogAsync(
                    _context,
                    "TEST_DATA_SEED",
                    "TestData",
                    SeedMarker,
                    $"Generated demo dataset for branch {branch.Code}: {products.Count} products, {customers.Count} customers, {suppliers.Count} suppliers, {invoicesCreated} invoices.",
                    "Demo Data Generator");
                await transaction.CommitAsync();

                return Ok(new
                {
                    generated = true,
                    branchCode = branch.Code,
                    branchId = branch.BranchID,
                    warehouseId = warehouse.WarehouseID,
                    products = products.Count,
                    priceTiers = prices.Count,
                    customers = customers.Count,
                    suppliers = suppliers.Count,
                    purchaseOrders = suppliers.Count,
                    salesUsersWithBranchAccess = salesUsers.Count,
                    employees = employees.Count,
                    payrollRecords = employees.Count,
                    stockMovements = products.Count + invoicesCreated * 2,
                    invoices = invoicesCreated,
                    journalEntries = invoicesCreated + 1
                });
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                await transaction.RollbackAsync();
                _logger.LogError(exception, "Failed to create the requested ERP demo dataset.");
                return Problem(
                    title: "تعذر إنشاء بيانات الاختبار",
                    detail: "تم التراجع عن العملية. راجع سجل الخادم وتأكد من وجود دليل الحسابات الأساسي.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }

        [HttpGet("sample-stock-csv")]
        public async Task<IActionResult> DownloadSampleStockCsv([FromQuery] int rows = 500)
        {
            if (rows < 10 || rows > 2000)
                return BadRequest(new { message = "عدد الصفوف يجب أن يكون بين 10 و2000." });

            var branch = await _context.Branches.AsNoTracking().FirstOrDefaultAsync(item => item.Code == BranchCode);
            if (branch == null)
                return Conflict(new { message = "أنشئ بيانات الاختبار أولاً قبل تنزيل مجموعة الحركات التجريبية." });

            var warehouse = await _context.Warehouses.AsNoTracking()
                .FirstOrDefaultAsync(item => item.BranchID == branch.BranchID && item.WarehouseName == WarehouseName);
            var products = await _context.Products.AsNoTracking()
                .Where(product => product.SKU.StartsWith("DEMO-V1-"))
                .OrderBy(product => product.ProductID)
                .ToListAsync();
            if (warehouse == null || products.Count == 0)
                return Conflict(new { message = "بيانات الاختبار غير مكتملة؛ لم يتم إنشاء ملف." });

            var builder = new StringBuilder("\uFEFFproductID,movementType,sourceWarehouseID,destinationWarehouseID,quantity,reference,reason,createdAt\r\n");
            for (var index = 0; index < rows; index++)
            {
                var product = products[(index / 2) % products.Count];
                var stockIn = index % 2 == 0;
                var date = DateTime.Today.AddDays(-(index % 365)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var fields = new[]
                {
                    product.ProductID.ToString(CultureInfo.InvariantCulture),
                    stockIn ? "StockIn" : "StockOut",
                    stockIn ? string.Empty : warehouse.WarehouseID.ToString(CultureInfo.InvariantCulture),
                    stockIn ? warehouse.WarehouseID.ToString(CultureInfo.InvariantCulture) : string.Empty,
                    "1",
                    $"DEMO-CSV-{Guid.NewGuid():N}-{index + 1:D4}",
                    "عينة حركة اختبار؛ استيراد تاريخي دون تغيير الرصيد هو الخيار الآمن",
                    date
                };
                builder.AppendJoin(',', fields.Select(CsvEscape)).Append("\r\n");
            }

            Response.Headers["Cache-Control"] = "no-store";
            Response.Headers["X-Demo-Branch-ID"] = branch.BranchID.ToString(CultureInfo.InvariantCulture);
            Response.Headers["X-Demo-Warehouse-ID"] = warehouse.WarehouseID.ToString(CultureInfo.InvariantCulture);
            return File(Encoding.UTF8.GetBytes(builder.ToString()), "text/csv; charset=utf-8", "NewTrina_Sample_StockMovements.csv");
        }

        private async Task<Account> GetAccountAsync(string code) =>
            await _context.Accounts.FirstOrDefaultAsync(account => account.AccountCode == code && account.IsActive && account.IsPostingAllowed)
            ?? throw new InvalidOperationException($"الحساب الأساسي {code} غير متوفر أو غير نشط.");

        private static InvoiceItem MakeInvoiceItem(Product product, int quantity) => new()
        {
            ProductID = product.ProductID,
            Description = product.ProductName,
            Quantity = quantity,
            UnitPrice = product.RetailPrice ?? product.UnitPrice,
            CostPrice = product.CostPrice,
            UnitCostAtSale = product.CostPrice,
            PriceTierUsed = "Retail",
            TaxRate = 0m,
            TaxAmount = 0m,
            LineTotal = quantity * (product.RetailPrice ?? product.UnitPrice),
            LineProfit = quantity * ((product.RetailPrice ?? product.UnitPrice) - product.CostPrice)
        };

        private async Task<object> GetExistingSeedSummaryAsync()
        {
            var branch = await _context.Branches.AsNoTracking().FirstOrDefaultAsync(item => item.Code == BranchCode);
            if (branch == null) return new { generated = false, alreadyGenerated = true };
            var warehouse = await _context.Warehouses.AsNoTracking()
                .FirstOrDefaultAsync(item => item.BranchID == branch.BranchID && item.WarehouseName == WarehouseName);
            var productIds = await _context.Products.AsNoTracking()
                .Where(product => product.SKU.StartsWith("DEMO-V1-"))
                .Select(product => product.ProductID)
                .ToListAsync();
            return new
            {
                generated = false,
                alreadyGenerated = true,
                branchCode = branch.Code,
                branchId = branch.BranchID,
                warehouseId = warehouse?.WarehouseID,
                products = productIds.Count,
                customers = await _context.Customers.CountAsync(customer => customer.CustomerName.StartsWith("عميل تجريبي ")),
                suppliers = await _context.Suppliers.CountAsync(supplier => supplier.SupplierName.StartsWith("مورد تجريبي ")),
                employees = await _context.Employees.CountAsync(employee => employee.Email != null && employee.Email.StartsWith("demo-employee-")),
                invoices = await _context.Invoices.CountAsync(invoice => invoice.InvoiceNumber.StartsWith("DEMO-V1-INV-"))
            };
        }

        private static string CsvEscape(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
    }

    public sealed class GenerateTestDataRequest
    {
        public string Confirmation { get; set; } = string.Empty;
    }
}
