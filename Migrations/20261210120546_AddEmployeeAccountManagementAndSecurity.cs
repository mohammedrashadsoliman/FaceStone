using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FaceStone.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeAccountManagementAndSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'Department')
    ALTER TABLE Users ADD Department NVARCHAR(100) NOT NULL CONSTRAINT DF_Users_Department DEFAULT '';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'Status')
    ALTER TABLE Users ADD Status NVARCHAR(30) NOT NULL CONSTRAINT DF_Users_Status DEFAULT 'Active';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'IsActive')
    ALTER TABLE Users ADD IsActive BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'IsSuspended')
    ALTER TABLE Users ADD IsSuspended BIT NOT NULL CONSTRAINT DF_Users_IsSuspended DEFAULT 0;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'SuspensionReason')
    ALTER TABLE Users ADD SuspensionReason NVARCHAR(500) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'SuspendedAt')
    ALTER TABLE Users ADD SuspendedAt DATETIME2 NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'SuspendedBy')
    ALTER TABLE Users ADD SuspendedBy NVARCHAR(150) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'MustChangePassword')
    ALTER TABLE Users ADD MustChangePassword BIT NOT NULL CONSTRAINT DF_Users_MustChangePassword DEFAULT 0;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'PasswordChangedAt')
    ALTER TABLE Users ADD PasswordChangedAt DATETIME2 NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'LastLoginAt')
    ALTER TABLE Users ADD LastLoginAt DATETIME2 NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'UpdatedAt')
    ALTER TABLE Users ADD UpdatedAt DATETIME2 NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'UpdatedBy')
    ALTER TABLE Users ADD UpdatedBy NVARCHAR(150) NULL;

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AccountAuditLogs')
BEGIN
    CREATE TABLE AccountAuditLogs (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ActorUserId UNIQUEIDENTIFIER NULL,
        ActorUsername NVARCHAR(100) NOT NULL DEFAULT '',
        ActorName NVARCHAR(150) NOT NULL DEFAULT '',
        TargetUserId UNIQUEIDENTIFIER NULL,
        TargetUsername NVARCHAR(100) NOT NULL DEFAULT '',
        TargetName NVARCHAR(150) NOT NULL DEFAULT '',
        Action NVARCHAR(80) NOT NULL,
        Details NVARCHAR(1000) NULL,
        IpAddress NVARCHAR(64) NULL,
        Timestamp DATETIME2 NOT NULL CONSTRAINT DF_AccountAuditLogs_Timestamp DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_AccountAuditLogs_Timestamp ON AccountAuditLogs(Timestamp);
    CREATE INDEX IX_AccountAuditLogs_TargetUserId ON AccountAuditLogs(TargetUserId);
    CREATE INDEX IX_AccountAuditLogs_Action ON AccountAuditLogs(Action);
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'AccountAuditLogs')
    DROP TABLE AccountAuditLogs;
");
        }
    }
}
