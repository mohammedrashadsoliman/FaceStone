using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCoordinatorHubTaskSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CoordinatorEntities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TitleOrRole = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LinkedUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupplierId = table.Column<int>(type: "int", nullable: true),
                    QocSupplierId = table.Column<int>(type: "int", nullable: true),
                    SupplierCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsSystemSeeded = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoordinatorEntities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoordinatorEntities_QocSuppliers_QocSupplierId",
                        column: x => x.QocSupplierId,
                        principalTable: "QocSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_CoordinatorEntities_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "CoordinatorTaskFolders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FolderNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "CEO"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoordinatorTaskFolders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CoordinatorTasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TaskNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: true),
                    FolderId = table.Column<int>(type: "int", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "SUSPENDED"),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoordinatorTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoordinatorTasks_CoordinatorEntities_EntityId",
                        column: x => x.EntityId,
                        principalTable: "CoordinatorEntities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CoordinatorTasks_CoordinatorTaskFolders_FolderId",
                        column: x => x.FolderId,
                        principalTable: "CoordinatorTaskFolders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CoordinatorTaskFollowUps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TaskId = table.Column<int>(type: "int", nullable: false),
                    UpdateType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "FOLLOW_UP_NOTE"),
                    PreviousStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    NewStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoordinatorTaskFollowUps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoordinatorTaskFollowUps_CoordinatorTasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "CoordinatorTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorEntities_Category_IsActive",
                table: "CoordinatorEntities",
                columns: new[] { "Category", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorEntities_Category_NameAr",
                table: "CoordinatorEntities",
                columns: new[] { "Category", "NameAr" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorEntities_QocSupplierId",
                table: "CoordinatorEntities",
                column: "QocSupplierId",
                unique: true,
                filter: "[QocSupplierId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorEntities_SupplierId",
                table: "CoordinatorEntities",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTaskFolders_Category",
                table: "CoordinatorTaskFolders",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTaskFolders_CreatedAt",
                table: "CoordinatorTaskFolders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTaskFolders_FolderNumber",
                table: "CoordinatorTaskFolders",
                column: "FolderNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTaskFollowUps_TaskId_CreatedAt",
                table: "CoordinatorTaskFollowUps",
                columns: new[] { "TaskId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTasks_Category_EntityId",
                table: "CoordinatorTasks",
                columns: new[] { "Category", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTasks_CreatedAt",
                table: "CoordinatorTasks",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTasks_EntityId",
                table: "CoordinatorTasks",
                column: "EntityId");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTasks_FolderId",
                table: "CoordinatorTasks",
                column: "FolderId");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTasks_Status",
                table: "CoordinatorTasks",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTasks_TaskNumber",
                table: "CoordinatorTasks",
                column: "TaskNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CoordinatorTaskFollowUps");

            migrationBuilder.DropTable(
                name: "CoordinatorTasks");

            migrationBuilder.DropTable(
                name: "CoordinatorEntities");

            migrationBuilder.DropTable(
                name: "CoordinatorTaskFolders");
        }
    }
}
