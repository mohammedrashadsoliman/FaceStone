using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddQocMaterialAndSequenceTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "QocShipmentReference",
                table: "WarehouseBatches",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierShipmentSequence",
                table: "WarehouseBatches",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QocShipmentReference",
                table: "StorageOperations",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierShipmentSequence",
                table: "StorageOperations",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaterialClassification",
                table: "QocShipments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaterialName",
                table: "QocShipments",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RawMaterialId",
                table: "QocShipments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShipmentReference",
                table: "QocShipments",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierShipmentSequence",
                table: "QocShipments",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SupplierShipmentSequenceNumber",
                table: "QocShipments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QocSequences",
                columns: table => new
                {
                    SequenceName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NextValue = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QocSequences", x => x.SequenceName);
                });

            migrationBuilder.CreateTable(
                name: "QocSupplierSequences",
                columns: table => new
                {
                    QocSupplierId = table.Column<int>(type: "int", nullable: false),
                    NextSequenceNumber = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QocSupplierSequences", x => x.QocSupplierId);
                    table.ForeignKey(
                        name: "FK_QocSupplierSequences_QocSuppliers_QocSupplierId",
                        column: x => x.QocSupplierId,
                        principalTable: "QocSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StorageOperations_QocShipmentReference",
                table: "StorageOperations",
                column: "QocShipmentReference");

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_QocSupplierId_SupplierShipmentSequenceNumber",
                table: "QocShipments",
                columns: new[] { "QocSupplierId", "SupplierShipmentSequenceNumber" },
                unique: true,
                filter: "[SupplierShipmentSequenceNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_RawMaterialId",
                table: "QocShipments",
                column: "RawMaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_ShipmentReference",
                table: "QocShipments",
                column: "ShipmentReference",
                unique: true,
                filter: "[ShipmentReference] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_SupplierShipmentSequence",
                table: "QocShipments",
                column: "SupplierShipmentSequence",
                unique: true,
                filter: "[SupplierShipmentSequence] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_QocShipments_RawMaterials_RawMaterialId",
                table: "QocShipments",
                column: "RawMaterialId",
                principalTable: "RawMaterials",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QocShipments_RawMaterials_RawMaterialId",
                table: "QocShipments");

            migrationBuilder.DropTable(
                name: "QocSequences");

            migrationBuilder.DropTable(
                name: "QocSupplierSequences");

            migrationBuilder.DropIndex(
                name: "IX_StorageOperations_QocShipmentReference",
                table: "StorageOperations");

            migrationBuilder.DropIndex(
                name: "IX_QocShipments_QocSupplierId_SupplierShipmentSequenceNumber",
                table: "QocShipments");

            migrationBuilder.DropIndex(
                name: "IX_QocShipments_RawMaterialId",
                table: "QocShipments");

            migrationBuilder.DropIndex(
                name: "IX_QocShipments_ShipmentReference",
                table: "QocShipments");

            migrationBuilder.DropIndex(
                name: "IX_QocShipments_SupplierShipmentSequence",
                table: "QocShipments");

            migrationBuilder.DropColumn(
                name: "QocShipmentReference",
                table: "WarehouseBatches");

            migrationBuilder.DropColumn(
                name: "SupplierShipmentSequence",
                table: "WarehouseBatches");

            migrationBuilder.DropColumn(
                name: "QocShipmentReference",
                table: "StorageOperations");

            migrationBuilder.DropColumn(
                name: "SupplierShipmentSequence",
                table: "StorageOperations");

            migrationBuilder.DropColumn(
                name: "MaterialClassification",
                table: "QocShipments");

            migrationBuilder.DropColumn(
                name: "MaterialName",
                table: "QocShipments");

            migrationBuilder.DropColumn(
                name: "RawMaterialId",
                table: "QocShipments");

            migrationBuilder.DropColumn(
                name: "ShipmentReference",
                table: "QocShipments");

            migrationBuilder.DropColumn(
                name: "SupplierShipmentSequence",
                table: "QocShipments");

            migrationBuilder.DropColumn(
                name: "SupplierShipmentSequenceNumber",
                table: "QocShipments");
        }
    }
}
