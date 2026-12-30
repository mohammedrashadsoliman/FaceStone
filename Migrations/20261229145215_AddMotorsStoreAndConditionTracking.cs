using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddMotorsStoreAndConditionTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConditionDetails",
                table: "WarehouseStoreItems",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConditionStatus",
                table: "WarehouseStoreItems",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "WORKING");

            migrationBuilder.AddColumn<DateTime>(
                name: "ConditionUpdatedAt",
                table: "WarehouseStoreItems",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConditionUpdatedBy",
                table: "WarehouseStoreItems",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WarehouseStoreConditionHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreItemId = table.Column<int>(type: "int", nullable: false),
                    StoreType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ItemNameSnapshot = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    PreviousCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NewCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ConditionDetails = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ClientRequestId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ChangedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseStoreConditionHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseStoreConditionHistory_WarehouseStoreItems_StoreItemId",
                        column: x => x.StoreItemId,
                        principalTable: "WarehouseStoreItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreConditionHistory_ClientRequestId",
                table: "WarehouseStoreConditionHistory",
                column: "ClientRequestId",
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreConditionHistory_StoreItemId",
                table: "WarehouseStoreConditionHistory",
                column: "StoreItemId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseStoreConditionHistory_StoreType_ChangedAt",
                table: "WarehouseStoreConditionHistory",
                columns: new[] { "StoreType", "ChangedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WarehouseStoreConditionHistory");

            migrationBuilder.DropColumn(
                name: "ConditionDetails",
                table: "WarehouseStoreItems");

            migrationBuilder.DropColumn(
                name: "ConditionStatus",
                table: "WarehouseStoreItems");

            migrationBuilder.DropColumn(
                name: "ConditionUpdatedAt",
                table: "WarehouseStoreItems");

            migrationBuilder.DropColumn(
                name: "ConditionUpdatedBy",
                table: "WarehouseStoreItems");
        }
    }
}
