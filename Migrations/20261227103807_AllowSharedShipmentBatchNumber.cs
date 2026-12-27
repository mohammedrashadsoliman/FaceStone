using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AllowSharedShipmentBatchNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WarehouseBatches_BatchNumber",
                table: "WarehouseBatches");

            migrationBuilder.DropIndex(
                name: "IX_QocBatches_BatchNumber",
                table: "QocBatches");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseBatches_BatchNumber",
                table: "WarehouseBatches",
                column: "BatchNumber",
                unique: true,
                filter: "[QocBatchId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_BatchNumber",
                table: "QocBatches",
                column: "BatchNumber");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WarehouseBatches_BatchNumber",
                table: "WarehouseBatches");

            migrationBuilder.DropIndex(
                name: "IX_QocBatches_BatchNumber",
                table: "QocBatches");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseBatches_BatchNumber",
                table: "WarehouseBatches",
                column: "BatchNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QocBatches_BatchNumber",
                table: "QocBatches",
                column: "BatchNumber",
                unique: true);
        }
    }
}
