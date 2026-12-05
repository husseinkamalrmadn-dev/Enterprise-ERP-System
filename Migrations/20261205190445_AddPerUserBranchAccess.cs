using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseERP.API.Migrations
{
    /// <inheritdoc />
    public partial class AddPerUserBranchAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppUserBranches",
                columns: table => new
                {
                    AppUserId = table.Column<int>(type: "int", nullable: false),
                    BranchID = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserBranches", x => new { x.AppUserId, x.BranchID });
                    table.ForeignKey(
                        name: "FK_AppUserBranches_AppUsers_AppUserId",
                        column: x => x.AppUserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AppUserBranches_Branches_BranchID",
                        column: x => x.BranchID,
                        principalTable: "Branches",
                        principalColumn: "BranchID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppUserBranches_BranchID",
                table: "AppUserBranches",
                column: "BranchID");

            migrationBuilder.Sql(@"
INSERT INTO [AppUserBranches] ([AppUserId], [BranchID])
SELECT [u].[Id], 1
FROM [AppUsers] AS [u]
WHERE [u].[Username] IN (N'accountant', N'sales', N'warehouse', N'user')
  AND EXISTS (SELECT 1 FROM [Branches] WHERE [BranchID] = 1 AND [IsActive] = 1);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppUserBranches");
        }
    }
}
