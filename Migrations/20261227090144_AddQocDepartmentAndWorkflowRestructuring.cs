using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddQocDepartmentAndWorkflowRestructuring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "QocBatchId",
                table: "WarehouseBatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QocInspectionStatus",
                table: "WarehouseBatches",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QocShipmentId",
                table: "WarehouseBatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierCode",
                table: "WarehouseBatches",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QocShipmentId",
                table: "StorageOperations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QocShipmentNumber",
                table: "StorageOperations",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierCode",
                table: "StorageOperations",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QocBatchId",
                table: "StorageOperationItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QocShipmentId",
                table: "StorageOperationItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnalysisResultsJson",
                table: "LaboratoryFinalConformityCertificates",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChemicalAnalysisResultsJson",
                table: "LaboratoryFinalConformityCertificates",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ComplyStatus",
                table: "LaboratoryFinalConformityCertificates",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LabManagerDate",
                table: "LaboratoryFinalConformityCertificates",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LabManagerName",
                table: "LaboratoryFinalConformityCertificates",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LabManagerSignature",
                table: "LaboratoryFinalConformityCertificates",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuantityConfirmationFileName",
                table: "LaboratoryFinalConformityCertificates",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "QuantityConfirmationFileSize",
                table: "LaboratoryFinalConformityCertificates",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "QuantityConfirmationFileType",
                table: "LaboratoryFinalConformityCertificates",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuantityConfirmationPath",
                table: "LaboratoryFinalConformityCertificates",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReportIssueDate",
                table: "LaboratoryFinalConformityCertificates",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SampleReceivedDate",
                table: "LaboratoryFinalConformityCertificates",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TestedMaterialWeight",
                table: "LaboratoryFinalConformityCertificates",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QocSuppliers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    LinkedSupplierId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QocSuppliers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QocSuppliers_Suppliers_LinkedSupplierId",
                        column: x => x.LinkedSupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "QocShipments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ShipmentNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    QocSupplierId = table.Column<int>(type: "int", nullable: false),
                    SupplierCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SupplierName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    RegistrationDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    InspectionStatus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: "AWAITING_INSPECTION"),
                    WarehouseImportStatus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: "AWAITING_QOC_INSPECTION"),
                    TotalBatchesCount = table.Column<int>(type: "int", nullable: false),
                    AcceptedBatchesCount = table.Column<int>(type: "int", nullable: false),
                    RejectedBatchesCount = table.Column<int>(type: "int", nullable: false),
                    PendingBatchesCount = table.Column<int>(type: "int", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CompletedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QocShipments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QocShipments_QocSuppliers_QocSupplierId",
                        column: x => x.QocSupplierId,
                        principalTable: "QocSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QocBatches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QocShipmentId = table.Column<int>(type: "int", nullable: false),
                    QocSupplierId = table.Column<int>(type: "int", nullable: false),
                    SupplierCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SupplierName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BatchSequenceInput = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RawMaterialId = table.Column<int>(type: "int", nullable: true),
                    MaterialName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    MaterialClassification = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    InspectionStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "PENDING"),
                    IsImportedToWarehouse = table.Column<bool>(type: "bit", nullable: false),
                    ImportedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WarehouseBatchId = table.Column<int>(type: "int", nullable: true),
                    StorageOperationId = table.Column<int>(type: "int", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QocBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QocBatches_QocShipments_QocShipmentId",
                        column: x => x.QocShipmentId,
                        principalTable: "QocShipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QocBatches_QocSuppliers_QocSupplierId",
                        column: x => x.QocSupplierId,
                        principalTable: "QocSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QocBatches_RawMaterials_RawMaterialId",
                        column: x => x.RawMaterialId,
                        principalTable: "RawMaterials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_QocBatches_StorageOperations_StorageOperationId",
                        column: x => x.StorageOperationId,
                        principalTable: "StorageOperations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_QocBatches_WarehouseBatches_WarehouseBatchId",
                        column: x => x.WarehouseBatchId,
                        principalTable: "WarehouseBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "QocBatchTestResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QocBatchId = table.Column<int>(type: "int", nullable: false),
                    QocShipmentId = table.Column<int>(type: "int", nullable: false),
                    TestType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    TestNameAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Result = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "PENDING"),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TestedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    TestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TestedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QocBatchTestResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QocBatchTestResults_QocBatches_QocBatchId",
                        column: x => x.QocBatchId,
                        principalTable: "QocBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QocBatchTestResults_QocShipments_QocShipmentId",
                        column: x => x.QocShipmentId,
                        principalTable: "QocShipments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseBatches_QocBatchId",
                table: "WarehouseBatches",
                column: "QocBatchId",
                unique: true,
                filter: "[QocBatchId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseBatches_QocShipmentId",
                table: "WarehouseBatches",
                column: "QocShipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_StorageOperations_QocShipmentId",
                table: "StorageOperations",
                column: "QocShipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_StorageOperationItems_QocBatchId",
                table: "StorageOperationItems",
                column: "QocBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_BatchNumber",
                table: "QocBatches",
                column: "BatchNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_InspectionStatus",
                table: "QocBatches",
                column: "InspectionStatus");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_IsImportedToWarehouse",
                table: "QocBatches",
                column: "IsImportedToWarehouse");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_QocShipmentId",
                table: "QocBatches",
                column: "QocShipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_QocSupplierId",
                table: "QocBatches",
                column: "QocSupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_RawMaterialId",
                table: "QocBatches",
                column: "RawMaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_StorageOperationId",
                table: "QocBatches",
                column: "StorageOperationId");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_WarehouseBatchId",
                table: "QocBatches",
                column: "WarehouseBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatchTestResults_QocBatchId_TestType",
                table: "QocBatchTestResults",
                columns: new[] { "QocBatchId", "TestType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QocBatchTestResults_QocShipmentId",
                table: "QocBatchTestResults",
                column: "QocShipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatchTestResults_Result",
                table: "QocBatchTestResults",
                column: "Result");

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_InspectionStatus",
                table: "QocShipments",
                column: "InspectionStatus");

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_QocSupplierId",
                table: "QocShipments",
                column: "QocSupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_RegistrationDate",
                table: "QocShipments",
                column: "RegistrationDate");

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_ShipmentNumber",
                table: "QocShipments",
                column: "ShipmentNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QocShipments_WarehouseImportStatus",
                table: "QocShipments",
                column: "WarehouseImportStatus");

            migrationBuilder.CreateIndex(
                name: "IX_QocSuppliers_Code",
                table: "QocSuppliers",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QocSuppliers_LinkedSupplierId",
                table: "QocSuppliers",
                column: "LinkedSupplierId");

            migrationBuilder.AddForeignKey(
                name: "FK_StorageOperations_QocShipments_QocShipmentId",
                table: "StorageOperations",
                column: "QocShipmentId",
                principalTable: "QocShipments",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_WarehouseBatches_QocBatches_QocBatchId",
                table: "WarehouseBatches",
                column: "QocBatchId",
                principalTable: "QocBatches",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_WarehouseBatches_QocShipments_QocShipmentId",
                table: "WarehouseBatches",
                column: "QocShipmentId",
                principalTable: "QocShipments",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StorageOperations_QocShipments_QocShipmentId",
                table: "StorageOperations");

            migrationBuilder.DropForeignKey(
                name: "FK_WarehouseBatches_QocBatches_QocBatchId",
                table: "WarehouseBatches");

            migrationBuilder.DropForeignKey(
                name: "FK_WarehouseBatches_QocShipments_QocShipmentId",
                table: "WarehouseBatches");

            migrationBuilder.DropTable(
                name: "QocBatchTestResults");

            migrationBuilder.DropTable(
                name: "QocBatches");

            migrationBuilder.DropTable(
                name: "QocShipments");

            migrationBuilder.DropTable(
                name: "QocSuppliers");

            migrationBuilder.DropIndex(
                name: "IX_WarehouseBatches_QocBatchId",
                table: "WarehouseBatches");

            migrationBuilder.DropIndex(
                name: "IX_WarehouseBatches_QocShipmentId",
                table: "WarehouseBatches");

            migrationBuilder.DropIndex(
                name: "IX_StorageOperations_QocShipmentId",
                table: "StorageOperations");

            migrationBuilder.DropIndex(
                name: "IX_StorageOperationItems_QocBatchId",
                table: "StorageOperationItems");

            migrationBuilder.DropColumn(
                name: "QocBatchId",
                table: "WarehouseBatches");

            migrationBuilder.DropColumn(
                name: "QocInspectionStatus",
                table: "WarehouseBatches");

            migrationBuilder.DropColumn(
                name: "QocShipmentId",
                table: "WarehouseBatches");

            migrationBuilder.DropColumn(
                name: "SupplierCode",
                table: "WarehouseBatches");

            migrationBuilder.DropColumn(
                name: "QocShipmentId",
                table: "StorageOperations");

            migrationBuilder.DropColumn(
                name: "QocShipmentNumber",
                table: "StorageOperations");

            migrationBuilder.DropColumn(
                name: "SupplierCode",
                table: "StorageOperations");

            migrationBuilder.DropColumn(
                name: "QocBatchId",
                table: "StorageOperationItems");

            migrationBuilder.DropColumn(
                name: "QocShipmentId",
                table: "StorageOperationItems");

            migrationBuilder.DropColumn(
                name: "AnalysisResultsJson",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "ChemicalAnalysisResultsJson",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "ComplyStatus",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "LabManagerDate",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "LabManagerName",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "LabManagerSignature",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "QuantityConfirmationFileName",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "QuantityConfirmationFileSize",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "QuantityConfirmationFileType",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "QuantityConfirmationPath",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "ReportIssueDate",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "SampleReceivedDate",
                table: "LaboratoryFinalConformityCertificates");

            migrationBuilder.DropColumn(
                name: "TestedMaterialWeight",
                table: "LaboratoryFinalConformityCertificates");
        }
    }
}
