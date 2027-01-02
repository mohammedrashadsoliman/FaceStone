using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class UpgradeCoordinatorTaskTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ApproachingNotifiedAt",
                table: "CoordinatorTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeadlineAt",
                table: "CoordinatorTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeadlineDate",
                table: "CoordinatorTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeadlineTime",
                table: "CoordinatorTasks",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiredNotifiedAt",
                table: "CoordinatorTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastOverdueNotifyDate",
                table: "CoordinatorTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProgressPercent",
                table: "CoordinatorTasks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartDate",
                table: "CoordinatorTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PreviousProgressPercent",
                table: "CoordinatorTaskFollowUps",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProgressPercent",
                table: "CoordinatorTaskFollowUps",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CoordinatorTaskId",
                table: "CoordinationNotifications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NotificationType",
                table: "CoordinationNotifications",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CoordinatorTaskAttachments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TaskId = table.Column<int>(type: "int", nullable: false),
                    FollowUpId = table.Column<int>(type: "int", nullable: true),
                    AttachmentKind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "TASK_ATTACHMENT"),
                    OriginalFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    StoredFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    RelativePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    FileCategory = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FileExtension = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UploadedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UploadedByRole = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoordinatorTaskAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoordinatorTaskAttachments_CoordinatorTaskFollowUps_FollowUpId",
                        column: x => x.FollowUpId,
                        principalTable: "CoordinatorTaskFollowUps",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CoordinatorTaskAttachments_CoordinatorTasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "CoordinatorTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTasks_DeadlineAt",
                table: "CoordinatorTasks",
                column: "DeadlineAt");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinationNotifications_CoordinatorTaskId",
                table: "CoordinationNotifications",
                column: "CoordinatorTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTaskAttachments_FollowUpId",
                table: "CoordinatorTaskAttachments",
                column: "FollowUpId");

            migrationBuilder.CreateIndex(
                name: "IX_CoordinatorTaskAttachments_TaskId_AttachmentKind",
                table: "CoordinatorTaskAttachments",
                columns: new[] { "TaskId", "AttachmentKind" });

            // Backfill ProgressPercent safely for existing Coordinator tasks & follow-up entries
            migrationBuilder.Sql(@"
                UPDATE [CoordinatorTasks]
                SET [ProgressPercent] = CASE
                    WHEN [Status] = N'COMPLETED' THEN 100
                    WHEN [Status] = N'PROCESSING' THEN 40
                    ELSE 0
                END,
                [StartDate] = COALESCE([StartDate], CAST([CreatedAt] AS DATE));

                UPDATE [CoordinatorTaskFollowUps]
                SET [ProgressPercent] = CASE
                    WHEN [NewStatus] = N'COMPLETED' THEN 100
                    WHEN [NewStatus] = N'PROCESSING' THEN 40
                    ELSE 0
                END,
                [PreviousProgressPercent] = CASE
                    WHEN [PreviousStatus] = N'COMPLETED' THEN 100
                    WHEN [PreviousStatus] = N'PROCESSING' THEN 40
                    WHEN [PreviousStatus] = N'SUSPENDED' THEN 0
                    ELSE NULL
                END;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CoordinatorTaskAttachments");

            migrationBuilder.DropIndex(
                name: "IX_CoordinatorTasks_DeadlineAt",
                table: "CoordinatorTasks");

            migrationBuilder.DropIndex(
                name: "IX_CoordinationNotifications_CoordinatorTaskId",
                table: "CoordinationNotifications");

            migrationBuilder.DropColumn(
                name: "ApproachingNotifiedAt",
                table: "CoordinatorTasks");

            migrationBuilder.DropColumn(
                name: "DeadlineAt",
                table: "CoordinatorTasks");

            migrationBuilder.DropColumn(
                name: "DeadlineDate",
                table: "CoordinatorTasks");

            migrationBuilder.DropColumn(
                name: "DeadlineTime",
                table: "CoordinatorTasks");

            migrationBuilder.DropColumn(
                name: "ExpiredNotifiedAt",
                table: "CoordinatorTasks");

            migrationBuilder.DropColumn(
                name: "LastOverdueNotifyDate",
                table: "CoordinatorTasks");

            migrationBuilder.DropColumn(
                name: "ProgressPercent",
                table: "CoordinatorTasks");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "CoordinatorTasks");

            migrationBuilder.DropColumn(
                name: "PreviousProgressPercent",
                table: "CoordinatorTaskFollowUps");

            migrationBuilder.DropColumn(
                name: "ProgressPercent",
                table: "CoordinatorTaskFollowUps");

            migrationBuilder.DropColumn(
                name: "CoordinatorTaskId",
                table: "CoordinationNotifications");

            migrationBuilder.DropColumn(
                name: "NotificationType",
                table: "CoordinationNotifications");
        }
    }
}
