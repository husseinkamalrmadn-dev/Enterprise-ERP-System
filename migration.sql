IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016145608_InitialCreate_V2'
)
BEGIN
    CREATE TABLE [Customers] (
        [CustomerID] int NOT NULL IDENTITY,
        [CustomerName] nvarchar(max) NOT NULL,
        [TaxNumber] nvarchar(max) NULL,
        [Phone] nvarchar(max) NULL,
        [Email] nvarchar(max) NULL,
        [CreditLimit] decimal(18,2) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([CustomerID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016145608_InitialCreate_V2'
)
BEGIN
    CREATE TABLE [Products] (
        [ProductID] int NOT NULL IDENTITY,
        [SKU] nvarchar(max) NOT NULL,
        [ProductName] nvarchar(max) NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [CostPrice] decimal(18,2) NOT NULL,
        [ReorderLevel] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([ProductID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016145608_InitialCreate_V2'
)
BEGIN
    CREATE TABLE [ProductStock] (
        [StockID] int NOT NULL IDENTITY,
        [ProductID] int NOT NULL,
        [WarehouseID] int NOT NULL,
        [QuantityOnHand] decimal(18,2) NOT NULL,
        [QuantityReserved] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_ProductStock] PRIMARY KEY ([StockID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016145608_InitialCreate_V2'
)
BEGIN
    CREATE TABLE [SalesOrderItems] (
        [OrderItemID] int NOT NULL IDENTITY,
        [OrderID] int NOT NULL,
        [ProductID] int NOT NULL,
        [Quantity] decimal(18,2) NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [Discount] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_SalesOrderItems] PRIMARY KEY ([OrderItemID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016145608_InitialCreate_V2'
)
BEGIN
    CREATE TABLE [SalesOrders] (
        [OrderID] int NOT NULL IDENTITY,
        [OrderNumber] nvarchar(max) NOT NULL,
        [CustomerID] int NOT NULL,
        [OrderDate] datetime2 NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [TotalAmount] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_SalesOrders] PRIMARY KEY ([OrderID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016145608_InitialCreate_V2'
)
BEGIN
    CREATE TABLE [Warehouses] (
        [WarehouseID] int NOT NULL IDENTITY,
        [WarehouseName] nvarchar(max) NOT NULL,
        [Location] nvarchar(max) NULL,
        CONSTRAINT [PK_Warehouses] PRIMARY KEY ([WarehouseID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016145608_InitialCreate_V2'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261016145608_InitialCreate_V2', N'10.0.13');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016152635_AddDecimalPrecision'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261016152635_AddDecimalPrecision', N'10.0.13');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261019204949_AddStockQuantityToProduct'
)
BEGIN
    ALTER TABLE [Products] ADD [StockQuantity] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261019204949_AddStockQuantityToProduct'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261019204949_AddStockQuantityToProduct', N'10.0.13');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [LogID] int NOT NULL IDENTITY,
        [Action] nvarchar(max) NOT NULL,
        [EntityName] nvarchar(max) NOT NULL,
        [EntityID] nvarchar(max) NOT NULL,
        [Timestamp] datetime2 NOT NULL,
        [PerformedBy] nvarchar(max) NOT NULL,
        [Details] nvarchar(max) NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([LogID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    CREATE TABLE [Employees] (
        [EmployeeID] int NOT NULL IDENTITY,
        [FullName] nvarchar(max) NOT NULL,
        [JobTitle] nvarchar(max) NOT NULL,
        [Department] nvarchar(max) NOT NULL,
        [BasicSalary] decimal(18,2) NOT NULL,
        [HireDate] datetime2 NOT NULL,
        [Phone] nvarchar(max) NULL,
        [Email] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Employees] PRIMARY KEY ([EmployeeID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    CREATE TABLE [JournalEntries] (
        [EntryID] int NOT NULL IDENTITY,
        [TransactionDate] datetime2 NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Type] nvarchar(max) NOT NULL,
        [ReferenceNumber] nvarchar(max) NULL,
        [CreatedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_JournalEntries] PRIMARY KEY ([EntryID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    CREATE TABLE [Payroll] (
        [PayrollID] int NOT NULL IDENTITY,
        [EmployeeID] int NOT NULL,
        [PaymentDate] datetime2 NOT NULL,
        [Bonus] decimal(18,2) NOT NULL,
        [Deductions] decimal(18,2) NOT NULL,
        [NetSalary] decimal(18,2) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Notes] nvarchar(max) NULL,
        CONSTRAINT [PK_Payroll] PRIMARY KEY ([PayrollID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    CREATE TABLE [PurchaseOrderItems] (
        [PurchaseOrderItemID] int NOT NULL IDENTITY,
        [PurchaseOrderID] int NOT NULL,
        [ProductID] int NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_PurchaseOrderItems] PRIMARY KEY ([PurchaseOrderItemID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    CREATE TABLE [PurchaseOrders] (
        [PurchaseOrderID] int NOT NULL IDENTITY,
        [OrderNumber] nvarchar(max) NOT NULL,
        [SupplierID] int NOT NULL,
        [OrderDate] datetime2 NOT NULL,
        [TotalAmount] decimal(18,2) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [ProductID] int NULL,
        [Quantity] int NULL,
        [UnitPrice] decimal(18,2) NULL,
        [Notes] nvarchar(max) NULL,
        CONSTRAINT [PK_PurchaseOrders] PRIMARY KEY ([PurchaseOrderID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    CREATE TABLE [Suppliers] (
        [SupplierID] int NOT NULL IDENTITY,
        [SupplierName] nvarchar(max) NOT NULL,
        [ContactPerson] nvarchar(max) NULL,
        [Phone] nvarchar(max) NULL,
        [Email] nvarchar(max) NULL,
        [Address] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Suppliers] PRIMARY KEY ([SupplierID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    CREATE TABLE [SystemSettings] (
        [SettingID] int NOT NULL IDENTITY,
        [CompanyName] nvarchar(max) NOT NULL,
        [CompanyLogoUrl] nvarchar(max) NULL,
        [TaxNumber] nvarchar(max) NULL,
        [CurrencySymbol] nvarchar(max) NULL,
        [Phone] nvarchar(max) NULL,
        [Email] nvarchar(max) NULL,
        [Address] nvarchar(max) NULL,
        [CommercialRegister] nvarchar(max) NULL,
        CONSTRAINT [PK_SystemSettings] PRIMARY KEY ([SettingID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020161815_AddEnterpriseModules'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020161815_AddEnterpriseModules', N'10.0.13');
END;

COMMIT;
GO

