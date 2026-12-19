using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehouseStoreEmployeesDirectory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StoreEmployeeId",
                table: "WarehouseStoreIssueRecords",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WarehouseStoreEmployees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    NormalizedFullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    LinkedUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Department = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseStoreEmployees", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreIssueRecords_StoreEmployeeId",
                table: "WarehouseStoreIssueRecords",
                column: "StoreEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreEmployees_DisplayOrder",
                table: "WarehouseStoreEmployees",
                column: "DisplayOrder");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreEmployees_LinkedUserId",
                table: "WarehouseStoreEmployees",
                column: "LinkedUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreEmployees_NormalizedFullName",
                table: "WarehouseStoreEmployees",
                column: "NormalizedFullName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_WarehouseStoreIssueRecords_WarehouseStoreEmployees_StoreEmployeeId",
                table: "WarehouseStoreIssueRecords",
                column: "StoreEmployeeId",
                principalTable: "WarehouseStoreEmployees",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WarehouseStoreIssueRecords_WarehouseStoreEmployees_StoreEmployeeId",
                table: "WarehouseStoreIssueRecords");

            migrationBuilder.DropTable(
                name: "WarehouseStoreEmployees");

            migrationBuilder.DropIndex(
                name: "IX_WarehouseStoreIssueRecords_StoreEmployeeId",
                table: "WarehouseStoreIssueRecords");

            migrationBuilder.DropColumn(
                name: "StoreEmployeeId",
                table: "WarehouseStoreIssueRecords");
        }
    }
}
