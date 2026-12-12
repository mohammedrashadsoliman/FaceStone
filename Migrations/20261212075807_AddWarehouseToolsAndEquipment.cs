using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehouseToolsAndEquipment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WarehouseEquipment",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EquipmentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Available"),
                    CurrentHolderUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrentHolderName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    LentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActiveLendingRecordId = table.Column<int>(type: "int", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseEquipment", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WarehouseEquipmentLendingRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EquipmentId = table.Column<int>(type: "int", nullable: false),
                    EmployeeUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    EmployeeUsername = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EmployeeDepartment = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LendingNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LentBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsReturned = table.Column<bool>(type: "bit", nullable: false),
                    ReturnedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReturnNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReturnedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseEquipmentLendingRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseEquipmentLendingRecords_WarehouseEquipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "WarehouseEquipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseEquipment_EquipmentName",
                table: "WarehouseEquipment",
                column: "EquipmentName");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseEquipment_Status",
                table: "WarehouseEquipment",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseEquipmentLendingRecords_EmployeeUserId",
                table: "WarehouseEquipmentLendingRecords",
                column: "EmployeeUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseEquipmentLendingRecords_EquipmentId",
                table: "WarehouseEquipmentLendingRecords",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseEquipmentLendingRecords_IsReturned",
                table: "WarehouseEquipmentLendingRecords",
                column: "IsReturned");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseEquipmentLendingRecords_LentAt",
                table: "WarehouseEquipmentLendingRecords",
                column: "LentAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WarehouseEquipmentLendingRecords");

            migrationBuilder.DropTable(
                name: "WarehouseEquipment");
        }
    }
}
