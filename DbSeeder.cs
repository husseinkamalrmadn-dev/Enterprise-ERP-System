using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Data
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(AppDbContext context)
        {
            // 0. System Users & Roles (Idempotent for New Trina Company)
            var newSeedUserIds = await SeedAppUsersAsync(context);

            // 0.1 Branches (Idempotent by Code)
            await SeedBranchesAsync(context);
            await SeedNewSeedUserBranchAccessAsync(context, newSeedUserIds);

            // 1. System Settings
            var existingSetting = await context.SystemSettings.FirstOrDefaultAsync();
            if (existingSetting == null)
            {
                context.SystemSettings.Add(new SystemSetting
                {
                    CompanyName = "New Trina Company | شركة نيو ترينا",
                    CompanyLogoUrl = "https://images.unsplash.com/photo-1618005182384-a83a8bd57fbe?w=150&auto=format&fit=crop&q=80",
                    TaxNumber = "310458923100003",
                    CurrencySymbol = "د.ك",
                    Phone = "+965 2200 1234",
                    Email = "info@newtrina.com",
                    Address = "مدينة الكويت، دولة الكويت",
                    CommercialRegister = "CR-1049283"
                });
                await context.SaveChangesAsync();
            }
            else if (existingSetting.CompanyName.Contains("الأفق"))
            {
                existingSetting.CompanyName = "New Trina Company | شركة نيو ترينا";
                existingSetting.CurrencySymbol = "د.ك";
                existingSetting.Phone = "+965 2200 1234";
                existingSetting.Email = "info@newtrina.com";
                existingSetting.Address = "مدينة الكويت، دولة الكويت";
                await context.SaveChangesAsync();
            }

            // 2. Cost Centers (Idempotent by Code)
            await SeedCostCentersAsync(context);

            // 3. Warehouses
            if (!await context.Warehouses.AnyAsync())
            {
                context.Warehouses.AddRange(
                    new Warehouse { WarehouseName = "المستودع الرئيسي - القاهرة", Location = "المنطقة الصناعية، التجمع الخامس" },
                    new Warehouse { WarehouseName = "مستودع العبور اللوجستي", Location = "مدينة العبور، القليوبية" },
                    new Warehouse { WarehouseName = "مستودع الإسكندرية والساحل", Location = "المنطقة الحرة، العامرية، الإسكندرية" }
                );
                await context.SaveChangesAsync();
            }

            // 4. Products
            if (!await context.Products.AnyAsync())
            {
                context.Products.AddRange(
                    new Product
                    {
                        SKU = "LAP-DELL-G15",
                        ProductName = "حاسوب محمول للأعمال Dell G15 Core i7",
                        UnitPrice = 42000m,
                        CostPrice = 34000m,
                        StockQuantity = 45,
                        ReorderLevel = 10,
                        IsActive = true
                    },
                    new Product
                    {
                        SKU = "MON-LG-4K27",
                        ProductName = "شاشة عرض احترافية LG UltraFine 27 بوصة 4K",
                        UnitPrice = 15500m,
                        CostPrice = 12000m,
                        StockQuantity = 80,
                        ReorderLevel = 15,
                        IsActive = true
                    },
                    new Product
                    {
                        SKU = "SRV-HPE-DL380",
                        ProductName = "خادم مركزي HPE ProLiant DL380 Gen10",
                        UnitPrice = 185000m,
                        CostPrice = 155000m,
                        StockQuantity = 8,
                        ReorderLevel = 3,
                        IsActive = true
                    },
                    new Product
                    {
                        SKU = "NET-CISCO-C9200",
                        ProductName = "سويتش شبكات Cisco Catalyst 9200L 48-Port PoE+",
                        UnitPrice = 58000m,
                        CostPrice = 46000m,
                        StockQuantity = 22,
                        ReorderLevel = 5,
                        IsActive = true
                    },
                    new Product
                    {
                        SKU = "PRN-HP-LJ4003",
                        ProductName = "طابعة ليزرية للمكاتب HP LaserJet Enterprise 4003dn",
                        UnitPrice = 14200m,
                        CostPrice = 11000m,
                        StockQuantity = 35,
                        ReorderLevel = 8,
                        IsActive = true
                    },
                    new Product
                    {
                        SKU = "UPS-APC-3KVA",
                        ProductName = "وحدة طاقة احتياطية APC Smart-UPS On-Line 3000VA",
                        UnitPrice = 32000m,
                        CostPrice = 25500m,
                        StockQuantity = 18,
                        ReorderLevel = 5,
                        IsActive = true
                    }
                );
                await context.SaveChangesAsync();
            }

            // 5. Product Stock Allocation
            if (!await context.ProductStock.AnyAsync())
            {
                var prods = await context.Products.ToListAsync();
                var wh = await context.Warehouses.FirstOrDefaultAsync();
                if (wh != null && prods.Any())
                {
                    foreach (var p in prods)
                    {
                        context.ProductStock.Add(new ProductStock
                        {
                            ProductID = p.ProductID,
                            WarehouseID = wh.WarehouseID,
                            QuantityOnHand = p.StockQuantity,
                            QuantityReserved = 2
                        });
                    }
                    await context.SaveChangesAsync();
                }
            }

            // 6. Customers with CustomerTier and CreditLimit
            if (!await context.Customers.AnyAsync())
            {
                context.Customers.AddRange(
                    new Customer
                    {
                        CustomerName = "شركة الأمل للمقاولات والتوريدات العامة",
                        TaxNumber = "30041289500003",
                        Phone = "+20 100 456 7890",
                        Email = "procurement@alamal-group.com",
                        CreditLimit = 350000m,
                        CustomerTier = "VIP",
                        CreatedAt = DateTime.Now.AddDays(-90)
                    },
                    new Customer
                    {
                        CustomerName = "مجموعة الأهرام للتطوير والحلول الهندسية",
                        TaxNumber = "31098471200003",
                        Phone = "+20 111 890 1234",
                        Email = "contact@ahram-eng.com",
                        CreditLimit = 500000m,
                        CustomerTier = "Wholesale",
                        CreatedAt = DateTime.Now.AddDays(-75)
                    },
                    new Customer
                    {
                        CustomerName = "شركة النور للتكنولوجيا والتحول الرقمي",
                        TaxNumber = "32014589600003",
                        Phone = "+20 122 334 4556",
                        Email = "sales@alnoor-tech.eg",
                        CreditLimit = 200000m,
                        CustomerTier = "Retail",
                        CreatedAt = DateTime.Now.AddDays(-40)
                    },
                    new Customer
                    {
                        CustomerName = "المتحدة للأنظمة السحابية والاتصالات",
                        TaxNumber = "33078412500003",
                        Phone = "+20 106 778 8990",
                        Email = "info@united-digital.com",
                        CreditLimit = 400000m,
                        CustomerTier = "VIP",
                        CreatedAt = DateTime.Now.AddDays(-20)
                    }
                );
                await context.SaveChangesAsync();
            }

            // 7. Chart of Accounts (Idempotent Tree Hierarchy by AccountCode)
            await SeedChartOfAccountsAsync(context);

            // 8. Commercial Invoices & Items (Quotation -> SalesOrder -> Invoice -> Return, Idempotent by InvoiceNumber)
            await SeedCommercialInvoicesAsync(context);

            // 9. Legacy Sales Orders & Items (backward compatibility)
            if (!await context.SalesOrders.AnyAsync())
            {
                var custs = await context.Customers.ToListAsync();
                var prods = await context.Products.ToListAsync();

                if (custs.Count >= 2 && prods.Count >= 3)
                {
                    var so1 = new SalesOrder
                    {
                        OrderNumber = "SO-20261015-001",
                        CustomerID = custs[0].CustomerID,
                        OrderDate = DateTime.Now.AddDays(-25),
                        Status = "Confirmed",
                        TotalAmount = 168000m
                    };
                    var so2 = new SalesOrder
                    {
                        OrderNumber = "SO-20261022-002",
                        CustomerID = custs[1].CustomerID,
                        OrderDate = DateTime.Now.AddDays(-15),
                        Status = "Confirmed",
                        TotalAmount = 243000m
                    };
                    context.SalesOrders.AddRange(so1, so2);
                    await context.SaveChangesAsync();

                    context.SalesOrderItems.AddRange(
                        new SalesOrderItem { OrderID = so1.OrderID, ProductID = prods[0].ProductID, Quantity = 4, UnitPrice = 42000m, Discount = 0m },
                        new SalesOrderItem { OrderID = so2.OrderID, ProductID = prods[2].ProductID, Quantity = 1, UnitPrice = 185000m, Discount = 0m }
                    );
                    await context.SaveChangesAsync();
                }
            }

            // 10. Suppliers
            if (!await context.Suppliers.AnyAsync())
            {
                context.Suppliers.AddRange(
                    new Supplier
                    {
                        SupplierName = "شركة النيل الدولية للتوريدات",
                        ContactPerson = "أحمد رضوان",
                        Phone = "+20 102 334 5566",
                        Email = "info@nilesupplies.com",
                        Address = "المنطقة الصناعية، العاشر من رمضان",
                        CreatedAt = DateTime.Now.AddDays(-60)
                    },
                    new Supplier
                    {
                        SupplierName = "مؤسسة الدلتا للأجهزة واللوجستيات",
                        ContactPerson = "طارق المنشاوي",
                        Phone = "+20 115 889 0011",
                        Email = "contact@deltalogistics.eg",
                        Address = "مدينة السادس من أكتوبر، الجيزة",
                        CreatedAt = DateTime.Now.AddDays(-45)
                    }
                );
                await context.SaveChangesAsync();
            }

            // 11. Purchase Orders
            if (!await context.PurchaseOrders.AnyAsync())
            {
                var sup1 = await context.Suppliers.FirstOrDefaultAsync();
                var prd1 = await context.Products.FirstOrDefaultAsync();

                if (sup1 != null)
                {
                    context.PurchaseOrders.Add(new PurchaseOrder
                    {
                        OrderNumber = "PO-20261001-001",
                        SupplierID = sup1.SupplierID,
                        OrderDate = DateTime.Now.AddDays(-20),
                        TotalAmount = 45000m,
                        Status = "Confirmed",
                        ProductID = prd1?.ProductID,
                        Quantity = 100,
                        UnitPrice = 450m,
                        Notes = "توريد دفعة بضائع رئيسية للربع الرابع"
                    });
                    await context.SaveChangesAsync();
                }
            }

            // 12. Employees
            if (!await context.Employees.AnyAsync())
            {
                context.Employees.AddRange(
                    new Employee
                    {
                        FullName = "محمود عادل الشريف",
                        JobTitle = "مدير المبيعات والتسويق",
                        Department = "المبيعات",
                        BasicSalary = 18500m,
                        HireDate = DateTime.Now.AddMonths(-18),
                        Phone = "+20 101 223 9988",
                        Email = "m.adel@alofoq-tech.com",
                        IsActive = true
                    },
                    new Employee
                    {
                        FullName = "ياسمين كمال الدين",
                        JobTitle = "أخصائية موارد بشرية",
                        Department = "الموارد البشرية",
                        BasicSalary = 12000m,
                        HireDate = DateTime.Now.AddMonths(-12),
                        Phone = "+20 114 556 7788",
                        Email = "y.kamal@alofoq-tech.com",
                        IsActive = true
                    },
                    new Employee
                    {
                        FullName = "كريم سامي البربري",
                        JobTitle = "كبير محاسبين ومراقب مالي",
                        Department = "المالية والحسابات",
                        BasicSalary = 16000m,
                        HireDate = DateTime.Now.AddMonths(-24),
                        Phone = "+20 122 998 4433",
                        Email = "k.sami@alofoq-tech.com",
                        IsActive = true
                    },
                    new Employee
                    {
                        FullName = "عمر هاني النجار",
                        JobTitle = "مدير سلاسل الإمداد والمخازن",
                        Department = "اللوجستيات",
                        BasicSalary = 14500m,
                        HireDate = DateTime.Now.AddMonths(-10),
                        Phone = "+20 109 887 6655",
                        Email = "o.alnajar@alofoq-tech.com",
                        IsActive = true
                    }
                );
                await context.SaveChangesAsync();
            }

            // 13. Double-Entry Journal Vouchers with Balanced Lines (Idempotent by EntryNumber)
            await SeedJournalVouchersAsync(context);

            // 14. Audit Logs (Idempotent)
            await SeedAuditLogsAsync(context);

            // 15. Backfill Multi-Tier Product Pricing & Multi-Currency Invoice/Order Defaults
            await SeedNewTrinaPricingAndCurrencyDefaultsAsync(context);
        }

        private static async Task<HashSet<int>> SeedAppUsersAsync(AppDbContext context)
        {
            var hasher = new PasswordHasher<AppUser>();
            var existingUsers = await context.AppUsers.ToListAsync();
            var byUsername = existingUsers.ToDictionary(u => u.Username, StringComparer.OrdinalIgnoreCase);
            var newlyCreatedUsers = new List<AppUser>();

            var seedUsers = new[]
            {
                (Username: "admin", Email: context.TenantScopeId == 3 ? "demo@trina-saas.com" : "admin@newtrina.com", Password: "Admin@123", FullName: context.TenantScopeId == 3 ? "Demo Workspace Administrator" : "مدير النظام - New Trina Company", Role: "Admin"),
                (Username: "accountant", Email: "accountant@newtrina.com", Password: "Accountant@123", FullName: "كريم سامي - المحاسب المالي", Role: "Accountant"),
                (Username: "sales", Email: "sales@newtrina.com", Password: "Sales@123", FullName: "محمود عادل - مسؤول المبيعات", Role: "Sales"),
                (Username: "warehouse", Email: "warehouse@newtrina.com", Password: "Warehouse@123", FullName: "عمر هاني - أمين المستودع", Role: "Warehouse"),
                (Username: "user", Email: "user@newtrina.com", Password: "User@123", FullName: "مستخدم قياسي - New Trina Company", Role: "User")
            };

            foreach (var item in seedUsers)
            {
                if (byUsername.TryGetValue(item.Username, out var existing))
                {
                    // Never reset an existing password; only backfill the new email/role metadata.
                    if (string.IsNullOrWhiteSpace(existing.Email))
                    {
                        existing.Email = item.Email;
                    }
                    if (string.IsNullOrWhiteSpace(existing.FullName))
                    {
                        existing.FullName = item.FullName;
                    }
                    existing.Role = item.Role;
                    continue;
                }

                var appUser = new AppUser
                {
                    Username = item.Username,
                    Email = item.Email,
                    FullName = item.FullName,
                    Role = ErpRoles.Normalize(item.Role),
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };
                appUser.PasswordHash = hasher.HashPassword(appUser, item.Password);
                context.AppUsers.Add(appUser);
                byUsername[item.Username] = appUser;
                newlyCreatedUsers.Add(appUser);
            }

            if (context.ChangeTracker.HasChanges())
            {
                await context.SaveChangesAsync();
            }

            return newlyCreatedUsers.Select(user => user.Id).ToHashSet();
        }

        private static async Task SeedNewSeedUserBranchAccessAsync(AppDbContext context, HashSet<int> newSeedUserIds)
        {
            if (newSeedUserIds.Count == 0)
            {
                return;
            }

            var mainBranchId = await context.Branches
                .Where(branch => branch.Code == "BR-001" && branch.IsActive)
                .Select(branch => (int?)branch.BranchID)
                .FirstOrDefaultAsync();
            if (!mainBranchId.HasValue)
            {
                return;
            }

            var nonAdminUserIds = await context.AppUsers
                .Where(user => newSeedUserIds.Contains(user.Id) && user.Role != ErpRoles.Admin)
                .Select(user => user.Id)
                .ToListAsync();

            context.AppUserBranches.AddRange(nonAdminUserIds.Select(userId => new AppUserBranch
            {
                AppUserId = userId,
                BranchID = mainBranchId.Value
            }));
            await context.SaveChangesAsync();
        }

        private static async Task SeedBranchesAsync(AppDbContext context)
        {
            var existingCodes = (await context.Branches
                .Select(b => b.Code)
                .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var defaults = new[]
            {
                new Branch { Code = "BR-001", NameAr = "الفرع الرئيسي - مدينة الكويت", NameEn = "Head Office - Kuwait City", Address = "مدينة الكويت، دولة الكويت", Phone = "+965 2200 1234", IsActive = true },
                new Branch { Code = "BR-002", NameAr = "فرع الأحمدي", NameEn = "Al Ahmadi Branch", Address = "الأحمدي، دولة الكويت", Phone = "+965 2200 5678", IsActive = true },
                new Branch { Code = "BR-003", NameAr = "فرع حولي", NameEn = "Hawalli Branch", Address = "حولي، دولة الكويت", Phone = "+965 2200 9012", IsActive = true }
            };

            foreach (var branch in defaults)
            {
                if (!existingCodes.Contains(branch.Code))
                {
                    context.Branches.Add(branch);
                }
            }

            if (context.ChangeTracker.HasChanges())
            {
                await context.SaveChangesAsync();
            }

            // Backfill legacy invoices that were created with a null/hardcoded branch.
            var mainBranch = await context.Branches.OrderBy(b => b.BranchID).FirstOrDefaultAsync();
            if (mainBranch != null)
            {
                var unassignedInvoices = await context.Invoices
                    .Where(i => i.BranchID == null || !context.Branches.Any(b => b.BranchID == i.BranchID))
                    .ToListAsync();
                if (unassignedInvoices.Count > 0)
                {
                    foreach (var invoice in unassignedInvoices)
                    {
                        invoice.BranchID = mainBranch.BranchID;
                    }
                    await context.SaveChangesAsync();
                }
            }
        }

        private static async Task SeedNewTrinaPricingAndCurrencyDefaultsAsync(AppDbContext context)
        {
            var products = await context.Products.ToListAsync();
            foreach (var p in products)
            {
                if (!p.RetailPrice.HasValue)
                {
                    p.RetailPrice = p.UnitPrice;
                }
                if (!p.WholesalePrice.HasValue)
                {
                    p.WholesalePrice = Math.Round(p.UnitPrice * 0.90m, 3, MidpointRounding.AwayFromZero);
                }
                if (!p.SpecialPrice.HasValue)
                {
                    p.SpecialPrice = Math.Round(p.UnitPrice * 0.85m, 3, MidpointRounding.AwayFromZero);
                }
                if (p.MinAllowedPrice <= 0m)
                {
                    p.MinAllowedPrice = p.CostPrice > 0m
                        ? p.CostPrice
                        : Math.Round(p.UnitPrice * 0.80m, 3, MidpointRounding.AwayFromZero);
                }
            }

            var adminUser = await context.AppUsers.FirstOrDefaultAsync(u => u.Username == "admin");
            var invoices = await context.Invoices.Include(i => i.Items).ToListAsync();
            foreach (var inv in invoices)
            {
                if (string.IsNullOrWhiteSpace(inv.CurrencyCode))
                {
                    inv.CurrencyCode = "KWD";
                }
                if (inv.ExchangeRate <= 0m)
                {
                    inv.ExchangeRate = 1m;
                }
                if (inv.TaxAmount == 0m && inv.TotalTax > 0m)
                {
                    inv.TaxAmount = inv.TotalTax;
                }
                if (inv.BaseCurrencyTotal == 0m && inv.GrandTotal > 0m)
                {
                    inv.BaseCurrencyTotal = Math.Round(inv.GrandTotal * inv.ExchangeRate, 3, MidpointRounding.AwayFromZero);
                }
                if (!inv.SalesmanId.HasValue && adminUser != null)
                {
                    inv.SalesmanId = adminUser.Id;
                }
                foreach (var item in inv.Items)
                {
                    if (string.IsNullOrWhiteSpace(item.PriceTierUsed))
                    {
                        item.PriceTierUsed = "Retail";
                    }
                    if (item.UnitCostAtSale == 0m && item.CostPrice > 0m)
                    {
                        item.UnitCostAtSale = item.CostPrice;
                    }
                    if (item.LineProfit == 0m && item.Quantity > 0m)
                    {
                        item.LineProfit = Math.Round((item.UnitPrice - item.UnitCostAtSale) * item.Quantity, 3, MidpointRounding.AwayFromZero);
                    }
                }
            }

            var salesOrders = await context.SalesOrders.ToListAsync();
            foreach (var so in salesOrders)
            {
                if (string.IsNullOrWhiteSpace(so.CurrencyCode))
                {
                    so.CurrencyCode = "KWD";
                }
                if (so.ExchangeRate <= 0m)
                {
                    so.ExchangeRate = 1m;
                }
                if (so.BaseCurrencyTotal == 0m && so.TotalAmount > 0m)
                {
                    so.BaseCurrencyTotal = Math.Round(so.TotalAmount * so.ExchangeRate, 3, MidpointRounding.AwayFromZero);
                }
                if (!so.SalesmanId.HasValue && adminUser != null)
                {
                    so.SalesmanId = adminUser.Id;
                }
            }

            var prodMap = products.ToDictionary(p => p.ProductID);
            var soItems = await context.SalesOrderItems.ToListAsync();
            foreach (var soi in soItems)
            {
                if (string.IsNullOrWhiteSpace(soi.PriceTierUsed))
                {
                    soi.PriceTierUsed = "Retail";
                }
                if (soi.UnitCostAtSale == 0m && prodMap.TryGetValue(soi.ProductID, out var prod))
                {
                    soi.UnitCostAtSale = prod.CostPrice;
                }
                if (soi.LineProfit == 0m && soi.Quantity > 0m)
                {
                    soi.LineProfit = Math.Round((soi.UnitPrice - soi.UnitCostAtSale) * soi.Quantity, 3, MidpointRounding.AwayFromZero);
                }
            }

            if (context.ChangeTracker.HasChanges())
            {
                await context.SaveChangesAsync();
            }
        }

        private static async Task SeedCostCentersAsync(AppDbContext context)
        {
            var existingCodes = (await context.CostCenters
                .Select(c => c.Code)
                .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var defaults = new[]
            {
                new CostCenter { Code = "CC-101", Name = "الفرع الرئيسي - القاهرة (Main Branch)", IsActive = true },
                new CostCenter { Code = "CC-102", Name = "إدارة المبيعات والتوزيع (Sales & Distribution)", IsActive = true },
                new CostCenter { Code = "CC-103", Name = "العمليات واللوجستيات (Operations)", IsActive = true },
                new CostCenter { Code = "CC-104", Name = "فرع الإسكندرية والساحل (Alex Branch)", IsActive = true }
            };

            foreach (var cc in defaults)
            {
                if (!existingCodes.Contains(cc.Code))
                {
                    context.CostCenters.Add(cc);
                }
            }

            if (context.ChangeTracker.HasChanges())
            {
                await context.SaveChangesAsync();
            }
        }

        private static async Task SeedCommercialInvoicesAsync(AppDbContext context)
        {
            var custs = await context.Customers.OrderBy(c => c.CustomerID).ToListAsync();
            var wh = await context.Warehouses.OrderBy(w => w.WarehouseID).FirstOrDefaultAsync();
            var cc = await context.CostCenters.OrderBy(c => c.CostCenterID).FirstOrDefaultAsync();
            var prods = await context.Products.OrderBy(p => p.ProductID).ToListAsync();
            var mainBranch = await context.Branches.OrderBy(b => b.BranchID).FirstOrDefaultAsync();

            if (!custs.Any() || wh == null || prods.Count < 4)
            {
                return;
            }

            var existingNumbers = (await context.Invoices
                .Select(i => i.InvoiceNumber)
                .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // 1. Sample Quotation
            if (!existingNumbers.Contains("QT-202611-001"))
            {
                var quot = new Invoice
                {
                    InvoiceNumber = "QT-202611-001",
                    DocumentType = "Quotation",
                    CustomerID = custs[0].CustomerID,
                    CustomerTaxNumber = custs[0].TaxNumber,
                    BranchID = mainBranch?.BranchID,
                    WarehouseID = wh.WarehouseID,
                    CostCenterID = cc?.CostCenterID,
                    IssueDate = DateTime.Now.AddDays(-12),
                    DueDate = DateTime.Now.AddDays(18),
                    PaymentTerms = "Net30",
                    Status = "Draft",
                    SubTotal = 84000m,
                    DiscountType = "Percentage",
                    DiscountRate = 5m,
                    TotalDiscount = 4200m,
                    TotalTax = 11172m,
                    GrandTotal = 90972m,
                    PaidAmount = 0m,
                    RemainingBalance = 90972m,
                    Notes = "عرض سعر لتوريد أجهزة حواسيب وشاشات عرض للمقر الإداري",
                    CreatedBy = "Sales",
                    CreatedAt = DateTime.Now.AddDays(-12),
                    Items = new List<InvoiceItem>
                    {
                        new()
                        {
                            ProductID = prods[0].ProductID,
                            Description = prods[0].ProductName,
                            Quantity = 2,
                            UnitPrice = 42000m,
                            CostPrice = 34000m,
                            DiscountRate = 5m,
                            DiscountAmount = 4200m,
                            TaxRate = 14m,
                            TaxAmount = 11172m,
                            LineTotal = 90972m,
                            ProfitMargin = 14.81m
                        }
                    }
                };
                context.Invoices.Add(quot);
                await context.SaveChangesAsync();
            }

            // 2. Sample Confirmed Sales Order (progressed from a quotation)
            if (!existingNumbers.Contains("SO-202611-001"))
            {
                var salesOrd = new Invoice
                {
                    InvoiceNumber = "SO-202611-001",
                    DocumentType = "SalesOrder",
                    ReferenceNumber = "QT-202611-001",
                    CustomerID = custs.Count > 2 ? custs[2].CustomerID : custs[0].CustomerID,
                    CustomerTaxNumber = custs.Count > 2 ? custs[2].TaxNumber : custs[0].TaxNumber,
                    BranchID = mainBranch?.BranchID,
                    WarehouseID = wh.WarehouseID,
                    CostCenterID = cc?.CostCenterID,
                    IssueDate = DateTime.Now.AddDays(-11),
                    DueDate = DateTime.Now.AddDays(19),
                    PaymentTerms = "Net15",
                    Status = "Confirmed",
                    SubTotal = 46500m,
                    DiscountType = "Fixed",
                    DiscountRate = 0m,
                    TotalDiscount = 0m,
                    TotalTax = 6510m,
                    GrandTotal = 53010m,
                    PaidAmount = 0m,
                    RemainingBalance = 53010m,
                    Notes = "أمر بيع معتمد لتوريد شاشات LG UltraFine للعميل",
                    CreatedBy = "Sales",
                    CreatedAt = DateTime.Now.AddDays(-11),
                    Items = new List<InvoiceItem>
                    {
                        new()
                        {
                            ProductID = prods[1].ProductID,
                            Description = prods[1].ProductName,
                            Quantity = 3,
                            UnitPrice = 15500m,
                            CostPrice = 12000m,
                            DiscountRate = 0m,
                            DiscountAmount = 0m,
                            TaxRate = 14m,
                            TaxAmount = 6510m,
                            LineTotal = 53010m,
                            ProfitMargin = 22.58m
                        }
                    }
                };
                context.Invoices.Add(salesOrd);
                await context.SaveChangesAsync();
            }

            // 3. Confirmed Paid Cash Invoice
            if (!existingNumbers.Contains("INV-202611-001"))
            {
                var inv1 = new Invoice
                {
                    InvoiceNumber = "INV-202611-001",
                    DocumentType = "Invoice",
                    CustomerID = custs[1].CustomerID,
                    CustomerTaxNumber = custs[1].TaxNumber,
                    BranchID = mainBranch?.BranchID,
                    WarehouseID = wh.WarehouseID,
                    CostCenterID = cc?.CostCenterID,
                    IssueDate = DateTime.Now.AddDays(-10),
                    DueDate = DateTime.Now.AddDays(-10),
                    PaymentTerms = "Cash",
                    Status = "Paid",
                    SubTotal = 185000m,
                    DiscountType = "Fixed",
                    DiscountRate = 0m,
                    TotalDiscount = 0m,
                    TotalTax = 25900m,
                    GrandTotal = 210900m,
                    PaidAmount = 210900m,
                    RemainingBalance = 0m,
                    Notes = "توريد وتركيب خادم HPE DL380 شامل الضمان الممتد",
                    CreatedBy = "Accountant",
                    CreatedAt = DateTime.Now.AddDays(-10),
                    Items = new List<InvoiceItem>
                    {
                        new()
                        {
                            ProductID = prods[2].ProductID,
                            Description = prods[2].ProductName,
                            Quantity = 1,
                            UnitPrice = 185000m,
                            CostPrice = 155000m,
                            DiscountRate = 0m,
                            DiscountAmount = 0m,
                            TaxRate = 14m,
                            TaxAmount = 25900m,
                            LineTotal = 210900m,
                            ProfitMargin = 16.22m
                        }
                    }
                };
                context.Invoices.Add(inv1);
                await context.SaveChangesAsync();
            }

            // 4. Partially Paid Credit Invoice
            Invoice? inv2 = await context.Invoices.FirstOrDefaultAsync(i => i.InvoiceNumber == "INV-202611-002");
            if (inv2 == null)
            {
                inv2 = new Invoice
                {
                    InvoiceNumber = "INV-202611-002",
                    DocumentType = "Invoice",
                    CustomerID = custs[0].CustomerID,
                    CustomerTaxNumber = custs[0].TaxNumber,
                    BranchID = mainBranch?.BranchID,
                    WarehouseID = wh.WarehouseID,
                    CostCenterID = cc?.CostCenterID,
                    IssueDate = DateTime.Now.AddDays(-5),
                    DueDate = DateTime.Now.AddDays(25),
                    PaymentTerms = "Net30",
                    Status = "Partially Paid",
                    SubTotal = 116000m,
                    DiscountType = "Fixed",
                    DiscountRate = 0m,
                    TotalDiscount = 0m,
                    TotalTax = 16240m,
                    GrandTotal = 132240m,
                    PaidAmount = 50000m,
                    RemainingBalance = 82240m,
                    Notes = "توريد سويتشات شبكات Cisco للفرع الثاني",
                    CreatedBy = "Sales",
                    CreatedAt = DateTime.Now.AddDays(-5),
                    Items = new List<InvoiceItem>
                    {
                        new()
                        {
                            ProductID = prods[3].ProductID,
                            Description = prods[3].ProductName,
                            Quantity = 2,
                            UnitPrice = 58000m,
                            CostPrice = 46000m,
                            DiscountRate = 0m,
                            DiscountAmount = 0m,
                            TaxRate = 14m,
                            TaxAmount = 16240m,
                            LineTotal = 132240m,
                            ProfitMargin = 20.69m
                        }
                    }
                };
                context.Invoices.Add(inv2);
                await context.SaveChangesAsync();
            }

            // 5. Sales Return / Credit Note
            if (!existingNumbers.Contains("CRN-202611-001"))
            {
                var crn = new Invoice
                {
                    InvoiceNumber = "CRN-202611-001",
                    DocumentType = "CreditNote",
                    ReferenceNumber = "INV-202611-002",
                    RelatedInvoiceID = inv2.InvoiceID,
                    CustomerID = custs[0].CustomerID,
                    CustomerTaxNumber = custs[0].TaxNumber,
                    BranchID = mainBranch?.BranchID,
                    WarehouseID = wh.WarehouseID,
                    CostCenterID = cc?.CostCenterID,
                    IssueDate = DateTime.Now.AddDays(-2),
                    DueDate = DateTime.Now.AddDays(-2),
                    PaymentTerms = "Cash",
                    Status = "Issued",
                    SubTotal = 15500m,
                    DiscountType = "Fixed",
                    DiscountRate = 0m,
                    TotalDiscount = 0m,
                    TotalTax = 2170m,
                    GrandTotal = 17670m,
                    PaidAmount = 17670m,
                    RemainingBalance = 0m,
                    Notes = "إشعار دائن مرتجع شاشة LG UltraFine بحالة المصنع الأصلية",
                    CreatedBy = "Accountant",
                    CreatedAt = DateTime.Now.AddDays(-2),
                    Items = new List<InvoiceItem>
                    {
                        new()
                        {
                            ProductID = prods[1].ProductID,
                            Description = prods[1].ProductName,
                            Quantity = 1,
                            UnitPrice = 15500m,
                            CostPrice = 12000m,
                            DiscountRate = 0m,
                            DiscountAmount = 0m,
                            TaxRate = 14m,
                            TaxAmount = 2170m,
                            LineTotal = 17670m,
                            ProfitMargin = 22.58m
                        }
                    }
                };
                context.Invoices.Add(crn);
                await context.SaveChangesAsync();
            }
        }

        private static async Task SeedAuditLogsAsync(AppDbContext context)
        {
            var existingKeys = (await context.AuditLogs
                .Select(a => new { a.Action, a.EntityName, a.EntityID })
                .ToListAsync())
                .Select(a => $"{a.Action}|{a.EntityName}|{a.EntityID}")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var defaults = new[]
            {
                new AuditLog
                {
                    Action = "SYSTEM_UPGRADE",
                    EntityName = "EnterpriseERP",
                    EntityID = "v2.0",
                    Timestamp = DateTime.Now.AddDays(-12),
                    PerformedBy = "Admin",
                    Details = "تم ترقية النظام بنجاح إلى معمارية ERP التجارية المتكاملة (دليل الحسابات الشجري، القيود المزدوجة المتزنة، الفواتير التجارية المتقدمة، دورة عروض الأسعار والمرتجعات، مراكز التكلفة، الصلاحيات، والتدقيق)."
                },
                new AuditLog
                {
                    Action = "CREATE",
                    EntityName = "Invoice",
                    EntityID = "QT-202611-001",
                    Timestamp = DateTime.Now.AddDays(-12),
                    PerformedBy = "Sales",
                    Details = "إنشاء عرض سعر مبدئي QT-202611-001 للعميل شركة الأمل للمقاولات والتوريدات العامة."
                },
                new AuditLog
                {
                    Action = "APPROVE",
                    EntityName = "Invoice",
                    EntityID = "SO-202611-001",
                    Timestamp = DateTime.Now.AddDays(-11),
                    PerformedBy = "Sales",
                    Details = "اعتماد أمر البيع SO-202611-001 وتجهيز التسليم من المستودع الرئيسي."
                },
                new AuditLog
                {
                    Action = "PAYMENT",
                    EntityName = "Invoice",
                    EntityID = "INV-202611-002",
                    Timestamp = DateTime.Now.AddDays(-5),
                    PerformedBy = "Accountant",
                    Details = "تحصيل دفعة مقدمة 50,000.00 ج.م على الفاتورة الآجلة INV-202611-002 وترحيل القيد المحاسبي."
                }
            };

            foreach (var log in defaults)
            {
                var key = $"{log.Action}|{log.EntityName}|{log.EntityID}";
                if (!existingKeys.Contains(key))
                {
                    context.AuditLogs.Add(log);
                }
            }

            if (context.ChangeTracker.HasChanges())
            {
                await context.SaveChangesAsync();
            }
        }

        private static async Task SeedChartOfAccountsAsync(AppDbContext context)
        {
            var existingByCode = await context.Accounts.ToDictionaryAsync(a => a.AccountCode);

            var defaultCoa = new (string Code, string NameAr, string NameEn, string Type, string NormalBalance, string? ParentCode, bool IsPostingAllowed)[]
            {
                // Level 1: Root Groups
                ("100000", "الأصول", "Assets", "Asset", "Debit", null, false),
                ("200000", "الالتزامات", "Liabilities", "Liability", "Credit", null, false),
                ("300000", "حقوق الملكية", "Equity", "Equity", "Credit", null, false),
                ("400000", "الإيرادات", "Revenue", "Revenue", "Credit", null, false),
                ("500000", "تكلفة البضاعة المباعة", "Cost of Goods Sold", "Expense", "Debit", null, false),
                ("600000", "المصروفات التشغيلية والإدارية", "Operating Expenses", "Expense", "Debit", null, false),

                // Level 2: Sub-Groups
                ("101000", "الأصول المتداولة", "Current Assets", "Asset", "Debit", "100000", false),
                ("102000", "الأصول غير المتداولة", "Non-Current Assets", "Asset", "Debit", "100000", false),
                ("201000", "الالتزامات المتداولة", "Current Liabilities", "Liability", "Credit", "200000", false),

                // Level 3: Leaf Posting Accounts
                ("101010", "الخزينة والصندوق الرئيسي", "Cash on Hand", "Asset", "Debit", "101000", true),
                ("101020", "البنك التجاري الدولي CIB", "Commercial Bank", "Asset", "Debit", "101000", true),
                ("101030", "حسابات العملاء والمدينون", "Accounts Receivable", "Asset", "Debit", "101000", true),
                ("101040", "مخزون البضاعة بالمستودعات", "Inventory", "Asset", "Debit", "101000", true),
                ("101050", "ضريبة القيمة المضافة مدخلات", "VAT Input Recoverable", "Asset", "Debit", "101000", true),
                ("102010", "الأثاث والتجهيزات المكتبية", "Furniture & Fixtures", "Asset", "Debit", "102000", true),
                ("102020", "الخوادم وأجهزة تكنولوجيا المعلومات", "IT Infrastructure & Servers", "Asset", "Debit", "102000", true),

                ("201010", "حسابات الموردين والدائنون", "Accounts Payable", "Liability", "Credit", "201000", true),
                ("201020", "ضريبة القيمة المضافة مخرجات مستحقة", "VAT Output Payable", "Liability", "Credit", "201000", true),
                ("201030", "رواتب ومستحقات العاملين المستحقة", "Accrued Payroll", "Liability", "Credit", "201000", true),

                ("301000", "رأس المال المدفوع", "Paid-in Capital", "Equity", "Credit", "300000", true),
                ("302000", "الأرباح المبقاة والمرحلة", "Retained Earnings", "Equity", "Credit", "300000", true),

                ("401000", "إيرادات مبيعات الأجهزة والبرمجيات", "Sales Revenue", "Revenue", "Credit", "400000", true),
                ("402000", "إيرادات خدمات استشارية ودعم فني", "Consulting & Support Revenue", "Revenue", "Credit", "400000", true),
                ("403000", "مردودات ومسموحات المبيعات", "Sales Returns & Allowances", "Revenue", "Debit", "400000", true),

                ("501000", "تكلفة مبيعات البضائع والعتاد", "Cost of Goods Sold", "Expense", "Debit", "500000", true),

                ("601000", "مصروفات الرواتب والأجور", "Salaries & Wages Expense", "Expense", "Debit", "600000", true),
                ("602000", "مصروفات إيجار المقار والمستودعات", "Rent Expense", "Expense", "Debit", "600000", true),
                ("603000", "مصروفات الكهرباء والمرافق والسيرفرات", "Utilities & Cloud Hosting", "Expense", "Debit", "600000", true),
                ("604000", "مصروفات تسويق ونقل ولوجستيات", "Marketing & Logistics Expense", "Expense", "Debit", "600000", true)
            };

            // Insert level-by-level (roots, then sub-groups, then leaves) so ParentAccountId resolves cleanly
            foreach (var item in defaultCoa)
            {
                if (existingByCode.ContainsKey(item.Code))
                {
                    continue;
                }

                int? parentId = null;
                if (item.ParentCode != null && existingByCode.TryGetValue(item.ParentCode, out var parent))
                {
                    parentId = parent.AccountID;
                }

                var account = new Account
                {
                    AccountCode = item.Code,
                    AccountNameAr = item.NameAr,
                    AccountNameEn = item.NameEn,
                    AccountType = item.Type,
                    NormalBalance = item.NormalBalance,
                    ParentAccountId = parentId,
                    IsPostingAllowed = item.IsPostingAllowed,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };

                context.Accounts.Add(account);
                await context.SaveChangesAsync();
                existingByCode[item.Code] = account;
            }
        }

        private static async Task SeedJournalVouchersAsync(AppDbContext context)
        {
            var existingNumbers = (await context.JournalEntries
                .Where(j => j.EntryNumber != null)
                .Select(j => j.EntryNumber!)
                .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var cashAcc = await context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == "101010");
            var invAcc = await context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == "101040");
            var vatOutAcc = await context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == "201020");
            var capAcc = await context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == "301000");
            var salesAcc = await context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == "401000");
            var cogsAcc = await context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == "501000");
            var rentAcc = await context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == "602000");
            var utilAcc = await context.Accounts.FirstOrDefaultAsync(a => a.AccountCode == "603000");
            var cc = await context.CostCenters.FirstOrDefaultAsync();
            var mainBranch = await context.Branches.OrderBy(b => b.BranchID).FirstOrDefaultAsync();

            if (cashAcc == null || salesAcc == null || rentAcc == null || cogsAcc == null || invAcc == null)
            {
                return;
            }

            if (!existingNumbers.Contains("JV-202610-0001"))
            {
                var jv1 = new JournalEntry
                {
                    EntryNumber = "JV-202610-0001",
                    TransactionDate = DateTime.Now.AddDays(-30),
                    Description = "قيد افتتاح إيداع رأس المال النقدي في الخزينة الرئيسية",
                    Amount = 1000000m,
                    Type = "General",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = "CAP-OPEN-01",
                    SourceDocument = "Manual",
                    CreatedBy = "كريم سامي (Accountant)",
                    Lines = new List<JournalEntryLine>
                    {
                        new() { AccountID = cashAcc.AccountID, Debit = 1000000m, Credit = 0m, Description = "إيداع رأس المال نقداً بالخزينة", CostCenterID = cc?.CostCenterID },
                        new() { AccountID = (capAcc ?? cashAcc).AccountID, Debit = 0m, Credit = 1000000m, Description = "حصة رأس المال المدفوع للمؤسسين", CostCenterID = cc?.CostCenterID }
                    }
                };
                context.JournalEntries.Add(jv1);
            }

            if (!existingNumbers.Contains("JV-202611-0002"))
            {
                var jv2 = new JournalEntry
                {
                    EntryNumber = "JV-202611-0002",
                    TransactionDate = DateTime.Now.AddDays(-10),
                    Description = "إثبات إيراد مبيعات نقدية لخادم HPE DL380 فاتورة #INV-202611-001",
                    Amount = 210900m,
                    Type = "Sale",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = "INV-202611-001",
                    SourceDocument = "SalesInvoice",
                    CreatedBy = "Sales Auto-Post",
                    Lines = new List<JournalEntryLine>
                    {
                        new() { AccountID = cashAcc.AccountID, Debit = 210900m, Credit = 0m, Description = "استلام نقدية فاتورة INV-202611-001", CostCenterID = cc?.CostCenterID },
                        new() { AccountID = salesAcc.AccountID, Debit = 0m, Credit = 185000m, Description = "صافي مبيعات خادم مركزي", CostCenterID = cc?.CostCenterID },
                        new() { AccountID = (vatOutAcc ?? cashAcc).AccountID, Debit = 0m, Credit = 25900m, Description = "ضريبة القيمة المضافة 14%", CostCenterID = cc?.CostCenterID }
                    }
                };
                context.JournalEntries.Add(jv2);
            }

            if (!existingNumbers.Contains("JV-202611-0003"))
            {
                var jv3 = new JournalEntry
                {
                    EntryNumber = "JV-202611-0003",
                    TransactionDate = DateTime.Now.AddDays(-10),
                    Description = "قيد تكلفة البضاعة المباعة وصرف المستودع لفاتورة #INV-202611-001",
                    Amount = 155000m,
                    Type = "Expense",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = "COGS-INV-202611-001",
                    SourceDocument = "SalesInvoice",
                    CreatedBy = "Inventory Auto-Sync",
                    Lines = new List<JournalEntryLine>
                    {
                        new() { AccountID = cogsAcc.AccountID, Debit = 155000m, Credit = 0m, Description = "تكلفة مبيعات خادم HPE DL380", CostCenterID = cc?.CostCenterID },
                        new() { AccountID = invAcc.AccountID, Debit = 0m, Credit = 155000m, Description = "صرف المخزون من المستودع الرئيسي", CostCenterID = cc?.CostCenterID }
                    }
                };
                context.JournalEntries.Add(jv3);
            }

            if (!existingNumbers.Contains("JV-202611-0004"))
            {
                var jv4 = new JournalEntry
                {
                    EntryNumber = "JV-202611-0004",
                    TransactionDate = DateTime.Now.AddDays(-8),
                    Description = "سداد إيجار المقر الإداري والمستودع المركزي لشهر نوفمبر",
                    Amount = 25000m,
                    Type = "Expense",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = "RENT-NOV-2026",
                    SourceDocument = "Manual",
                    CreatedBy = "كريم سامي (Accountant)",
                    Lines = new List<JournalEntryLine>
                    {
                        new() { AccountID = rentAcc.AccountID, Debit = 25000m, Credit = 0m, Description = "إيجار نوفمبر 2026", CostCenterID = cc?.CostCenterID },
                        new() { AccountID = cashAcc.AccountID, Debit = 0m, Credit = 25000m, Description = "صرف نقدية من الخزينة", CostCenterID = cc?.CostCenterID }
                    }
                };
                context.JournalEntries.Add(jv4);
            }

            if (utilAcc != null && !existingNumbers.Contains("JV-202611-0005"))
            {
                var jv5 = new JournalEntry
                {
                    EntryNumber = "JV-202611-0005",
                    TransactionDate = DateTime.Now.AddDays(-3),
                    Description = "سداد فاتورة استضافة السيرفرات السحابية والإنترنت",
                    Amount = 7500m,
                    Type = "Expense",
                    Status = "Posted",
                    IsPosted = true,
                    ReferenceNumber = "CLOUD-NOV-2026",
                    SourceDocument = "Manual",
                    CreatedBy = "كريم سامي (Accountant)",
                    Lines = new List<JournalEntryLine>
                    {
                        new() { AccountID = utilAcc.AccountID, Debit = 7500m, Credit = 0m, Description = "مصروفات سيرفرات سحابية وإنترنت", CostCenterID = cc?.CostCenterID },
                        new() { AccountID = cashAcc.AccountID, Debit = 0m, Credit = 7500m, Description = "صرف نقدية من الخزينة", CostCenterID = cc?.CostCenterID }
                    }
                };
                context.JournalEntries.Add(jv5);
            }

            if (context.ChangeTracker.HasChanges())
            {
                await context.SaveChangesAsync();
            }

            // Backfill branch attribution for legacy journal entries so branch-filtered
            // statements do not silently omit historical postings.
            if (mainBranch != null)
            {
                var unassignedEntries = await context.JournalEntries
                    .Where(j => j.BranchID == null)
                    .ToListAsync();
                if (unassignedEntries.Count > 0)
                {
                    foreach (var entry in unassignedEntries)
                    {
                        entry.BranchID = mainBranch.BranchID;
                    }
                    await context.SaveChangesAsync();
                }
            }
        }
    }
}
