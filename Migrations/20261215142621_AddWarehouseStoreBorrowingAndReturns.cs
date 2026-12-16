using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehouseStoreBorrowingAndReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BorrowedQuantity",
                table: "WarehouseStoreItems",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "ActualReturnAt",
                table: "WarehouseStoreIssueRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpectedReturnDate",
                table: "WarehouseStoreIssueRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IssueType",
                table: "WarehouseStoreIssueRecords",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "PERMANENT");

            migrationBuilder.AddColumn<string>(
                name: "ReturnNotes",
                table: "WarehouseStoreIssueRecords",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ReturnedQuantity",
                table: "WarehouseStoreIssueRecords",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "WarehouseStoreIssueRecords",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "PERMANENTLY_ISSUED");

            migrationBuilder.CreateTable(
                name: "WarehouseStoreReturnRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IssueRecordId = table.Column<int>(type: "int", nullable: false),
                    StoreItemId = table.Column<int>(type: "int", nullable: false),
                    StoreType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ReturnedQuantity = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ReturnedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ClientRequestId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RecordedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseStoreReturnRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseStoreReturnRecords_WarehouseStoreIssueRecords_IssueRecordId",
                        column: x => x.IssueRecordId,
                        principalTable: "WarehouseStoreIssueRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WarehouseStoreReturnRecords_WarehouseStoreItems_StoreItemId",
                        column: x => x.StoreItemId,
                        principalTable: "WarehouseStoreItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreReturnRecords_ClientRequestId",
                table: "WarehouseStoreReturnRecords",
                column: "ClientRequestId",
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreReturnRecords_IssueRecordId_ReturnedAt",
                table: "WarehouseStoreReturnRecords",
                columns: new[] { "IssueRecordId", "ReturnedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreReturnRecords_StoreItemId",
                table: "WarehouseStoreReturnRecords",
                column: "StoreItemId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreReturnRecords_StoreType",
                table: "WarehouseStoreReturnRecords",
                column: "StoreType");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WarehouseStoreReturnRecords");

            migrationBuilder.DropColumn(
                name: "BorrowedQuantity",
                table: "WarehouseStoreItems");

            migrationBuilder.DropColumn(
                name: "ActualReturnAt",
                table: "WarehouseStoreIssueRecords");

            migrationBuilder.DropColumn(
                name: "ExpectedReturnDate",
                table: "WarehouseStoreIssueRecords");

            migrationBuilder.DropColumn(
                name: "IssueType",
                table: "WarehouseStoreIssueRecords");

            migrationBuilder.DropColumn(
                name: "ReturnNotes",
                table: "WarehouseStoreIssueRecords");

            migrationBuilder.DropColumn(
                name: "ReturnedQuantity",
                table: "WarehouseStoreIssueRecords");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "WarehouseStoreIssueRecords");
        }
    }
}
