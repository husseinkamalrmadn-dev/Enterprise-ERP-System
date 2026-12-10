using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Services;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace EnterpriseERP.API.Data
{
    public interface ITenantOwned
    {
        int TenantId { get; set; }
    }

    public abstract class TenantOwnedEntity : ITenantOwned
    {
        public int TenantId { get; set; }
    }

    public class SubscriptionPlan
    {
        [Key]
        public int SubscriptionPlanId { get; set; }

        [Required, MaxLength(30)]
        public string Code { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public int MaxUsers { get; set; }
        public int MaxBranches { get; set; }
        public int MaxWarehouses { get; set; }
        public int MaxImportRows { get; set; }
        public bool IncludesForecasting { get; set; }
        public bool IncludesAdvancedAnalytics { get; set; }
        public bool IncludesAuditLogs { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class Tenant
    {
        [Key]
        public int TenantId { get; set; }

        [Required, MaxLength(160)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(80)]
        public string Slug { get; set; } = string.Empty;

        [Required, MaxLength(3)]
        public string CurrencyCode { get; set; } = "KWD";

        [Required, MaxLength(30)]
        public string Status { get; set; } = "Trial";

        public int SubscriptionPlanId { get; set; }
        public SubscriptionPlan? SubscriptionPlan { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? TrialEndsAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class AppUser : TenantOwnedEntity
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Username { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Email { get; set; }

        [Required]
        [MaxLength(500)]
        [JsonIgnore]
        public string PasswordHash { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)]
        public string Role { get; set; } = "User"; // Admin, Accountant, Sales, Warehouse, User

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<AppUserBranch> BranchAccess { get; set; } = new List<AppUserBranch>();
    }

    public class Branch : TenantOwnedEntity
    {
        [Key]
        public int BranchID { get; set; }

        [Required]
        [MaxLength(30)]
        public string Code { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string NameAr { get; set; } = string.Empty;

        [MaxLength(200)]
        public string NameEn { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? Address { get; set; }

        [MaxLength(50)]
        public string? Phone { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class AppUserBranch : TenantOwnedEntity
    {
        public int AppUserId { get; set; }
        public AppUser AppUser { get; set; } = null!;

        public int BranchID { get; set; }
        public Branch Branch { get; set; } = null!;
    }

    public class Customer : TenantOwnedEntity
    {
        [Key]
        public int CustomerID { get; set; }

        [Required]
        [MaxLength(200)]
        public string CustomerName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? TaxNumber { get; set; }

        [MaxLength(50)]
        public string? Phone { get; set; }

        [MaxLength(200)]
        public string? Email { get; set; }

        public decimal CreditLimit { get; set; }

        [Required]
        [MaxLength(30)]
        public string CustomerTier { get; set; } = "Retail"; // Retail, Wholesale, VIP

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class Product : TenantOwnedEntity
    {
        [Key]
        public int ProductID { get; set; }
        public string SKU { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;

        // Flexible Multi-Price Tiers & Margin Control
        public decimal? RetailPrice { get; set; }
        public decimal? WholesalePrice { get; set; }
        public decimal? SpecialPrice { get; set; }
        public decimal MinAllowedPrice { get; set; }
        public bool AllowCustomPrice { get; set; } = true;

        // Legacy & Cost Pricing (retained for backward compatibility & margin tracking)
        public decimal UnitPrice { get; set; }
        public decimal CostPrice { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "كمية المخزون يجب ألا تكون سالبة")]
        public int StockQuantity { get; set; } = 0;
        public int ReorderLevel { get; set; } = 10;
        public bool IsActive { get; set; } = true;
    }

    public class Warehouse : TenantOwnedEntity
    {
        [Key]
        public int WarehouseID { get; set; }
        public string WarehouseName { get; set; } = string.Empty;
        public string? Location { get; set; }
        public int? BranchID { get; set; }
        public Branch? Branch { get; set; }
    }

    public class ProductStock : TenantOwnedEntity
    {
        [Key]
        public int StockID { get; set; }
        public int ProductID { get; set; }
        public int WarehouseID { get; set; }
        public decimal QuantityOnHand { get; set; }
        public decimal QuantityReserved { get; set; }
    }

    public class ProductPrice : TenantOwnedEntity
    {
        [Key]
        public int ProductPriceID { get; set; }
        public int ProductID { get; set; }
        public int? CustomerID { get; set; }
        public int? BranchID { get; set; }

        [Required]
        [MaxLength(30)]
        public string PriceTier { get; set; } = "Retail";

        [Required]
        [MaxLength(10)]
        public string CurrencyCode { get; set; } = "KWD";

        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [MaxLength(100)]
        public string CreatedBy { get; set; } = "System";

        public DateTime? UpdatedAt { get; set; }

        [MaxLength(100)]
        public string? UpdatedBy { get; set; }
    }

    public class StockMovement : TenantOwnedEntity
    {
        [Key]
        public int StockMovementID { get; set; }
        public int ProductID { get; set; }

        [Required]
        [MaxLength(20)]
        public string MovementType { get; set; } = string.Empty;

        public int? SourceWarehouseID { get; set; }
        public int? DestinationWarehouseID { get; set; }
        public decimal Quantity { get; set; }

        [MaxLength(100)]
        public string? Reference { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [Required]
        [MaxLength(100)]
        public string CreatedBy { get; set; } = "System";
    }

    public class SalesOrder : TenantOwnedEntity
    {
        [Key]
        public int OrderID { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int CustomerID { get; set; }
        public int? BranchID { get; set; }
        public Branch? Branch { get; set; }
        public DateTime OrderDate { get; set; } = DateTime.Now;
        public string Status { get; set; } = "Confirmed";
        public decimal TotalAmount { get; set; }

        public int? SalesmanId { get; set; }
        public AppUser? Salesman { get; set; }

        [Required]
        [MaxLength(10)]
        public string CurrencyCode { get; set; } = "KWD"; // KWD, SAR, EGP, USD

        public decimal ExchangeRate { get; set; } = 1m;
        public decimal TaxRate { get; set; } = 0m;
        public decimal TaxAmount { get; set; } = 0m;
        public decimal BaseCurrencyTotal { get; set; } = 0m;

        [NotMapped]
        public List<SalesOrderItem>? Items { get; set; }
    }

    public class SalesOrderItem : TenantOwnedEntity
    {
        [Key]
        public int OrderItemID { get; set; }
        public int OrderID { get; set; }
        public int ProductID { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Discount { get; set; }

        [Required]
        [MaxLength(30)]
        public string PriceTierUsed { get; set; } = "Retail"; // Retail, Wholesale, Special, Custom

        public decimal UnitCostAtSale { get; set; }
        public decimal LineProfit { get; set; }
    }

    // MODULE 1: Suppliers & Purchases
    public class Supplier : TenantOwnedEntity
    {
        [Key]
        public int SupplierID { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string? ContactPerson { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class PurchaseOrder : TenantOwnedEntity
    {
        [Key]
        public int PurchaseOrderID { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int SupplierID { get; set; }
        public int? BranchID { get; set; }
        public int? WarehouseID { get; set; }
        public DateTime OrderDate { get; set; } = DateTime.Now;
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = "Confirmed"; // Confirmed, Pending, Received, Cancelled
        public int? ProductID { get; set; }
        public int? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? Notes { get; set; }
    }

    public class PurchaseOrderItem : TenantOwnedEntity
    {
        [Key]
        public int PurchaseOrderItemID { get; set; }
        public int PurchaseOrderID { get; set; }
        public int ProductID { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
    }

    // MODULE 2: Core Accounting & Finance
    public class Account : TenantOwnedEntity
    {
        [Key]
        public int AccountID { get; set; }

        [Required]
        [MaxLength(50)]
        public string AccountCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string AccountNameAr { get; set; } = string.Empty;

        [MaxLength(200)]
        public string AccountNameEn { get; set; } = string.Empty;

        [NotMapped, JsonIgnore]
        public string NameAr { get => AccountNameAr; set => AccountNameAr = value; }

        [NotMapped, JsonIgnore]
        public string NameEn { get => AccountNameEn; set => AccountNameEn = value; }

        [Required]
        [MaxLength(30)]
        public string AccountType { get; set; } = "Asset"; // Asset, Liability, Equity, Revenue, Expense

        [Required]
        [MaxLength(10)]
        public string NormalBalance { get; set; } = "Debit"; // Debit, Credit

        public int? ParentAccountId { get; set; }
        public Account? ParentAccount { get; set; }
        public ICollection<Account> SubAccounts { get; set; } = new List<Account>();
        public bool IsPostingAllowed { get; set; } = true;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class CostCenter : TenantOwnedEntity
    {
        [Key]
        public int CostCenterID { get; set; }

        [Required]
        [MaxLength(50)]
        public string Code { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class JournalEntry : TenantOwnedEntity
    {
        [Key]
        public int EntryID { get; set; }

        [MaxLength(50)]
        public string? EntryNumber { get; set; }

        public DateTime TransactionDate { get; set; } = DateTime.Now;

        [Required]
        [MaxLength(1000)]
        public string Description { get; set; } = string.Empty;

        public decimal Amount { get; set; }

        [MaxLength(30)]
        public string Type { get; set; } = "Expense"; // Income, Expense, Purchase, Sale, SaleReturn, Receipt, Payment, General

        [MaxLength(30)]
        public string Status { get; set; } = "Posted"; // Draft, Posted, Reversed

        public bool IsPosted { get; set; } = true;

        [MaxLength(100)]
        public string? ReferenceNumber { get; set; }

        [MaxLength(50)]
        public string? SourceDocument { get; set; } // SalesInvoice, SalesReturn, PurchaseOrder, Receipt, Payment, Manual, ManualReverse

        public int? SourceDocumentID { get; set; }

        [MaxLength(100)]
        public string? CreatedBy { get; set; } = "System Admin";

        public int? BranchID { get; set; }
        public Branch? Branch { get; set; }

        public ICollection<JournalEntryLine> Lines { get; set; } = new List<JournalEntryLine>();

        [NotMapped, JsonIgnore]
        public DateTime EntryDate { get => TransactionDate; set => TransactionDate = value; }

        [NotMapped, JsonIgnore]
        public string? ReferenceType { get => SourceDocument; set => SourceDocument = value; }

        [NotMapped, JsonIgnore]
        public int? ReferenceId { get => SourceDocumentID; set => SourceDocumentID = value; }
    }

    public class JournalEntryLine : TenantOwnedEntity
    {
        [Key]
        public int LineID { get; set; }
        public int JournalEntryID { get; set; }
        public JournalEntry? JournalEntry { get; set; }
        public int AccountID { get; set; }
        public Account? Account { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public int? CostCenterID { get; set; }
        public CostCenter? CostCenter { get; set; }

        [NotMapped, JsonIgnore]
        public int AccountId { get => AccountID; set => AccountID = value; }

        [NotMapped, JsonIgnore]
        public int? CostCenterId { get => CostCenterID; set => CostCenterID = value; }

        [NotMapped, JsonIgnore]
        public string? Memo { get => Description; set => Description = value; }
    }

    // Commercial Invoices & Sales Cycle (Quotation -> SalesOrder -> Invoice -> CreditNote)
    public class Invoice : TenantOwnedEntity
    {
        [Key]
        public int InvoiceID { get; set; }

        [Required]
        [MaxLength(50)]
        public string InvoiceNumber { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)]
        public string DocumentType { get; set; } = "Invoice"; // Quotation, SalesOrder, Invoice, CreditNote

        [MaxLength(100)]
        public string? ReferenceNumber { get; set; }

        public int? RelatedInvoiceID { get; set; }
        public Invoice? RelatedInvoice { get; set; }
        public int CustomerID { get; set; }
        public Customer? Customer { get; set; }

        [MaxLength(50)]
        public string? CustomerTaxNumber { get; set; }

        public int? BranchID { get; set; }
        public Branch? Branch { get; set; }
        public int WarehouseID { get; set; }
        public Warehouse? Warehouse { get; set; }
        public int? CostCenterID { get; set; }
        public CostCenter? CostCenter { get; set; }

        public int? SalesmanId { get; set; }
        public AppUser? Salesman { get; set; }

        [Required]
        [MaxLength(10)]
        public string CurrencyCode { get; set; } = "KWD"; // KWD, SAR, EGP, USD

        public decimal ExchangeRate { get; set; } = 1m;
        public decimal TaxRate { get; set; } = 0m;
        public decimal TaxAmount { get; set; } = 0m;
        public decimal BaseCurrencyTotal { get; set; } = 0m;

        public DateTime IssueDate { get; set; } = DateTime.Now;
        public DateTime DueDate { get; set; } = DateTime.Now.AddDays(30);

        [MaxLength(30)]
        public string PaymentTerms { get; set; } = "Cash"; // Cash, Net15, Net30, Net60

        [MaxLength(30)]
        public string Status { get; set; } = "Issued"; // Draft, Confirmed, Issued, Partially Paid, Paid, Voided/Returned

        public decimal SubTotal { get; set; }

        [MaxLength(30)]
        public string DiscountType { get; set; } = "Fixed"; // Fixed, Percentage

        public decimal DiscountRate { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalTax { get; set; }
        public decimal GrandTotal { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingBalance { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        [MaxLength(100)]
        public string CreatedBy { get; set; } = "System Admin";

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public ICollection<InvoiceItem> Items { get; set; } = new List<InvoiceItem>();

        [NotMapped, JsonIgnore]
        public int? BranchId { get => BranchID; set => BranchID = value; }

        [NotMapped]
        public decimal TotalCost => Math.Round(Items?.Sum(i => i.Quantity * i.CostPrice) ?? 0m, 2);

        [NotMapped]
        public decimal GrossProfit => Math.Round((SubTotal - TotalDiscount) - TotalCost, 2);

        [NotMapped]
        public decimal ProfitMarginPercent => (SubTotal - TotalDiscount) > 0
            ? Math.Round((GrossProfit / (SubTotal - TotalDiscount)) * 100m, 2)
            : 0m;
    }

    public class InvoiceItem : TenantOwnedEntity
    {
        [Key]
        public int InvoiceItemID { get; set; }
        public int InvoiceID { get; set; }
        public Invoice? Invoice { get; set; }
        public int ProductID { get; set; }
        public Product? Product { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal CostPrice { get; set; }
        public decimal DiscountRate { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxRate { get; set; } = 14m;
        public decimal TaxAmount { get; set; }
        public decimal LineTotal { get; set; }
        public decimal ProfitMargin { get; set; }

        [Required]
        [MaxLength(30)]
        public string PriceTierUsed { get; set; } = "Retail"; // Retail, Wholesale, Special, Custom

        public decimal UnitCostAtSale { get; set; }
        public decimal LineProfit { get; set; }

        [NotMapped, JsonIgnore]
        public decimal LineDiscount { get => DiscountAmount; set => DiscountAmount = value; }
    }

    // MODULE 3: HR & Payroll
    public class Employee : TenantOwnedEntity
    {
        [Key]
        public int EmployeeID { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string JobTitle { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public decimal BasicSalary { get; set; }
        public DateTime HireDate { get; set; } = DateTime.Now;
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class Payroll : TenantOwnedEntity
    {
        [Key]
        public int PayrollID { get; set; }
        public int EmployeeID { get; set; }
        public DateTime PaymentDate { get; set; } = DateTime.Now;
        public decimal Bonus { get; set; } = 0;
        public decimal Deductions { get; set; } = 0;
        public decimal NetSalary { get; set; }
        public string Status { get; set; } = "Paid"; // Paid, Pending
        public string? Notes { get; set; }
    }

    // MODULE 4: Audit Logs & System Settings
    public class AuditLog : TenantOwnedEntity
    {
        [Key]
        public int LogID { get; set; }

        [Required]
        [MaxLength(50)]
        public string Action { get; set; } = string.Empty; // CREATE, UPDATE, DELETE, APPROVE, REVERSE, CONVERT, STOCK_SYNC, PAYMENT

        [Required]
        [MaxLength(50)]
        public string EntityName { get; set; } = string.Empty; // Product, Customer, Supplier, SalesOrder, Invoice, JournalEntry, Account, CostCenter, AppUser

        [Required]
        [MaxLength(50)]
        public string EntityID { get; set; } = string.Empty;

        public DateTime Timestamp { get; set; } = DateTime.Now;

        [Required]
        [MaxLength(100)]
        public string PerformedBy { get; set; } = "System Admin";

        [MaxLength(1000)]
        public string? Details { get; set; }

        [NotMapped, JsonIgnore]
        public string EntityId { get => EntityID; set => EntityID = value; }

        [NotMapped, JsonIgnore]
        public string? Summary { get => Details; set => Details = value; }
    }

    public class SystemSetting : TenantOwnedEntity
    {
        [Key]
        public int SettingID { get; set; }
        public string CompanyName { get; set; } = "New Trina Company | شركة نيو ترينا";
        public string? CompanyLogoUrl { get; set; }
        public string? TaxNumber { get; set; } = "310458923100003";
        public string? CurrencySymbol { get; set; } = "د.ك";
        public string? Phone { get; set; } = "+965 2200 1234";
        public string? Email { get; set; } = "info@newtrina.com";
        public string? Address { get; set; } = "مدينة الكويت، دولة الكويت";
        public string? CommercialRegister { get; set; } = "CR-1049283";
    }

    public class RolePermission : TenantOwnedEntity
    {
        [Key]
        public int RolePermissionID { get; set; }

        [Required, MaxLength(30)]
        public string Role { get; set; } = string.Empty;

        [Required, MaxLength(40)]
        public string Module { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string Action { get; set; } = string.Empty;

        public bool IsAllowed { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        [MaxLength(100)]
        public string UpdatedBy { get; set; } = "System";
    }

    public sealed class ImportJob : TenantOwnedEntity
    {
        [Key]
        public Guid ImportJobId { get; set; } = Guid.NewGuid();

        [Required, MaxLength(40)]
        public string Entity { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string Status { get; set; } = "Queued";

        [Required]
        public string RequestJson { get; set; } = string.Empty;

        public int TotalRows { get; set; }
        public int ProcessedRows { get; set; }
        public int ImportedRows { get; set; }
        public int FailedRows { get; set; }
        public int? BranchID { get; set; }
        public int? WarehouseID { get; set; }
        public bool AffectStock { get; set; }
        public int BatchSize { get; set; }
        public int CreatedByUserId { get; set; }

        [MaxLength(1000)]
        public string? ErrorMessage { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public sealed class ImportJobRowResult : TenantOwnedEntity
    {
        [Key]
        public Guid ImportJobRowResultId { get; set; } = Guid.NewGuid();
        public Guid ImportJobId { get; set; }
        public ImportJob? ImportJob { get; set; }
        public int RowNumber { get; set; }

        [Required, MaxLength(2000)]
        public string Message { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class AppDbContext : DbContext
    {
        private readonly ITenantContext _tenantContext;

        public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenantContext) : base(options)
        {
            _tenantContext = tenantContext;
        }

        private int? CurrentTenantId => _tenantContext.TenantId;
        public int? TenantScopeId => CurrentTenantId;

        public override int SaveChanges()
        {
            StampTenantOwnership();
            return base.SaveChanges();
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            StampTenantOwnership();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            StampTenantOwnership();
            return SaveChangesWithQuotaCheckAsync(cancellationToken);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            StampTenantOwnership();
            return SaveChangesWithQuotaCheckAsync(cancellationToken, acceptAllChangesOnSuccess);
        }

        private async Task<int> SaveChangesWithQuotaCheckAsync(
            CancellationToken cancellationToken,
            bool acceptAllChangesOnSuccess = true)
        {
            await EnsureTenantQuotasAsync(cancellationToken);
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private async Task EnsureTenantQuotasAsync(CancellationToken cancellationToken)
        {
            var tenantId = CurrentTenantId;
            if (!tenantId.HasValue)
                return;

            var addedUsers = ChangeTracker.Entries<AppUser>().Count(entry => entry.State == EntityState.Added);
            var addedBranches = ChangeTracker.Entries<Branch>().Count(entry => entry.State == EntityState.Added);
            var addedWarehouses = ChangeTracker.Entries<Warehouse>().Count(entry => entry.State == EntityState.Added);
            var hasRelevantChanges = ChangeTracker.Entries<ITenantOwned>().Any(entry =>
                entry.State is EntityState.Added or EntityState.Modified
                && entry.Entity is not ImportJob and not ImportJobRowResult);
            if (addedUsers + addedBranches + addedWarehouses == 0 && !hasRelevantChanges)
                return;

            var tenantPlan = await Tenants.AsNoTracking()
                .Where(tenant => tenant.TenantId == tenantId.Value)
                .Select(tenant => new
                {
                    tenant.Status,
                    tenant.TrialEndsAt,
                    tenant.SubscriptionPlan!.MaxUsers,
                    tenant.SubscriptionPlan.MaxBranches,
                    tenant.SubscriptionPlan.MaxWarehouses
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (tenantPlan == null)
                throw new InvalidOperationException("The tenant context does not identify an existing workspace.");
            if (tenantPlan.Status is "Suspended" or "Disabled")
                throw new TenantQuotaExceededException("TENANT_SUSPENDED", "This workspace is suspended.");
            if (tenantPlan.Status == "Trial" && tenantPlan.TrialEndsAt.HasValue && tenantPlan.TrialEndsAt.Value <= DateTime.UtcNow)
                throw new TenantQuotaExceededException("TRIAL_EXPIRED", "This workspace trial has expired. Choose a plan to continue.");

            if (addedUsers > 0 && await AppUsers.CountAsync(cancellationToken) + addedUsers > tenantPlan.MaxUsers)
                throw new TenantQuotaExceededException("USER_QUOTA_EXCEEDED", "The workspace user limit has been reached.");
            if (addedBranches > 0 && await Branches.CountAsync(cancellationToken) + addedBranches > tenantPlan.MaxBranches)
                throw new TenantQuotaExceededException("BRANCH_QUOTA_EXCEEDED", "The workspace branch limit has been reached.");
            if (addedWarehouses > 0 && await Warehouses.CountAsync(cancellationToken) + addedWarehouses > tenantPlan.MaxWarehouses)
                throw new TenantQuotaExceededException("WAREHOUSE_QUOTA_EXCEEDED", "The workspace warehouse limit has been reached.");
        }

        private void ApplyTenantModelConfiguration<TEntity>(ModelBuilder modelBuilder)
            where TEntity : class, ITenantOwned
        {
            var entity = modelBuilder.Entity<TEntity>();
            entity.HasQueryFilter(row => row.TenantId == CurrentTenantId);
            entity.HasOne<Tenant>()
                .WithMany()
                .HasForeignKey(row => row.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        private void StampTenantOwnership()
        {
            var tenantId = CurrentTenantId;
            foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
            {
                if (!tenantId.HasValue || tenantId.Value <= 0)
                    throw new InvalidOperationException("A valid tenant context is required to save tenant-owned records.");

                if (entry.State == EntityState.Added)
                {
                    entry.Entity.TenantId = tenantId.Value;
                    continue;
                }

                if (entry.Entity.TenantId != tenantId.Value)
                    throw new InvalidOperationException("A record cannot be modified outside its owning tenant.");

                entry.Property(nameof(ITenantOwned.TenantId)).IsModified = false;
            }
        }

        public DbSet<AppUser> AppUsers => Set<AppUser>();
        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
        public DbSet<Branch> Branches => Set<Branch>();
        public DbSet<AppUserBranch> AppUserBranches => Set<AppUserBranch>();
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<Warehouse> Warehouses => Set<Warehouse>();
        public DbSet<ProductStock> ProductStock => Set<ProductStock>();
        public DbSet<ProductPrice> ProductPrices => Set<ProductPrice>();
        public DbSet<StockMovement> StockMovements => Set<StockMovement>();
        public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
        public DbSet<SalesOrderItem> SalesOrderItems => Set<SalesOrderItem>();

        // Core Accounting & Cost Centers
        public DbSet<Account> Accounts => Set<Account>();
        public DbSet<CostCenter> CostCenters => Set<CostCenter>();
        public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
        public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();

        // Commercial Invoices & Sales Cycle
        public DbSet<Invoice> Invoices => Set<Invoice>();
        public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();

        // Suppliers & Purchases
        public DbSet<Supplier> Suppliers => Set<Supplier>();
        public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
        public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();

        // HR & Payroll
        public DbSet<Employee> Employees => Set<Employee>();
        public DbSet<Payroll> Payroll => Set<Payroll>();

        // Audit Logs & Settings
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
        public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
        public DbSet<ImportJob> ImportJobs => Set<ImportJob>();
        public DbSet<ImportJobRowResult> ImportJobRowResults => Set<ImportJobRowResult>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Tenant>()
                .HasIndex(tenant => tenant.Slug)
                .IsUnique();
            modelBuilder.Entity<SubscriptionPlan>()
                .HasIndex(plan => plan.Code)
                .IsUnique();
            modelBuilder.Entity<Tenant>()
                .HasOne(tenant => tenant.SubscriptionPlan)
                .WithMany()
                .HasForeignKey(tenant => tenant.SubscriptionPlanId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<SubscriptionPlan>().HasData(
                new SubscriptionPlan
                {
                    SubscriptionPlanId = 1, Code = "FREE", Name = "Free Trial",
                    MaxUsers = 5, MaxBranches = 1, MaxWarehouses = 2, MaxImportRows = 1000,
                    IncludesForecasting = false, IncludesAdvancedAnalytics = false, IncludesAuditLogs = true, IsActive = true
                },
                new SubscriptionPlan
                {
                    SubscriptionPlanId = 2, Code = "PRO", Name = "Pro",
                    MaxUsers = 25, MaxBranches = 10, MaxWarehouses = 50, MaxImportRows = 10000,
                    IncludesForecasting = true, IncludesAdvancedAnalytics = true, IncludesAuditLogs = true, IsActive = true
                },
                new SubscriptionPlan
                {
                    SubscriptionPlanId = 3, Code = "ENTERPRISE", Name = "Enterprise",
                    MaxUsers = int.MaxValue, MaxBranches = int.MaxValue, MaxWarehouses = int.MaxValue, MaxImportRows = 500000,
                    IncludesForecasting = true, IncludesAdvancedAnalytics = true, IncludesAuditLogs = true, IsActive = true
                });
            modelBuilder.Entity<Tenant>().HasData(
                new Tenant
                {
                    TenantId = 1, Name = "New Trina Company", Slug = "new-trina",
                    CurrencyCode = "KWD", Status = "Active", SubscriptionPlanId = 2,
                    CreatedAt = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc)
                },
                new Tenant
                {
                    TenantId = 2, Name = "New Trina SaaS Platform", Slug = "platform",
                    CurrencyCode = "KWD", Status = "Active", SubscriptionPlanId = 3,
                    CreatedAt = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc)
                },
                new Tenant
                {
                    TenantId = 3, Name = "New Trina SaaS Demo", Slug = "trina-demo",
                    CurrencyCode = "KWD", Status = "Trial", SubscriptionPlanId = 2,
                    CreatedAt = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc)
                });

            modelBuilder.Entity<ImportJob>()
                .HasIndex(job => new { job.TenantId, job.CreatedAt });
            modelBuilder.Entity<ImportJob>()
                .HasIndex(job => new { job.TenantId, job.Status });
            modelBuilder.Entity<ImportJobRowResult>()
                .HasIndex(row => new { row.TenantId, row.ImportJobId, row.RowNumber })
                .IsUnique();
            modelBuilder.Entity<ImportJobRowResult>()
                .HasOne(row => row.ImportJob)
                .WithMany()
                .HasForeignKey(row => row.ImportJobId)
                .OnDelete(DeleteBehavior.Cascade);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                         .Where(type => typeof(ITenantOwned).IsAssignableFrom(type.ClrType)))
            {
                var entity = modelBuilder.Entity(entityType.ClrType);
                foreach (var indexedProperty in new[] { "CreatedAt", "Status", "SKU" })
                {
                    if (entityType.FindProperty(indexedProperty) != null)
                        entity.HasIndex("TenantId", indexedProperty);
                }

                var method = typeof(AppDbContext).GetMethod(
                    nameof(ApplyTenantModelConfiguration),
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                    .MakeGenericMethod(entityType.ClrType);
                method.Invoke(this, new object[] { modelBuilder });
            }

            // System Users
            modelBuilder.Entity<AppUser>()
                .HasIndex(u => new { u.TenantId, u.Role });

            modelBuilder.Entity<RolePermission>()
                .HasIndex(permission => new { permission.TenantId, permission.Role, permission.Module, permission.Action })
                .IsUnique();

            // Branches
            modelBuilder.Entity<Branch>()
                .HasIndex(b => new { b.TenantId, b.Code })
                .IsUnique();

            modelBuilder.Entity<AppUser>()
                .HasIndex(user => new { user.TenantId, user.Username })
                .IsUnique();

            modelBuilder.Entity<AppUser>()
                .HasIndex(user => new { user.TenantId, user.Email })
                .IsUnique()
                .HasFilter("[Email] IS NOT NULL");

            modelBuilder.Entity<Product>()
                .HasIndex(product => new { product.TenantId, product.SKU })
                .IsUnique();

            modelBuilder.Entity<AppUserBranch>()
                .HasKey(userBranch => new { userBranch.AppUserId, userBranch.BranchID });

            modelBuilder.Entity<AppUserBranch>()
                .HasOne(userBranch => userBranch.AppUser)
                .WithMany(user => user.BranchAccess)
                .HasForeignKey(userBranch => userBranch.AppUserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<AppUserBranch>()
                .HasOne(userBranch => userBranch.Branch)
                .WithMany()
                .HasForeignKey(userBranch => userBranch.BranchID)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Warehouse>()
                .HasOne(warehouse => warehouse.Branch)
                .WithMany()
                .HasForeignKey(warehouse => warehouse.BranchID)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<ProductStock>()
                .HasIndex(stock => new { stock.TenantId, stock.ProductID, stock.WarehouseID })
                .IsUnique();

            modelBuilder.Entity<ProductPrice>().Property(price => price.UnitPrice).HasPrecision(18, 3);
            modelBuilder.Entity<StockMovement>().Property(movement => movement.Quantity).HasPrecision(18, 2);
            modelBuilder.Entity<ProductPrice>()
                .HasIndex(price => new { price.TenantId, price.ProductID, price.PriceTier })
                .IsUnique()
                .HasFilter("[CustomerID] IS NULL AND [BranchID] IS NULL");
            modelBuilder.Entity<ProductPrice>()
                .HasIndex(price => new { price.TenantId, price.ProductID, price.CustomerID, price.PriceTier })
                .IsUnique()
                .HasFilter("[CustomerID] IS NOT NULL AND [BranchID] IS NULL");
            modelBuilder.Entity<ProductPrice>()
                .HasIndex(price => new { price.TenantId, price.ProductID, price.BranchID, price.PriceTier })
                .IsUnique()
                .HasFilter("[CustomerID] IS NULL AND [BranchID] IS NOT NULL");
            modelBuilder.Entity<ProductPrice>()
                .HasIndex(price => new { price.TenantId, price.ProductID, price.CustomerID, price.BranchID, price.PriceTier })
                .IsUnique()
                .HasFilter("[CustomerID] IS NOT NULL AND [BranchID] IS NOT NULL");

            modelBuilder.Entity<ProductPrice>()
                .HasOne<Product>()
                .WithMany()
                .HasForeignKey(price => price.ProductID)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ProductPrice>()
                .HasOne<Customer>()
                .WithMany()
                .HasForeignKey(price => price.CustomerID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<ProductPrice>()
                .HasOne<Branch>()
                .WithMany()
                .HasForeignKey(price => price.BranchID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StockMovement>()
                .HasIndex(movement => movement.CreatedAt);
            modelBuilder.Entity<StockMovement>()
                .HasIndex(movement => movement.ProductID);
            modelBuilder.Entity<StockMovement>()
                .HasOne<Product>()
                .WithMany()
                .HasForeignKey(movement => movement.ProductID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<StockMovement>()
                .HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(movement => movement.SourceWarehouseID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<StockMovement>()
                .HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(movement => movement.DestinationWarehouseID)
                .OnDelete(DeleteBehavior.Restrict);

            // Configure Decimal precision for SQL Server
            modelBuilder.Entity<Customer>().Property(c => c.CreditLimit).HasPrecision(18, 2);

            modelBuilder.Entity<Product>().Property(p => p.UnitPrice).HasPrecision(18, 2);
            modelBuilder.Entity<Product>().Property(p => p.RetailPrice).HasPrecision(18, 3);
            modelBuilder.Entity<Product>().Property(p => p.WholesalePrice).HasPrecision(18, 3);
            modelBuilder.Entity<Product>().Property(p => p.SpecialPrice).HasPrecision(18, 3);
            modelBuilder.Entity<Product>().Property(p => p.MinAllowedPrice).HasPrecision(18, 3);
            modelBuilder.Entity<Product>().Property(p => p.CostPrice).HasPrecision(18, 3);

            modelBuilder.Entity<ProductStock>().Property(ps => ps.QuantityOnHand).HasPrecision(18, 2);
            modelBuilder.Entity<ProductStock>().Property(ps => ps.QuantityReserved).HasPrecision(18, 2);

            modelBuilder.Entity<SalesOrder>().Property(so => so.TotalAmount).HasPrecision(18, 2);
            modelBuilder.Entity<SalesOrder>().Property(so => so.ExchangeRate).HasPrecision(18, 6);
            modelBuilder.Entity<SalesOrder>().Property(so => so.TaxRate).HasPrecision(5, 2);
            modelBuilder.Entity<SalesOrder>().Property(so => so.TaxAmount).HasPrecision(18, 3);
            modelBuilder.Entity<SalesOrder>().Property(so => so.BaseCurrencyTotal).HasPrecision(18, 3);

            modelBuilder.Entity<SalesOrder>()
                .HasOne(so => so.Salesman)
                .WithMany()
                .HasForeignKey(so => so.SalesmanId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<SalesOrder>()
                .HasIndex(so => so.BranchID);
            modelBuilder.Entity<SalesOrder>()
                .HasOne(so => so.Branch)
                .WithMany()
                .HasForeignKey(so => so.BranchID)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<PurchaseOrder>()
                .HasIndex(po => po.BranchID);
            modelBuilder.Entity<PurchaseOrder>()
                .HasOne<Branch>()
                .WithMany()
                .HasForeignKey(po => po.BranchID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<PurchaseOrder>()
                .HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(po => po.WarehouseID)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<SalesOrderItem>().Property(soi => soi.Quantity).HasPrecision(18, 2);
            modelBuilder.Entity<SalesOrderItem>().Property(soi => soi.UnitPrice).HasPrecision(18, 2);
            modelBuilder.Entity<SalesOrderItem>().Property(soi => soi.Discount).HasPrecision(18, 2);
            modelBuilder.Entity<SalesOrderItem>().Property(soi => soi.UnitCostAtSale).HasPrecision(18, 3);
            modelBuilder.Entity<SalesOrderItem>().Property(soi => soi.LineProfit).HasPrecision(18, 3);

            modelBuilder.Entity<PurchaseOrder>().Property(po => po.TotalAmount).HasPrecision(18, 2);
            modelBuilder.Entity<PurchaseOrder>().Property(po => po.UnitPrice).HasPrecision(18, 2);
            modelBuilder.Entity<PurchaseOrderItem>().Property(poi => poi.UnitPrice).HasPrecision(18, 2);

            modelBuilder.Entity<JournalEntry>().Property(je => je.Amount).HasPrecision(18, 2);
            modelBuilder.Entity<JournalEntryLine>().Property(jel => jel.Debit).HasPrecision(18, 2);
            modelBuilder.Entity<JournalEntryLine>().Property(jel => jel.Credit).HasPrecision(18, 2);

            // Accounts hierarchy & indexes
            modelBuilder.Entity<Account>()
                .HasOne(a => a.ParentAccount)
                .WithMany(a => a.SubAccounts)
                .HasForeignKey(a => a.ParentAccountId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Account>()
                .HasIndex(a => new { a.TenantId, a.AccountCode })
                .IsUnique();

            modelBuilder.Entity<Account>()
                .HasIndex(a => a.AccountType);

            modelBuilder.Entity<Account>()
                .HasIndex(a => a.IsActive);

            modelBuilder.Entity<CostCenter>()
                .HasIndex(c => new { c.TenantId, c.Code })
                .IsUnique();

            // Journal Entry indexes
            modelBuilder.Entity<JournalEntry>()
                .HasIndex(j => new { j.TenantId, j.EntryNumber })
                .IsUnique()
                .HasFilter("[EntryNumber] IS NOT NULL");

            modelBuilder.Entity<JournalEntry>()
                .HasIndex(j => j.TransactionDate);

            modelBuilder.Entity<JournalEntry>()
                .HasIndex(j => j.IsPosted);

            modelBuilder.Entity<JournalEntry>()
                .HasIndex(j => j.Status);

            modelBuilder.Entity<JournalEntry>()
                .HasIndex(j => new { j.SourceDocument, j.SourceDocumentID });

            // Journal Entry Lines relationship
            modelBuilder.Entity<JournalEntryLine>()
                .HasOne(l => l.JournalEntry)
                .WithMany(j => j.Lines)
                .HasForeignKey(l => l.JournalEntryID)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<JournalEntryLine>()
                .HasOne(l => l.Account)
                .WithMany()
                .HasForeignKey(l => l.AccountID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<JournalEntryLine>()
                .HasOne(l => l.CostCenter)
                .WithMany()
                .HasForeignKey(l => l.CostCenterID)
                .OnDelete(DeleteBehavior.Restrict);

            // Invoices mappings & precisions
            modelBuilder.Entity<Invoice>().Property(i => i.SubTotal).HasPrecision(18, 2);
            modelBuilder.Entity<Invoice>().Property(i => i.DiscountRate).HasPrecision(18, 2);
            modelBuilder.Entity<Invoice>().Property(i => i.TotalDiscount).HasPrecision(18, 2);
            modelBuilder.Entity<Invoice>().Property(i => i.TotalTax).HasPrecision(18, 2);
            modelBuilder.Entity<Invoice>().Property(i => i.GrandTotal).HasPrecision(18, 2);
            modelBuilder.Entity<Invoice>().Property(i => i.PaidAmount).HasPrecision(18, 2);
            modelBuilder.Entity<Invoice>().Property(i => i.RemainingBalance).HasPrecision(18, 2);
            modelBuilder.Entity<Invoice>().Property(i => i.ExchangeRate).HasPrecision(18, 6);
            modelBuilder.Entity<Invoice>().Property(i => i.TaxRate).HasPrecision(5, 2);
            modelBuilder.Entity<Invoice>().Property(i => i.TaxAmount).HasPrecision(18, 3);
            modelBuilder.Entity<Invoice>().Property(i => i.BaseCurrencyTotal).HasPrecision(18, 3);

            modelBuilder.Entity<Customer>()
                .HasIndex(c => c.CustomerTier);

            modelBuilder.Entity<Invoice>()
                .HasIndex(i => new { i.TenantId, i.InvoiceNumber })
                .IsUnique();

            modelBuilder.Entity<Invoice>()
                .HasIndex(i => i.DocumentType);

            modelBuilder.Entity<Invoice>()
                .HasIndex(i => i.Status);

            modelBuilder.Entity<Invoice>()
                .HasIndex(i => i.IssueDate);

            modelBuilder.Entity<AuditLog>()
                .HasIndex(al => al.Action);

            modelBuilder.Entity<AuditLog>()
                .HasIndex(al => al.EntityName);

            modelBuilder.Entity<AuditLog>()
                .HasIndex(al => al.Timestamp);

            modelBuilder.Entity<Invoice>()
                .HasIndex(i => i.BranchID);

            modelBuilder.Entity<Invoice>()
                .HasOne(i => i.Branch)
                .WithMany()
                .HasForeignKey(i => i.BranchID)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<JournalEntry>()
                .HasIndex(j => j.BranchID);

            modelBuilder.Entity<JournalEntry>()
                .HasOne(j => j.Branch)
                .WithMany()
                .HasForeignKey(j => j.BranchID)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Invoice>()
                .HasOne(i => i.Customer)
                .WithMany()
                .HasForeignKey(i => i.CustomerID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Invoice>()
                .HasOne(i => i.Warehouse)
                .WithMany()
                .HasForeignKey(i => i.WarehouseID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Invoice>()
                .HasOne(i => i.CostCenter)
                .WithMany()
                .HasForeignKey(i => i.CostCenterID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Invoice>()
                .HasOne(i => i.RelatedInvoice)
                .WithMany()
                .HasForeignKey(i => i.RelatedInvoiceID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Invoice>()
                .HasOne(i => i.Salesman)
                .WithMany()
                .HasForeignKey(i => i.SalesmanId)
                .OnDelete(DeleteBehavior.SetNull);

            // Invoice Items mappings & precisions
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.Quantity).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.UnitPrice).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.CostPrice).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.DiscountRate).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.DiscountAmount).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.TaxRate).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.TaxAmount).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.LineTotal).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.ProfitMargin).HasPrecision(18, 2);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.UnitCostAtSale).HasPrecision(18, 3);
            modelBuilder.Entity<InvoiceItem>().Property(ii => ii.LineProfit).HasPrecision(18, 3);

            modelBuilder.Entity<InvoiceItem>()
                .HasOne(ii => ii.Invoice)
                .WithMany(i => i.Items)
                .HasForeignKey(ii => ii.InvoiceID)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<InvoiceItem>()
                .HasOne(ii => ii.Product)
                .WithMany()
                .HasForeignKey(ii => ii.ProductID)
                .OnDelete(DeleteBehavior.Restrict);

            // Employee & Payroll precisions
            modelBuilder.Entity<Employee>().Property(e => e.BasicSalary).HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>().Property(p => p.Bonus).HasPrecision(18, 2);
            modelBuilder.Entity<Payroll>().Property(p => p.Deductions).HasPrecision(18, 2);
            modelBuilder.Entity<Payroll>().Property(p => p.NetSalary).HasPrecision(18, 2);
        }
    }
}
