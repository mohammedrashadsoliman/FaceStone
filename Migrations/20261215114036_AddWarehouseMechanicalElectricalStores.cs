using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehouseMechanicalElectricalStores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WarehouseStoreItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ImportKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ItemName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    NormalizedItemName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TotalQuantity = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IssuedQuantity = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: "قطعة"),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ClientRequestId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsInitialSeed = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseStoreItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WarehouseStoreAdjustmentRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreItemId = table.Column<int>(type: "int", nullable: false),
                    StoreType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ItemNameSnapshot = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    UnitSnapshot = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AdjustmentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    QuantityDelta = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PreviousTotalQuantity = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    NewTotalQuantity = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    AdjustmentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ResponsibleEmployeeUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResponsibleEmployeeName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ClientRequestId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RecordedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseStoreAdjustmentRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseStoreAdjustmentRecords_WarehouseStoreItems_StoreItemId",
                        column: x => x.StoreItemId,
                        principalTable: "WarehouseStoreItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WarehouseStoreIssueRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreItemId = table.Column<int>(type: "int", nullable: false),
                    StoreType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ItemNameSnapshot = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    UnitSnapshot = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    EmployeeUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    EmployeeUsername = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EmployeeDepartment = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    QuantityIssued = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IssuedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ClientRequestId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IssuedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IssuedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseStoreIssueRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseStoreIssueRecords_WarehouseStoreItems_StoreItemId",
                        column: x => x.StoreItemId,
                        principalTable: "WarehouseStoreItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreAdjustmentRecords_ClientRequestId",
                table: "WarehouseStoreAdjustmentRecords",
                column: "ClientRequestId",
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreAdjustmentRecords_StoreItemId",
                table: "WarehouseStoreAdjustmentRecords",
                column: "StoreItemId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreAdjustmentRecords_StoreType_AdjustmentAt",
                table: "WarehouseStoreAdjustmentRecords",
                columns: new[] { "StoreType", "AdjustmentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreIssueRecords_ClientRequestId",
                table: "WarehouseStoreIssueRecords",
                column: "ClientRequestId",
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreIssueRecords_EmployeeUserId",
                table: "WarehouseStoreIssueRecords",
                column: "EmployeeUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreIssueRecords_StoreItemId",
                table: "WarehouseStoreIssueRecords",
                column: "StoreItemId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreIssueRecords_StoreType_IssuedAt",
                table: "WarehouseStoreIssueRecords",
                columns: new[] { "StoreType", "IssuedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreItems_ClientRequestId",
                table: "WarehouseStoreItems",
                column: "ClientRequestId",
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreItems_StoreType",
                table: "WarehouseStoreItems",
                column: "StoreType");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreItems_StoreType_ImportKey",
                table: "WarehouseStoreItems",
                columns: new[] { "StoreType", "ImportKey" },
                unique: true,
                filter: "[ImportKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreItems_StoreType_NormalizedItemName",
                table: "WarehouseStoreItems",
                columns: new[] { "StoreType", "NormalizedItemName" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WarehouseStoreAdjustmentRecords");

            migrationBuilder.DropTable(
                name: "WarehouseStoreIssueRecords");

            migrationBuilder.DropTable(
                name: "WarehouseStoreItems");
        }
    }
}
