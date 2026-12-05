using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseERP.API.Migrations
{
    /// <inheritdoc />
    public partial class Phase1AuthBranches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BranchID",
                table: "JournalEntries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "AppUsers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Branches",
                columns: table => new
                {
                    BranchID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Branches", x => x.BranchID);
                });

            // Seed the default branches before FK creation so legacy invoices that were
            // hardcoded to BranchID = 1 remain referentially valid.
            migrationBuilder.Sql(@"
SET IDENTITY_INSERT [Branches] ON;
INSERT INTO [Branches] ([BranchID], [Code], [NameAr], [NameEn], [Address], [Phone], [IsActive], [CreatedAt]) VALUES
(1, N'BR-001', N'الفرع الرئيسي - مدينة الكويت', N'Head Office - Kuwait City', N'مدينة الكويت، دولة الكويت', N'+965 2200 1234', 1, SYSUTCDATETIME()),
(2, N'BR-002', N'فرع الأحمدي', N'Al Ahmadi Branch', N'الأحمدي، دولة الكويت', N'+965 2200 5678', 1, SYSUTCDATETIME()),
(3, N'BR-003', N'فرع حولي', N'Hawalli Branch', N'حولي، دولة الكويت', N'+965 2200 9012', 1, SYSUTCDATETIME());
SET IDENTITY_INSERT [Branches] OFF;

UPDATE [Invoices] SET [BranchID] = 1 WHERE [BranchID] IS NULL OR [BranchID] NOT IN (SELECT [BranchID] FROM [Branches]);
UPDATE [JournalEntries] SET [BranchID] = 1 WHERE [BranchID] IS NULL;
");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_BranchID",
                table: "JournalEntries",
                column: "BranchID");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BranchID",
                table: "Invoices",
                column: "BranchID");

            migrationBuilder.CreateIndex(
                name: "IX_AppUsers_Email",
                table: "AppUsers",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_Code",
                table: "Branches",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Branches_BranchID",
                table: "Invoices",
                column: "BranchID",
                principalTable: "Branches",
                principalColumn: "BranchID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntries_Branches_BranchID",
                table: "JournalEntries",
                column: "BranchID",
                principalTable: "Branches",
                principalColumn: "BranchID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Branches_BranchID",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntries_Branches_BranchID",
                table: "JournalEntries");

            migrationBuilder.DropTable(
                name: "Branches");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntries_BranchID",
                table: "JournalEntries");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_BranchID",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_AppUsers_Email",
                table: "AppUsers");

            migrationBuilder.DropColumn(
                name: "BranchID",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "AppUsers");
        }
    }
}
