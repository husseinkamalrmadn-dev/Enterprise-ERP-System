using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseERP.API.Migrations
{
    /// <inheritdoc />
    public partial class Phase2InventoryPricingMatrix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BranchID",
                table: "Warehouses",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BranchID",
                table: "SalesOrders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BranchID",
                table: "PurchaseOrders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WarehouseID",
                table: "PurchaseOrders",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductPrices",
                columns: table => new
                {
                    ProductPriceID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductID = table.Column<int>(type: "int", nullable: false),
                    CustomerID = table.Column<int>(type: "int", nullable: true),
                    BranchID = table.Column<int>(type: "int", nullable: true),
                    PriceTier = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductPrices", x => x.ProductPriceID);
                    table.ForeignKey(
                        name: "FK_ProductPrices_Branches_BranchID",
                        column: x => x.BranchID,
                        principalTable: "Branches",
                        principalColumn: "BranchID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductPrices_Customers_CustomerID",
                        column: x => x.CustomerID,
                        principalTable: "Customers",
                        principalColumn: "CustomerID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductPrices_Products_ProductID",
                        column: x => x.ProductID,
                        principalTable: "Products",
                        principalColumn: "ProductID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StockMovements",
                columns: table => new
                {
                    StockMovementID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductID = table.Column<int>(type: "int", nullable: false),
                    MovementType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SourceWarehouseID = table.Column<int>(type: "int", nullable: true),
                    DestinationWarehouseID = table.Column<int>(type: "int", nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockMovements", x => x.StockMovementID);
                    table.ForeignKey(
                        name: "FK_StockMovements_Products_ProductID",
                        column: x => x.ProductID,
                        principalTable: "Products",
                        principalColumn: "ProductID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockMovements_Warehouses_DestinationWarehouseID",
                        column: x => x.DestinationWarehouseID,
                        principalTable: "Warehouses",
                        principalColumn: "WarehouseID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockMovements_Warehouses_SourceWarehouseID",
                        column: x => x.SourceWarehouseID,
                        principalTable: "Warehouses",
                        principalColumn: "WarehouseID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_BranchID",
                table: "Warehouses",
                column: "BranchID");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_BranchID",
                table: "SalesOrders",
                column: "BranchID");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_BranchID",
                table: "PurchaseOrders",
                column: "BranchID");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_WarehouseID",
                table: "PurchaseOrders",
                column: "WarehouseID");

            migrationBuilder.CreateIndex(
                name: "IX_ProductStock_ProductID_WarehouseID",
                table: "ProductStock",
                columns: new[] { "ProductID", "WarehouseID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_BranchID",
                table: "ProductPrices",
                column: "BranchID");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_CustomerID",
                table: "ProductPrices",
                column: "CustomerID");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_ProductID_BranchID_PriceTier",
                table: "ProductPrices",
                columns: new[] { "ProductID", "BranchID", "PriceTier" },
                unique: true,
                filter: "[CustomerID] IS NULL AND [BranchID] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_ProductID_CustomerID_BranchID_PriceTier",
                table: "ProductPrices",
                columns: new[] { "ProductID", "CustomerID", "BranchID", "PriceTier" },
                unique: true,
                filter: "[CustomerID] IS NOT NULL AND [BranchID] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_ProductID_CustomerID_PriceTier",
                table: "ProductPrices",
                columns: new[] { "ProductID", "CustomerID", "PriceTier" },
                unique: true,
                filter: "[CustomerID] IS NOT NULL AND [BranchID] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_ProductID_PriceTier",
                table: "ProductPrices",
                columns: new[] { "ProductID", "PriceTier" },
                unique: true,
                filter: "[CustomerID] IS NULL AND [BranchID] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_CreatedAt",
                table: "StockMovements",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_DestinationWarehouseID",
                table: "StockMovements",
                column: "DestinationWarehouseID");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductID",
                table: "StockMovements",
                column: "ProductID");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SourceWarehouseID",
                table: "StockMovements",
                column: "SourceWarehouseID");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_Branches_BranchID",
                table: "PurchaseOrders",
                column: "BranchID",
                principalTable: "Branches",
                principalColumn: "BranchID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_Warehouses_WarehouseID",
                table: "PurchaseOrders",
                column: "WarehouseID",
                principalTable: "Warehouses",
                principalColumn: "WarehouseID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Branches_BranchID",
                table: "SalesOrders",
                column: "BranchID",
                principalTable: "Branches",
                principalColumn: "BranchID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Warehouses_Branches_BranchID",
                table: "Warehouses",
                column: "BranchID",
                principalTable: "Branches",
                principalColumn: "BranchID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_Branches_BranchID",
                table: "PurchaseOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_Warehouses_WarehouseID",
                table: "PurchaseOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Branches_BranchID",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_Warehouses_Branches_BranchID",
                table: "Warehouses");

            migrationBuilder.DropTable(
                name: "ProductPrices");

            migrationBuilder.DropTable(
                name: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_Warehouses_BranchID",
                table: "Warehouses");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_BranchID",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_BranchID",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_WarehouseID",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_ProductStock_ProductID_WarehouseID",
                table: "ProductStock");

            migrationBuilder.DropColumn(
                name: "BranchID",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "BranchID",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "BranchID",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "WarehouseID",
                table: "PurchaseOrders");
        }
    }
}
