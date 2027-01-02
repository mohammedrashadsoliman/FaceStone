using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Models;

namespace FaceStone.Web.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FaceStoneDbContext>();

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(120));
            var dbName = db.Database.GetDbConnection().Database;
            logger.LogInformation("[DB] Connection test started for database: {DbName}", dbName);
            if (await db.Database.CanConnectAsync(cts.Token))
            {
                logger.LogInformation("[DB] Connection successful to database: {DbName}", dbName);
            }
            else
            {
                logger.LogWarning("[DB] Connection test returned false for database: {DbName}. If connecting to MonsterASP.NET remotely, please verify 'Remote Access' is switched to 'Enabled' in the MonsterASP Control Panel.", dbName);
            }

            // 1. In production / hosted environments, apply pending EF Core migrations safely
            if (db.Database.IsSqlServer())
            {
                try
                {
                    var pendingMigrations = (await db.Database.GetPendingMigrationsAsync(cts.Token)).ToList();
                    if (pendingMigrations.Any())
                    {
                        var appliedCount = (await db.Database.GetAppliedMigrationsAsync(cts.Token)).Count();
                        var usersTableExists = false;
                        if (appliedCount == 0)
                        {
                            var conn = db.Database.GetDbConnection();
                            var shouldClose = conn.State != System.Data.ConnectionState.Open;
                            if (shouldClose) await conn.OpenAsync(cts.Token);
                            try
                            {
                                using var checkCmd = conn.CreateCommand();
                                checkCmd.CommandText = "SELECT CASE WHEN OBJECT_ID('dbo.Users', 'U') IS NOT NULL THEN 1 ELSE 0 END";
                                usersTableExists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync(cts.Token)) == 1;
                            }
                            finally
                            {
                                if (shouldClose && conn.State == System.Data.ConnectionState.Open)
                                    await conn.CloseAsync();
                            }
                        }

                        if (appliedCount == 0 && usersTableExists)
                        {
                            logger.LogWarning("[DB] __EFMigrationsHistory is empty even though dbo.Users already exists (likely recreated from a schema-only SQL script). Skipping automatic MigrateAsync to avoid object-already-exists failures; synchronize __EFMigrationsHistory explicitly once schema parity is verified.");
                        }
                        else
                        {
                            logger.LogInformation("[DB] Applying {Count} pending EF Core migrations to {DbName}: {Migrations}",
                                pendingMigrations.Count, dbName, string.Join(", ", pendingMigrations));
                            await db.Database.MigrateAsync(cts.Token);
                            logger.LogInformation("[DB] EF Core migrations applied successfully.");
                        }
                    }
                    else
                    {
                        logger.LogInformation("[DB] Database is up to date with all EF Core migrations.");
                    }
                }
                catch (Exception exMig)
                {
                    logger.LogWarning(exMig, "[DB] Automatic migration check encountered a warning. Falling back to schema verifications.");
                }
            }

            try
            {
                await db.Database.EnsureCreatedAsync(cts.Token);
            }
            catch (Exception exEc)
            {
                logger.LogWarning(exEc, "[DB] EnsureCreated check skipped (tables may already exist).");
            }

            // Resilient schema update for existing databases
            try
            {
                if (db.Database.IsSqlServer())
                {
                    await db.Database.ExecuteSqlRawAsync(@"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    CREATE TABLE Users (
        Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        FullName NVARCHAR(150) NOT NULL,
        Username NVARCHAR(50) NOT NULL,
        Email NVARCHAR(150) NOT NULL,
        CountryCode NVARCHAR(10) NOT NULL CONSTRAINT DF_Users_CountryCode DEFAULT '+20',
        PhoneNumber NVARCHAR(30) NOT NULL,
        PasswordHash NVARCHAR(256) NOT NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT GETUTCDATE(),
        Role NVARCHAR(50) NOT NULL CONSTRAINT DF_Users_Role DEFAULT 'Employee',
        Department NVARCHAR(100) NOT NULL CONSTRAINT DF_Users_Department DEFAULT '',
        Status NVARCHAR(30) NOT NULL CONSTRAINT DF_Users_Status DEFAULT 'Active',
        IsActive BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1,
        IsSuspended BIT NOT NULL CONSTRAINT DF_Users_IsSuspended DEFAULT 0,
        SuspensionReason NVARCHAR(500) NULL,
        SuspendedAt DATETIME2 NULL,
        SuspendedBy NVARCHAR(150) NULL,
        MustChangePassword BIT NOT NULL CONSTRAINT DF_Users_MustChangePassword DEFAULT 0,
        PasswordChangedAt DATETIME2 NULL,
        LastLoginAt DATETIME2 NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(150) NULL
    );
    CREATE UNIQUE INDEX IX_Users_Email ON Users(Email);
    CREATE UNIQUE INDEX IX_Users_Username ON Users(Username);
END
ELSE
BEGIN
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
END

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

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ChatMessages')
BEGIN
    CREATE TABLE ChatMessages (
        Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        SenderId UNIQUEIDENTIFIER NULL,
        SenderName NVARCHAR(150) NOT NULL,
        SenderUsername NVARCHAR(50) NULL,
        SenderRole NVARCHAR(50) NOT NULL,
        RecipientId UNIQUEIDENTIFIER NULL,
        RecipientName NVARCHAR(150) NOT NULL,
        RecipientUsername NVARCHAR(50) NULL,
        RecipientRole NVARCHAR(50) NULL,
        MessageText NVARCHAR(MAX) NOT NULL,
        HasAttachment BIT NOT NULL,
        IsFromAccountant BIT NOT NULL,
        IsReadByAccountant BIT NOT NULL,
        IsReadByUser BIT NOT NULL,
        SentAt DATETIME2 NOT NULL CONSTRAINT DF_ChatMessages_SentAt DEFAULT GETUTCDATE(),
        ClientMessageId NVARCHAR(64) NULL,
        MessageType NVARCHAR(50) NOT NULL CONSTRAINT DF_ChatMessages_MessageType DEFAULT 'Text',
        Status NVARCHAR(MAX) NULL,
        Latitude FLOAT NULL,
        Longitude FLOAT NULL,
        LiveSessionId UNIQUEIDENTIFIER NULL
    );
    CREATE INDEX IX_ChatMessages_SenderId_SentAt ON ChatMessages(SenderId, SentAt);
    CREATE INDEX IX_ChatMessages_RecipientId_SentAt ON ChatMessages(RecipientId, SentAt);
    CREATE INDEX IX_ChatMessages_RecipientId_IsFromAccountant_IsReadByUser ON ChatMessages(RecipientId, IsFromAccountant, IsReadByUser);
    CREATE INDEX IX_ChatMessages_SenderId_IsFromAccountant_IsReadByAccountant ON ChatMessages(SenderId, IsFromAccountant, IsReadByAccountant);
    CREATE INDEX IX_ChatMessages_SenderId_ClientMessageId ON ChatMessages(SenderId, ClientMessageId);
    CREATE INDEX IX_ChatMessages_LiveSessionId ON ChatMessages(LiveSessionId);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ChatMessages') AND name = 'MessageType')
        ALTER TABLE ChatMessages ADD MessageType NVARCHAR(50) NOT NULL CONSTRAINT DF_ChatMessages_MessageType DEFAULT 'Text';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ChatMessages') AND name = 'Latitude')
        ALTER TABLE ChatMessages ADD Latitude FLOAT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ChatMessages') AND name = 'Longitude')
        ALTER TABLE ChatMessages ADD Longitude FLOAT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ChatMessages') AND name = 'LiveSessionId')
        ALTER TABLE ChatMessages ADD LiveSessionId UNIQUEIDENTIFIER NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ChatMessages') AND name = 'Status')
        ALTER TABLE ChatMessages ADD Status NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ChatMessages') AND name = 'CoordinationTaskId')
        ALTER TABLE ChatMessages ADD CoordinationTaskId INT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CoordinationTasks')
BEGIN
    CREATE TABLE CoordinationTasks (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        TaskNumber NVARCHAR(50) NOT NULL,
        ChatMessageId UNIQUEIDENTIFIER NOT NULL,
        EmployeeUserId UNIQUEIDENTIFIER NOT NULL,
        EmployeeName NVARCHAR(150) NOT NULL,
        EmployeeDepartment NVARCHAR(100) NOT NULL,
        CoordinatorUserId UNIQUEIDENTIFIER NULL,
        CoordinatorName NVARCHAR(150) NULL,
        Title NVARCHAR(250) NOT NULL,
        OriginalMessage NVARCHAR(MAX) NOT NULL,
        Status NVARCHAR(50) NOT NULL CONSTRAINT DF_CoordTasks_Status DEFAULT 'PENDING',
        SubmissionDate DATETIME2 NOT NULL CONSTRAINT DF_CoordTasks_SubDate DEFAULT GETUTCDATE(),
        LastUpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_CoordTasks_UpdDate DEFAULT GETUTCDATE(),
        CompletedAt DATETIME2 NULL,
        IsCompletionMessageSent BIT NOT NULL CONSTRAINT DF_CoordTasks_ComplMsgSent DEFAULT 0,
        LastNote NVARCHAR(MAX) NULL
    );
    CREATE UNIQUE INDEX IX_CoordinationTasks_TaskNumber ON CoordinationTasks(TaskNumber);
    CREATE INDEX IX_CoordinationTasks_ChatMessageId ON CoordinationTasks(ChatMessageId);
    CREATE INDEX IX_CoordinationTasks_EmployeeUserId ON CoordinationTasks(EmployeeUserId);
    CREATE INDEX IX_CoordinationTasks_Status ON CoordinationTasks(Status);
    CREATE INDEX IX_CoordinationTasks_SubmissionDate ON CoordinationTasks(SubmissionDate DESC);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CoordinationTaskHistories')
BEGIN
    CREATE TABLE CoordinationTaskHistories (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        TaskId INT NOT NULL CONSTRAINT FK_CoordTaskHist_Task REFERENCES CoordinationTasks(Id) ON DELETE CASCADE,
        PreviousStatus NVARCHAR(50) NULL,
        NewStatus NVARCHAR(50) NOT NULL,
        ChangedByUserId UNIQUEIDENTIFIER NULL,
        ChangedByName NVARCHAR(150) NULL,
        Note NVARCHAR(MAX) NULL,
        Timestamp DATETIME2 NOT NULL CONSTRAINT DF_CoordTaskHist_Time DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_CoordinationTaskHistories_TaskId ON CoordinationTaskHistories(TaskId);
    CREATE INDEX IX_CoordinationTaskHistories_Timestamp ON CoordinationTaskHistories(Timestamp DESC);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CoordinationNotifications')
BEGIN
    CREATE TABLE CoordinationNotifications (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        RecipientUserId UNIQUEIDENTIFIER NOT NULL,
        SenderUserId UNIQUEIDENTIFIER NULL,
        SenderName NVARCHAR(150) NULL,
        SenderDepartment NVARCHAR(100) NULL,
        TaskId INT NULL,
        Title NVARCHAR(200) NOT NULL,
        MessagePreview NVARCHAR(500) NOT NULL,
        IsRead BIT NOT NULL CONSTRAINT DF_CoordNotif_IsRead DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_CoordNotif_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_CoordinationNotifications_Recipient_IsRead ON CoordinationNotifications(RecipientUserId, IsRead);
    CREATE INDEX IX_CoordinationNotifications_CreatedAt ON CoordinationNotifications(CreatedAt DESC);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ChatAttachments')
BEGIN
    CREATE TABLE ChatAttachments (
        Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        MessageId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_ChatAttachments_ChatMessages REFERENCES ChatMessages(Id) ON DELETE CASCADE,
        SenderName NVARCHAR(150) NOT NULL,
        RecipientName NVARCHAR(150) NOT NULL,
        FileName NVARCHAR(260) NOT NULL,
        FilePath NVARCHAR(500) NOT NULL,
        FileType NVARCHAR(50) NOT NULL,
        FileSizeBytes BIGINT NOT NULL,
        UploadedAt DATETIME2 NOT NULL CONSTRAINT DF_ChatAttachments_UploadedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_ChatAttachments_MessageId ON ChatAttachments(MessageId);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AttendanceSubmissions')
BEGIN
    CREATE TABLE AttendanceSubmissions (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        AttendanceDate DATETIME2 NOT NULL,
        SubmittedByUserId UNIQUEIDENTIFIER NULL,
        SubmittedBy NVARCHAR(150) NOT NULL,
        SubmittedAt DATETIME2 NOT NULL CONSTRAINT DF_AttSub_SubmittedAt DEFAULT GETUTCDATE(),
        ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_AttSub_Status DEFAULT 'PENDING',
        ReviewedByUserId UNIQUEIDENTIFIER NULL,
        ReviewedBy NVARCHAR(150) NULL,
        ReviewedAt DATETIME2 NULL,
        RejectionReason NVARCHAR(1000) NULL,
        Notes NVARCHAR(1000) NULL,
        TotalEmployeesCount INT NOT NULL,
        PresentCount INT NOT NULL,
        AbsentCount INT NOT NULL
    );
    CREATE INDEX IX_AttendanceSubmissions_Date ON AttendanceSubmissions(AttendanceDate);
    CREATE INDEX IX_AttendanceSubmissions_Status ON AttendanceSubmissions(ApprovalStatus);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AttendanceRecords')
BEGIN
    CREATE TABLE AttendanceRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId UNIQUEIDENTIFIER NULL CONSTRAINT FK_Attendance_Users REFERENCES Users(Id) ON DELETE SET NULL,
        EmployeeName NVARCHAR(150) NULL,
        EmployeeRole NVARCHAR(100) NULL,
        IsTestData BIT NOT NULL CONSTRAINT DF_AttRec_IsTest DEFAULT 1,
        Date DATETIME2 NOT NULL,
        Status NVARCHAR(50) NOT NULL CONSTRAINT DF_Att_Status DEFAULT 'Present',
        CheckInTime DATETIME2 NULL,
        CheckOutTime DATETIME2 NULL,
        Notes NVARCHAR(500) NULL,
        AttendanceSubmissionId INT NULL CONSTRAINT FK_AttRec_Submissions REFERENCES AttendanceSubmissions(Id) ON DELETE CASCADE,
        ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_AttRec_Approval DEFAULT 'PENDING',
        RejectionReason NVARCHAR(1000) NULL,
        ReviewedByUserId UNIQUEIDENTIFIER NULL,
        ReviewedBy NVARCHAR(150) NULL,
        ReviewedAt DATETIME2 NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AttRec_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_AttendanceRecords_UserId ON AttendanceRecords(UserId);
    CREATE INDEX IX_AttendanceRecords_Date ON AttendanceRecords(Date DESC);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AttendanceAttachments')
BEGIN
    CREATE TABLE AttendanceAttachments (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        AttendanceSubmissionId INT NOT NULL CONSTRAINT FK_AttAtt_Submissions REFERENCES AttendanceSubmissions(Id) ON DELETE CASCADE,
        FileName NVARCHAR(255) NOT NULL,
        OriginalFileName NVARCHAR(255) NOT NULL,
        FilePath NVARCHAR(500) NOT NULL,
        FileType NVARCHAR(100) NOT NULL,
        FileSize BIGINT NOT NULL,
        UploadedAt DATETIME2 NOT NULL CONSTRAINT DF_AttAtt_UploadedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_AttendanceAttachments_SubId ON AttendanceAttachments(AttendanceSubmissionId);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmployeeFinancialRecords')
BEGIN
    CREATE TABLE EmployeeFinancialRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_EmpFin_Users REFERENCES Users(Id) ON DELETE CASCADE,
        BasicSalary DECIMAL(18,2) NOT NULL CONSTRAINT DF_EFR_Basic DEFAULT 0,
        Allowances DECIMAL(18,2) NOT NULL CONSTRAINT DF_EFR_Allow DEFAULT 0,
        InsuranceDeductions DECIMAL(18,2) NOT NULL CONSTRAINT DF_EFR_Deduct DEFAULT 0,
        NetSalary DECIMAL(18,2) NOT NULL CONSTRAINT DF_EFR_Net DEFAULT 0,
        EffectiveFrom DATETIME2 NOT NULL CONSTRAINT DF_EFR_EffFrom DEFAULT GETUTCDATE(),
        PaymentMethod NVARCHAR(50) NOT NULL CONSTRAINT DF_EFR_PayMethod DEFAULT 'Bank Transfer',
        BankAccountNumber NVARCHAR(100) NULL,
        Notes NVARCHAR(500) NULL,
        UpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_EFR_UpdatedAt DEFAULT GETUTCDATE()
    );
    CREATE UNIQUE INDEX IX_EmployeeFinancialRecords_UserId ON EmployeeFinancialRecords(UserId);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmployeeLendings')
BEGIN
    CREATE TABLE EmployeeLendings (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_EmpLending_Users REFERENCES Users(Id) ON DELETE CASCADE,
        LendingAmount DECIMAL(18,2) NOT NULL,
        PaidAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_EL_Paid DEFAULT 0,
        RemainingAmount DECIMAL(18,2) NOT NULL,
        RequestDate DATETIME2 NOT NULL,
        ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_EL_Status DEFAULT 'معتمد',
        ApprovedBy NVARCHAR(150) NULL,
        Notes NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_EL_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_EmployeeLendings_UserId ON EmployeeLendings(UserId);
    CREATE INDEX IX_EmployeeLendings_RequestDate ON EmployeeLendings(RequestDate DESC);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LiveLocationSessions')
BEGIN
    CREATE TABLE LiveLocationSessions (
        Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        UserId UNIQUEIDENTIFIER NOT NULL,
        EmployeeId UNIQUEIDENTIFIER NOT NULL,
        MessageId UNIQUEIDENTIFIER NOT NULL,
        StartedAt DATETIME2 NOT NULL CONSTRAINT DF_LiveLoc_StartedAt DEFAULT GETUTCDATE(),
        ExpiresAt DATETIME2 NOT NULL,
        EndedAt DATETIME2 NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_LiveLoc_IsActive DEFAULT 1,
        Status NVARCHAR(50) NOT NULL CONSTRAINT DF_LiveLoc_Status DEFAULT 'ACTIVE',
        LastLatitude FLOAT NOT NULL,
        LastLongitude FLOAT NOT NULL,
        DurationMinutes INT NOT NULL CONSTRAINT DF_LiveLoc_Duration DEFAULT 15,
        UpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_LiveLoc_UpdatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_LiveLoc_UserId ON LiveLocationSessions(UserId);
    CREATE INDEX IX_LiveLoc_EmployeeId ON LiveLocationSessions(EmployeeId);
    CREATE INDEX IX_LiveLoc_MessageId ON LiveLocationSessions(MessageId);
    CREATE INDEX IX_LiveLoc_Emp_Active ON LiveLocationSessions(EmployeeId, IsActive);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LiveLocationSessions') AND name = 'Status')
        ALTER TABLE LiveLocationSessions ADD Status NVARCHAR(50) NOT NULL CONSTRAINT DF_LiveLoc_Status DEFAULT 'ACTIVE';
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Transportation')
BEGIN
    CREATE TABLE Transportation (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        TransactionNumber INT NOT NULL,
        TransactionDate DATETIME2 NOT NULL,
        CarNumber NVARCHAR(50) NOT NULL,
        DriverName NVARCHAR(150) NOT NULL,
        Source NVARCHAR(200) NOT NULL,
        PONumber NVARCHAR(100) NOT NULL,
        MaterialType NVARCHAR(100) NOT NULL,
        WeightBeforeLoading DECIMAL(18,3) NOT NULL,
        WeightWhenEnteringFactory DECIMAL(18,3) NOT NULL,
        WeightWhenExitingFactory DECIMAL(18,3) NOT NULL,
        ExpectedWeight DECIMAL(18,3) NOT NULL,
        NetWeight DECIMAL(18,3) NOT NULL,
        Destination NVARCHAR(200) NOT NULL,
        TransactionStatus NVARCHAR(50) NOT NULL,
        ReceivingStatus NVARCHAR(50) NOT NULL,
        Notes NVARCHAR(1000) NULL,
        DateOfSubmit DATETIME2 NOT NULL
    );
    CREATE UNIQUE INDEX IX_Transportation_TransactionNumber ON Transportation(TransactionNumber);
END
ELSE
BEGIN
    -- Ensure columns exist and have correct schema if table already exists
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'TransactionDate')
    BEGIN
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'Date')
            EXEC sp_rename 'Transportation.Date', 'TransactionDate', 'COLUMN';
        ELSE
            ALTER TABLE Transportation ADD TransactionDate DATETIME2 NOT NULL CONSTRAINT DF_Trans_TxDate DEFAULT GETUTCDATE();
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'CarNumber')
    BEGIN
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'CarPlatesNumber')
            EXEC sp_rename 'Transportation.CarPlatesNumber', 'CarNumber', 'COLUMN';
        ELSE
            ALTER TABLE Transportation ADD CarNumber NVARCHAR(50) NOT NULL CONSTRAINT DF_Trans_CarNo DEFAULT '';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'PONumber')
    BEGIN
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'PO')
            EXEC sp_rename 'Transportation.PO', 'PONumber', 'COLUMN';
        ELSE
            ALTER TABLE Transportation ADD PONumber NVARCHAR(100) NOT NULL CONSTRAINT DF_Trans_PONo DEFAULT '';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WeightWhenEnteringFactory')
    BEGIN
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WeightWhenEnterFactory')
            EXEC sp_rename 'Transportation.WeightWhenEnterFactory', 'WeightWhenEnteringFactory', 'COLUMN';
        ELSE
            ALTER TABLE Transportation ADD WeightWhenEnteringFactory DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_WtEnter DEFAULT 0;
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WeightWhenExitingFactory')
    BEGIN
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WeightWhenExitFactory')
            EXEC sp_rename 'Transportation.WeightWhenExitFactory', 'WeightWhenExitingFactory', 'COLUMN';
        ELSE
            ALTER TABLE Transportation ADD WeightWhenExitingFactory DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_WtExit DEFAULT 0;
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExpectedWeight')
        ALTER TABLE Transportation ADD ExpectedWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_ExpWt DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'TransactionStatus')
    BEGIN
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DeliveryStatus')
            EXEC sp_rename 'Transportation.DeliveryStatus', 'TransactionStatus', 'COLUMN';
        ELSE
            ALTER TABLE Transportation ADD TransactionStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_Trans_TxStat DEFAULT 'Pending';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ReceivingStatus')
    BEGIN
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ShippingStatus')
            EXEC sp_rename 'Transportation.ShippingStatus', 'ReceivingStatus', 'COLUMN';
        ELSE
            ALTER TABLE Transportation ADD ReceivingStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_Trans_RecvStat DEFAULT 'Pending';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DateOfSubmit')
        ALTER TABLE Transportation ADD DateOfSubmit DATETIME2 NOT NULL CONSTRAINT DF_Trans_SubmitDate DEFAULT GETUTCDATE();

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'Ikramiya')
        ALTER TABLE Transportation ADD Ikramiya DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_Ikramiya DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'InvoiceAttachmentPath')
        ALTER TABLE Transportation ADD InvoiceAttachmentPath NVARCHAR(500) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'InvoiceFileName')
        ALTER TABLE Transportation ADD InvoiceFileName NVARCHAR(260) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'InvoiceFileType')
        ALTER TABLE Transportation ADD InvoiceFileType NVARCHAR(50) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'InvoiceFileSize')
        ALTER TABLE Transportation ADD InvoiceFileSize BIGINT NOT NULL CONSTRAINT DF_Trans_InvoiceFileSize DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'SubmittedBy')
        ALTER TABLE Transportation ADD SubmittedBy NVARCHAR(150) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'SubmittedByUserId')
        ALTER TABLE Transportation ADD SubmittedByUserId UNIQUEIDENTIFIER NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'PurchaseOrderId')
        ALTER TABLE Transportation ADD PurchaseOrderId INT NULL CONSTRAINT FK_Transportation_PurchaseOrders REFERENCES PurchaseOrders(Id) ON DELETE SET NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'CompanyName')
        ALTER TABLE Transportation ADD CompanyName NVARCHAR(200) NOT NULL CONSTRAINT DF_Trans_CompanyName DEFAULT '';

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'InternalWeight')
        ALTER TABLE Transportation ADD InternalWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_InternalWeight DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExternalLoadedWeight')
        ALTER TABLE Transportation ADD ExternalLoadedWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_ExtLoaded DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExternalEmptyWeight')
        ALTER TABLE Transportation ADD ExternalEmptyWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_ExtEmpty DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExternalNetWeight')
        ALTER TABLE Transportation ADD ExternalNetWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_ExtNet DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WasteQuantity')
        ALTER TABLE Transportation ADD WasteQuantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_WasteQty DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DriverPhone')
        ALTER TABLE Transportation ADD DriverPhone NVARCHAR(30) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DepartureTime')
        ALTER TABLE Transportation ADD DepartureTime DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ArrivalTime')
        ALTER TABLE Transportation ADD ArrivalTime DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ShippingSupervisor')
        ALTER TABLE Transportation ADD ShippingSupervisor NVARCHAR(100) NOT NULL CONSTRAINT DF_Trans_ShipSup DEFAULT 'محمد ناجح';

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DepartmentSupervisor')
        ALTER TABLE Transportation ADD DepartmentSupervisor NVARCHAR(100) NOT NULL CONSTRAINT DF_Trans_DeptSup DEFAULT 'ازهر محمد';

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'RecipientName')
        ALTER TABLE Transportation ADD RecipientName NVARCHAR(150) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'RecipientTitle')
        ALTER TABLE Transportation ADD RecipientTitle NVARCHAR(100) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ReceivedDate')
        ALTER TABLE Transportation ADD ReceivedDate DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'InternalWeighbridgeCode')
        ALTER TABLE Transportation ADD InternalWeighbridgeCode NVARCHAR(100) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'InternalEmptyWeightTime')
        ALTER TABLE Transportation ADD InternalEmptyWeightTime DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'InternalLoadedWeightTime')
        ALTER TABLE Transportation ADD InternalLoadedWeightTime DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExternalWeighbridgeCode')
        ALTER TABLE Transportation ADD ExternalWeighbridgeCode NVARCHAR(100) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExternalEmptyWeightTime')
        ALTER TABLE Transportation ADD ExternalEmptyWeightTime DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExternalLoadedWeightTime')
        ALTER TABLE Transportation ADD ExternalLoadedWeightTime DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ShippingDurationMinutes')
        ALTER TABLE Transportation ADD ShippingDurationMinutes INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WeighbridgeAttachmentPath')
        ALTER TABLE Transportation ADD WeighbridgeAttachmentPath NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WeighbridgeFileName')
        ALTER TABLE Transportation ADD WeighbridgeFileName NVARCHAR(260) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WeighbridgeFileType')
        ALTER TABLE Transportation ADD WeighbridgeFileType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'WeighbridgeFileSize')
        ALTER TABLE Transportation ADD WeighbridgeFileSize BIGINT NOT NULL CONSTRAINT DF_Trans_WbFileSize DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DailySupplyAttachmentPath')
        ALTER TABLE Transportation ADD DailySupplyAttachmentPath NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DailySupplyFileName')
        ALTER TABLE Transportation ADD DailySupplyFileName NVARCHAR(260) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DailySupplyFileType')
        ALTER TABLE Transportation ADD DailySupplyFileType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'DailySupplyFileSize')
        ALTER TABLE Transportation ADD DailySupplyFileSize BIGINT NOT NULL CONSTRAINT DF_Trans_DsFileSize DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'BillOfLadingAttachmentPath')
        ALTER TABLE Transportation ADD BillOfLadingAttachmentPath NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'BillOfLadingFileName')
        ALTER TABLE Transportation ADD BillOfLadingFileName NVARCHAR(260) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'BillOfLadingFileType')
        ALTER TABLE Transportation ADD BillOfLadingFileType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'BillOfLadingFileSize')
        ALTER TABLE Transportation ADD BillOfLadingFileSize BIGINT NOT NULL CONSTRAINT DF_Trans_BolFileSize DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'CustodyAmount')
        ALTER TABLE Transportation ADD CustodyAmount DECIMAL(18,3) NOT NULL CONSTRAINT DF_Trans_CustodyAmount DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ApprovalStatus')
        ALTER TABLE Transportation ADD ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_Trans_ApprovalStatus DEFAULT 'APPROVED';

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ReviewedBy')
        ALTER TABLE Transportation ADD ReviewedBy NVARCHAR(150) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ReviewedByUserId')
        ALTER TABLE Transportation ADD ReviewedByUserId UNIQUEIDENTIFIER NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ReviewedAt')
        ALTER TABLE Transportation ADD ReviewedAt DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ShippingResponsible')
        ALTER TABLE Transportation ADD ShippingResponsible NVARCHAR(150) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'RejectionReason')
        ALTER TABLE Transportation ADD RejectionReason NVARCHAR(1000) NULL;

    IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Transportation_TransactionNumber' AND object_id = OBJECT_ID('Transportation'))
        DROP INDEX IX_Transportation_TransactionNumber ON Transportation;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Transportation_PONumber_TransactionNumber' AND object_id = OBJECT_ID('Transportation'))
        CREATE UNIQUE INDEX IX_Transportation_PONumber_TransactionNumber ON Transportation(PONumber, TransactionNumber);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Management')
BEGIN
    CREATE TABLE Management (
        TransactionNumber NVARCHAR(100) NOT NULL PRIMARY KEY,
        Date DATETIME2 NOT NULL,
        PO NVARCHAR(100) NULL,
        MaterialType NVARCHAR(100) NOT NULL,
        NumberOfTransactions INT NOT NULL,
        TotalReceivedAmount DECIMAL(18,3) NOT NULL,
        CarPlatesNumber NVARCHAR(50) NOT NULL,
        AcceptedQuantity DECIMAL(18,3) NOT NULL,
        UnacceptedPendingQuantity DECIMAL(18,3) NOT NULL,
        DeliveryStatus NVARCHAR(50) NOT NULL,
        Destination NVARCHAR(200) NOT NULL,
        Notes NVARCHAR(1000) NULL
    );
    CREATE INDEX IX_Management_Date ON Management(Date);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StorageTransactions')
BEGIN
    CREATE TABLE StorageTransactions (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        MovementNumber INT NOT NULL,
        TransactionDate DATETIME2 NOT NULL,
        ServiceType NVARCHAR(50) NOT NULL,
        ReferenceNumber INT NOT NULL,
        PONumber NVARCHAR(100) NOT NULL,
        IncomingQuantity DECIMAL(18,3) NOT NULL,
        OutgoingQuantity DECIMAL(18,3) NOT NULL,
        OpeningBalance DECIMAL(18,3) NOT NULL,
        ClosingBalance DECIMAL(18,3) NOT NULL,
        StorageLocation NVARCHAR(200) NOT NULL,
        DestinationStorageLocation NVARCHAR(200) NULL,
        ReceivingEmployee NVARCHAR(150) NOT NULL,
        Notes NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_StorageTx_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE UNIQUE INDEX IX_StorageTransactions_ReferenceNumber ON StorageTransactions(ReferenceNumber);
    CREATE INDEX IX_StorageTransactions_Date ON StorageTransactions(TransactionDate DESC);
    CREATE INDEX IX_StorageTransactions_MovementNumber ON StorageTransactions(MovementNumber);
    CREATE INDEX IX_StorageTransactions_Location ON StorageTransactions(StorageLocation);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'Material')
        ALTER TABLE StorageTransactions ADD Material NVARCHAR(100) NOT NULL CONSTRAINT DF_StorageTx_Mat DEFAULT 'powder';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'Action')
        ALTER TABLE StorageTransactions ADD Action NVARCHAR(50) NOT NULL CONSTRAINT DF_StorageTx_Act DEFAULT 'Import';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'IsExportRelatedToPO')
        ALTER TABLE StorageTransactions ADD IsExportRelatedToPO BIT NOT NULL CONSTRAINT DF_StorageTx_IsExportPO DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'PurchaseOrderId')
        ALTER TABLE StorageTransactions ADD PurchaseOrderId INT NULL CONSTRAINT FK_StorageTransactions_PurchaseOrders REFERENCES PurchaseOrders(Id) ON DELETE SET NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'InternalWeighbridgeReference')
        ALTER TABLE StorageTransactions ADD InternalWeighbridgeReference NVARCHAR(100) NOT NULL CONSTRAINT DF_StorageTx_IntWbRef DEFAULT '';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'InternalLoadedWeight')
        ALTER TABLE StorageTransactions ADD InternalLoadedWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_StorageTx_IntLoaded DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'InternalEmptyWeight')
        ALTER TABLE StorageTransactions ADD InternalEmptyWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_StorageTx_IntEmpty DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'InternalNetWeight')
        ALTER TABLE StorageTransactions ADD InternalNetWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_StorageTx_IntNet DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'InternalEmptyWeightTime')
        ALTER TABLE StorageTransactions ADD InternalEmptyWeightTime DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'InternalLoadedWeightTime')
        ALTER TABLE StorageTransactions ADD InternalLoadedWeightTime DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'HasExternalWeighbridge')
        ALTER TABLE StorageTransactions ADD HasExternalWeighbridge BIT NOT NULL CONSTRAINT DF_StorageTx_HasExtWb DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ExternalWeighbridgeReference')
        ALTER TABLE StorageTransactions ADD ExternalWeighbridgeReference NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ExternalLoadedWeight')
        ALTER TABLE StorageTransactions ADD ExternalLoadedWeight DECIMAL(18,3) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ExternalEmptyWeight')
        ALTER TABLE StorageTransactions ADD ExternalEmptyWeight DECIMAL(18,3) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ExternalNetWeight')
        ALTER TABLE StorageTransactions ADD ExternalNetWeight DECIMAL(18,3) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ExternalEmptyWeightTime')
        ALTER TABLE StorageTransactions ADD ExternalEmptyWeightTime DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ExternalLoadedWeightTime')
        ALTER TABLE StorageTransactions ADD ExternalLoadedWeightTime DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'WeighbridgeAttachmentPath')
        ALTER TABLE StorageTransactions ADD WeighbridgeAttachmentPath NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'WeighbridgeFileName')
        ALTER TABLE StorageTransactions ADD WeighbridgeFileName NVARCHAR(260) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'WeighbridgeFileType')
        ALTER TABLE StorageTransactions ADD WeighbridgeFileType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'WeighbridgeFileSize')
        ALTER TABLE StorageTransactions ADD WeighbridgeFileSize BIGINT NOT NULL CONSTRAINT DF_StorageTx_WbFileSize DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'CreatedBy')
        ALTER TABLE StorageTransactions ADD CreatedBy NVARCHAR(150) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'CreatedByUserId')
        ALTER TABLE StorageTransactions ADD CreatedByUserId UNIQUEIDENTIFIER NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ApprovalStatus')
        ALTER TABLE StorageTransactions ADD ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_StorageTx_ApprovalStatus DEFAULT 'APPROVED';

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ReviewedBy')
        ALTER TABLE StorageTransactions ADD ReviewedBy NVARCHAR(150) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ReviewedByUserId')
        ALTER TABLE StorageTransactions ADD ReviewedByUserId UNIQUEIDENTIFIER NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'ReviewedAt')
        ALTER TABLE StorageTransactions ADD ReviewedAt DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageTransactions') AND name = 'RejectionReason')
        ALTER TABLE StorageTransactions ADD RejectionReason NVARCHAR(1000) NULL;
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'StorageOperations')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'WeighbridgeAttachmentPath')
        ALTER TABLE StorageOperations ADD WeighbridgeAttachmentPath NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'WeighbridgeFileName')
        ALTER TABLE StorageOperations ADD WeighbridgeFileName NVARCHAR(260) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'WeighbridgeFileType')
        ALTER TABLE StorageOperations ADD WeighbridgeFileType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'WeighbridgeFileSize')
        ALTER TABLE StorageOperations ADD WeighbridgeFileSize BIGINT NOT NULL CONSTRAINT DF_StorageOp_WbFileSize DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'QocAttachmentPath')
        ALTER TABLE StorageOperations ADD QocAttachmentPath NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'QocFileName')
        ALTER TABLE StorageOperations ADD QocFileName NVARCHAR(260) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'QocFileType')
        ALTER TABLE StorageOperations ADD QocFileType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'QocFileSize')
        ALTER TABLE StorageOperations ADD QocFileSize BIGINT NOT NULL CONSTRAINT DF_StorageOp_QocFileSize DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'DocumentAttachmentPath')
        ALTER TABLE StorageOperations ADD DocumentAttachmentPath NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'DocumentFileName')
        ALTER TABLE StorageOperations ADD DocumentFileName NVARCHAR(260) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'DocumentFileType')
        ALTER TABLE StorageOperations ADD DocumentFileType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'DocumentFileSize')
        ALTER TABLE StorageOperations ADD DocumentFileSize BIGINT NOT NULL CONSTRAINT DF_StorageOp_DocFileSize DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'ExportType')
        ALTER TABLE StorageOperations ADD ExportType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'ProductionOrderId')
        ALTER TABLE StorageOperations ADD ProductionOrderId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'ProductionProcessId')
        ALTER TABLE StorageOperations ADD ProductionProcessId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'ManufactureNumber')
        ALTER TABLE StorageOperations ADD ManufactureNumber NVARCHAR(100) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperationItems') AND name = 'ProductionOrderId')
        ALTER TABLE StorageOperationItems ADD ProductionOrderId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperationItems') AND name = 'ProductionProcessId')
        ALTER TABLE StorageOperationItems ADD ProductionProcessId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperationItems') AND name = 'ManufactureNumber')
        ALTER TABLE StorageOperationItems ADD ManufactureNumber NVARCHAR(100) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'StorageOperationId')
        ALTER TABLE Transportation ADD StorageOperationId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'StorageOperationItemId')
        ALTER TABLE Transportation ADD StorageOperationItemId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExportTransactionNumber')
        ALTER TABLE Transportation ADD ExportTransactionNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ExportType')
        ALTER TABLE Transportation ADD ExportType NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ProductionOrderId')
        ALTER TABLE Transportation ADD ProductionOrderId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ProductionProcessId')
        ALTER TABLE Transportation ADD ProductionProcessId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ManufactureNumber')
        ALTER TABLE Transportation ADD ManufactureNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'BatchNumber')
        ALTER TABLE Transportation ADD BatchNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'SampleCode')
        ALTER TABLE Transportation ADD SampleCode NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'SourceStorageLocationId')
        ALTER TABLE Transportation ADD SourceStorageLocationId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'SourceStorageLocationName')
        ALTER TABLE Transportation ADD SourceStorageLocationName NVARCHAR(250) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseBatches') AND name = 'ProductionOrderId')
        ALTER TABLE WarehouseBatches ADD ProductionOrderId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseBatches') AND name = 'ProductionProcessId')
        ALTER TABLE WarehouseBatches ADD ProductionProcessId INT NULL;
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'FormApprovalHistories')
    AND EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('FormApprovalHistories') AND name = 'TransactionOrMovementNumber' AND system_type_id = 56)
BEGIN
    ALTER TABLE FormApprovalHistories ALTER COLUMN TransactionOrMovementNumber NVARCHAR(100) NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'FormApprovalHistories')
BEGIN
    CREATE TABLE FormApprovalHistories (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        FormType NVARCHAR(50) NOT NULL,
        FormId INT NOT NULL,
        PONumber NVARCHAR(100) NULL,
        TransactionOrMovementNumber NVARCHAR(100) NULL,
        PreviousStatus NVARCHAR(50) NOT NULL,
        NewStatus NVARCHAR(50) NOT NULL,
        Action NVARCHAR(50) NOT NULL,
        ActorName NVARCHAR(150) NOT NULL,
        ActorUserId UNIQUEIDENTIFIER NULL,
        ActorRole NVARCHAR(100) NULL,
        Comment NVARCHAR(1000) NULL,
        Timestamp DATETIME2 NOT NULL CONSTRAINT DF_FormApprHist_Timestamp DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_FormApprovalHistories_FormType_FormId ON FormApprovalHistories(FormType, FormId);
    CREATE INDEX IX_FormApprovalHistories_Timestamp ON FormApprovalHistories(Timestamp DESC);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StorageTransactionMovements')
BEGIN
    CREATE TABLE StorageTransactionMovements (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        StorageTransactionId INT NOT NULL CONSTRAINT FK_StorageTxMovements_StorageTx REFERENCES StorageTransactions(Id) ON DELETE CASCADE,
        TransportationMovementNumber INT NOT NULL,
        TransportationId INT NULL
    );
    CREATE INDEX IX_StorageTxMovements_StorageTxId ON StorageTransactionMovements(StorageTransactionId);
    CREATE INDEX IX_StorageTxMovements_TxNumber ON StorageTransactionMovements(TransportationMovementNumber);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'RawMaterials')
BEGIN
    CREATE TABLE RawMaterials (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Name NVARCHAR(200) NOT NULL,
        InitialQuantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_RawMat_InitQty DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_RawMat_CreatedAt DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(150) NULL,
        CreatedByUserId UNIQUEIDENTIFIER NULL
    );
    CREATE UNIQUE INDEX IX_RawMaterials_Name ON RawMaterials(Name);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StorageItemTransactions')
BEGIN
    CREATE TABLE StorageItemTransactions (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        RawMaterialId INT NOT NULL CONSTRAINT FK_StorageItemTx_RawMat REFERENCES RawMaterials(Id) ON DELETE CASCADE,
        TransactionDate DATETIME2 NOT NULL,
        TransactionType NVARCHAR(50) NOT NULL CONSTRAINT DF_StorageItemTx_Type DEFAULT 'Incoming',
        Description NVARCHAR(100) NOT NULL,
        Quantity DECIMAL(18,3) NOT NULL,
        UnitPrice DECIMAL(18,2) NOT NULL CONSTRAINT DF_StorageItemTx_UnitPrice DEFAULT 0,
        TotalValue DECIMAL(18,2) NOT NULL CONSTRAINT DF_StorageItemTx_TotalValue DEFAULT 0,
        DestinationType NVARCHAR(50) NULL,
        Destination NVARCHAR(200) NULL,
        SourceTransportationId INT NULL CONSTRAINT FK_StorageItemTx_Transportation REFERENCES Transportation(Id) ON DELETE SET NULL,
        SourceTransportationNumber INT NULL,
        RunningQuantityBalance DECIMAL(18,3) NOT NULL CONSTRAINT DF_StorageItemTx_RunQty DEFAULT 0,
        RunningValueBalance DECIMAL(18,2) NOT NULL CONSTRAINT DF_StorageItemTx_RunVal DEFAULT 0,
        Notes NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_StorageItemTx_CreatedAt DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(150) NULL,
        CreatedByUserId UNIQUEIDENTIFIER NULL
    );
    CREATE INDEX IX_StorageItemTransactions_RawMaterialId ON StorageItemTransactions(RawMaterialId);
    CREATE INDEX IX_StorageItemTransactions_TransactionDate ON StorageItemTransactions(TransactionDate);
    CREATE UNIQUE INDEX IX_StorageItemTransactions_SourceTransportationId ON StorageItemTransactions(SourceTransportationId) WHERE SourceTransportationId IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PurchaseOrders')
BEGIN
    CREATE TABLE PurchaseOrders (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        PONumber NVARCHAR(100) NOT NULL,
        Supplier NVARCHAR(200) NOT NULL,
        OrderDate DATETIME2 NOT NULL,
        Quantity DECIMAL(18,3) NOT NULL,
        RemainingQuantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_PO_RemQty DEFAULT 0,
        Destination NVARCHAR(200) NOT NULL CONSTRAINT DF_PO_Dest DEFAULT 'Cairo Factory',
        PricePerTon DECIMAL(18,4) NOT NULL,
        TotalValue DECIMAL(18,2) NOT NULL,
        InvoiceNumber NVARCHAR(100) NULL,
        Notes NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_PO_CreatedAt DEFAULT GETUTCDATE(),
        UpdatedAt DATETIME2 NULL
    );
    CREATE UNIQUE INDEX IX_PurchaseOrders_PONumber ON PurchaseOrders(PONumber);
    CREATE INDEX IX_PurchaseOrders_OrderDate ON PurchaseOrders(OrderDate);
    CREATE INDEX IX_PurchaseOrders_Supplier ON PurchaseOrders(Supplier);
    CREATE INDEX IX_PurchaseOrders_InvoiceNumber ON PurchaseOrders(InvoiceNumber);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'Destination')
        ALTER TABLE PurchaseOrders ADD Destination NVARCHAR(200) NOT NULL CONSTRAINT DF_PO_Dest DEFAULT 'Cairo Factory';

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'RemainingQuantity')
    BEGIN
        ALTER TABLE PurchaseOrders ADD RemainingQuantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_PO_RemQty DEFAULT 0;
        EXEC('UPDATE PurchaseOrders SET RemainingQuantity = Quantity WHERE RemainingQuantity = 0;');
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'TonPrice')
    BEGIN
        ALTER TABLE PurchaseOrders ADD TonPrice DECIMAL(18,3) NOT NULL CONSTRAINT DF_PO_TonPrice DEFAULT 0;
        EXEC('UPDATE PurchaseOrders SET TonPrice = PricePerTon WHERE TonPrice = 0;');
    END

    -- Ensure TonPrice is synced with PricePerTon
    EXEC('UPDATE PurchaseOrders SET TonPrice = PricePerTon WHERE TonPrice = 0 AND PricePerTon > 0;');

    -- Safely backfill PurchaseOrderId in Transportation
    EXEC('UPDATE t SET t.PurchaseOrderId = po.Id FROM Transportation t INNER JOIN PurchaseOrders po ON t.PONumber = po.PONumber WHERE t.PurchaseOrderId IS NULL;');

    -- Safely backfill PurchaseOrderId in StorageTransactions for PO-linked records
    EXEC('UPDATE s SET s.PurchaseOrderId = po.Id FROM StorageTransactions s INNER JOIN PurchaseOrders po ON s.PONumber = po.PONumber WHERE s.PurchaseOrderId IS NULL AND s.PONumber IS NOT NULL AND s.PONumber <> '''';');

    -- Ensure existing POs have realistic remaining quantities if still 0
    EXEC('UPDATE PurchaseOrders SET RemainingQuantity = Quantity WHERE RemainingQuantity <= 0;');

    -- Backfill destination from Transportation records where applicable
    EXEC('UPDATE po SET po.Destination = t.Destination FROM PurchaseOrders po INNER JOIN Transportation t ON po.PONumber = t.PONumber WHERE (po.Destination = ''Cairo Factory'' OR po.Destination IS NULL OR po.Destination = '''') AND t.Destination IS NOT NULL AND t.Destination <> '''';');

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'PaymentStatus')
    BEGIN
        ALTER TABLE PurchaseOrders ADD PaymentStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_PurchaseOrders_PaymentStatus DEFAULT N'غير مدفوع';
        EXEC('UPDATE PurchaseOrders SET PaymentStatus = N''غير مدفوع'' WHERE PaymentStatus IS NULL;');
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'PaymentStatusUpdatedAt')
        ALTER TABLE PurchaseOrders ADD PaymentStatusUpdatedAt DATETIME2 NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'PaymentStatusUpdatedBy')
        ALTER TABLE PurchaseOrders ADD PaymentStatusUpdatedBy NVARCHAR(150) NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PurchaseOrderPaymentAudits')
BEGIN
    CREATE TABLE PurchaseOrderPaymentAudits (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        PurchaseOrderId INT NULL,
        PONumber NVARCHAR(100) NOT NULL,
        PreviousStatus NVARCHAR(50) NOT NULL,
        NewStatus NVARCHAR(50) NOT NULL,
        ChangedBy NVARCHAR(150) NOT NULL,
        ChangedAt DATETIME2 NOT NULL CONSTRAINT DF_POPA_ChangedAt DEFAULT GETUTCDATE(),
        Notes NVARCHAR(500) NULL
    );
    CREATE INDEX IX_POPA_PONumber ON PurchaseOrderPaymentAudits(PONumber);
    CREATE INDEX IX_POPA_PurchaseOrderId ON PurchaseOrderPaymentAudits(PurchaseOrderId);
    CREATE INDEX IX_POPA_ChangedAt ON PurchaseOrderPaymentAudits(ChangedAt);
END


IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'FinancePayments')
BEGIN
    CREATE TABLE FinancePayments (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        PurchaseOrderId INT NULL CONSTRAINT FK_FinancePayments_PurchaseOrders REFERENCES PurchaseOrders(Id) ON DELETE SET NULL,
        PONumber NVARCHAR(100) NOT NULL,
        Amount DECIMAL(18,2) NOT NULL,
        PaymentDate DATETIME2 NOT NULL,
        PaymentMethod NVARCHAR(50) NOT NULL CONSTRAINT DF_FP_PaymentMethod DEFAULT 'Bank Transfer',
        ReferenceNumber NVARCHAR(100) NULL,
        PaidBy NVARCHAR(150) NULL,
        Notes NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_FP_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_FinancePayments_PONumber ON FinancePayments(PONumber);
    CREATE INDEX IX_FinancePayments_PaymentDate ON FinancePayments(PaymentDate);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'BankTransactions')
BEGIN
    CREATE TABLE BankTransactions (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        TransactionDate DATETIME2 NOT NULL,
        TransactionType NVARCHAR(50) NOT NULL,
        Direction NVARCHAR(20) NOT NULL CONSTRAINT DF_BT_Dir DEFAULT 'In',
        Amount DECIMAL(18,2) NOT NULL,
        BankName NVARCHAR(100) NOT NULL,
        ReferenceNumber NVARCHAR(100) NULL,
        Description NVARCHAR(500) NOT NULL,
        CreatedBy NVARCHAR(150) NOT NULL,
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        Notes NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_BT_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_BankTransactions_Date ON BankTransactions(TransactionDate DESC);
    CREATE INDEX IX_BankTransactions_BankName ON BankTransactions(BankName);
    CREATE INDEX IX_BankTransactions_Direction ON BankTransactions(Direction);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Expenses')
BEGIN
    CREATE TABLE Expenses (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ExpenseDate DATETIME2 NOT NULL,
        Category NVARCHAR(100) NOT NULL,
        Amount DECIMAL(18,2) NOT NULL,
        Title NVARCHAR(300) NOT NULL,
        Beneficiary NVARCHAR(200) NOT NULL,
        ReferenceNumber NVARCHAR(100) NULL,
        PaymentMethod NVARCHAR(50) NOT NULL CONSTRAINT DF_Exp_PayMethod DEFAULT 'Bank Transfer',
        CreatedBy NVARCHAR(150) NOT NULL,
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        Notes NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Exp_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_Expenses_Date ON Expenses(ExpenseDate DESC);
    CREATE INDEX IX_Expenses_Category ON Expenses(Category);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmployeeFinancialRecords')
BEGIN
    CREATE TABLE EmployeeFinancialRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_EmpFin_Users REFERENCES Users(Id) ON DELETE CASCADE,
        BasicSalary DECIMAL(18,2) NOT NULL CONSTRAINT DF_EFR_Basic DEFAULT 0,
        Allowances DECIMAL(18,2) NOT NULL CONSTRAINT DF_EFR_Allow DEFAULT 0,
        InsuranceDeductions DECIMAL(18,2) NOT NULL CONSTRAINT DF_EFR_Deduct DEFAULT 0,
        NetSalary DECIMAL(18,2) NOT NULL CONSTRAINT DF_EFR_Net DEFAULT 0,
        EffectiveFrom DATETIME2 NOT NULL CONSTRAINT DF_EFR_EffFrom DEFAULT GETUTCDATE(),
        PaymentMethod NVARCHAR(50) NOT NULL CONSTRAINT DF_EFR_PayMethod DEFAULT 'Bank Transfer',
        BankAccountNumber NVARCHAR(100) NULL,
        Notes NVARCHAR(500) NULL,
        UpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_EFR_UpdatedAt DEFAULT GETUTCDATE()
    );
    CREATE UNIQUE INDEX IX_EmployeeFinancialRecords_UserId ON EmployeeFinancialRecords(UserId);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmployeeLendings')
BEGIN
    CREATE TABLE EmployeeLendings (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_EmpLending_Users REFERENCES Users(Id) ON DELETE CASCADE,
        LendingAmount DECIMAL(18,2) NOT NULL,
        PaidAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_EL_Paid DEFAULT 0,
        RemainingAmount DECIMAL(18,2) NOT NULL,
        RequestDate DATETIME2 NOT NULL,
        ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_EL_Status DEFAULT 'معتمد',
        ApprovedBy NVARCHAR(150) NULL,
        Notes NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_EL_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_EmployeeLendings_UserId ON EmployeeLendings(UserId);
    CREATE INDEX IX_EmployeeLendings_RequestDate ON EmployeeLendings(RequestDate DESC);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AttendanceRecords')
BEGIN
    CREATE TABLE AttendanceRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_Attendance_Users REFERENCES Users(Id) ON DELETE CASCADE,
        Date DATETIME2 NOT NULL,
        Status NVARCHAR(50) NOT NULL CONSTRAINT DF_Att_Status DEFAULT 'Present',
        CheckInTime DATETIME2 NULL,
        CheckOutTime DATETIME2 NULL,
        Notes NVARCHAR(500) NULL
    );
    CREATE INDEX IX_AttendanceRecords_UserId ON AttendanceRecords(UserId);
    CREATE INDEX IX_AttendanceRecords_Date ON AttendanceRecords(Date DESC);
    CREATE UNIQUE INDEX IX_AttendanceRecords_UserDate ON AttendanceRecords(UserId, Date);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProjectCodes')
BEGIN
    CREATE TABLE ProjectCodes (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Code NVARCHAR(50) NOT NULL,
        ProjectName NVARCHAR(200) NOT NULL,
        ClientName NVARCHAR(200) NULL,
        StorageClientDestinationId INT NULL CONSTRAINT FK_ProjectCodes_Destination REFERENCES StorageClientDestinations(Id) ON DELETE SET NULL,
        Description NVARCHAR(500) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_ProjectCodes_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_ProjectCodes_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE UNIQUE INDEX IX_ProjectCodes_Code ON ProjectCodes(Code);
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ProjectCodeId')
BEGIN
    ALTER TABLE Transportation ADD ProjectCodeId INT NULL CONSTRAINT FK_Transportation_ProjectCode REFERENCES ProjectCodes(Id) ON DELETE SET NULL;
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ProjectCodeValue')
BEGIN
    ALTER TABLE Transportation ADD ProjectCodeValue NVARCHAR(50) NOT NULL CONSTRAINT DF_Transportation_ProjectCodeValue DEFAULT '';
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Suppliers')
BEGIN
    CREATE TABLE Suppliers (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        SupplierCode NVARCHAR(50) NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        PhoneNumber NVARCHAR(50) NULL,
        Email NVARCHAR(100) NULL,
        Address NVARCHAR(300) NULL,
        TaxNumber NVARCHAR(50) NULL,
        CommercialRegister NVARCHAR(50) NULL,
        ContactPerson NVARCHAR(100) NULL,
        Notes NVARCHAR(MAX) NULL,
        PrimaryMaterialName NVARCHAR(200) NULL,
        PrimaryMaterialType NVARCHAR(100) NULL,
        SourceDepartment NVARCHAR(50) NOT NULL CONSTRAINT DF_Suppliers_SourceDept DEFAULT 'FINANCE',
        RelatedLaboratoryReferenceNumber NVARCHAR(100) NULL,
        RelatedWarehouseImportNumber NVARCHAR(100) NULL,
        RegistrationDate DATETIME2 NOT NULL CONSTRAINT DF_Suppliers_RegDate DEFAULT GETUTCDATE(),
        TotalAmountOwed DECIMAL(18, 3) NOT NULL CONSTRAINT DF_Suppliers_Owed DEFAULT 0,
        TotalAmountPaid DECIMAL(18, 3) NOT NULL CONSTRAINT DF_Suppliers_Paid DEFAULT 0,
        RemainingBalance DECIMAL(18, 3) NOT NULL CONSTRAINT DF_Suppliers_Bal DEFAULT 0,
        LastPaymentDate DATETIME2 NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_Suppliers_Active DEFAULT 1,
        CreatedBy NVARCHAR(150) NOT NULL CONSTRAINT DF_Suppliers_CreatedBy DEFAULT '',
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Suppliers_CreatedAt DEFAULT GETUTCDATE(),
        UpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_Suppliers_UpdatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_Suppliers_SupplierCode ON Suppliers(SupplierCode);
    CREATE INDEX IX_Suppliers_Name ON Suppliers(Name);
END;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'SupplierId')
    ALTER TABLE PurchaseOrders ADD SupplierId INT NULL CONSTRAINT FK_PurchaseOrders_Suppliers REFERENCES Suppliers(Id) ON DELETE SET NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'MaterialName')
    ALTER TABLE PurchaseOrders ADD MaterialName NVARCHAR(200) NOT NULL CONSTRAINT DF_PO_MatName DEFAULT N'مواد خرسانية / ركام';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'Unit')
    ALTER TABLE PurchaseOrders ADD Unit NVARCHAR(50) NOT NULL CONSTRAINT DF_PO_Unit DEFAULT N'كجم';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'DeliveredQuantity')
    ALTER TABLE PurchaseOrders ADD DeliveredQuantity DECIMAL(18, 3) NOT NULL CONSTRAINT DF_PO_DeliveredQty DEFAULT 0;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'ExpectedDeliveryDate')
    ALTER TABLE PurchaseOrders ADD ExpectedDeliveryDate DATETIME2 NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('PurchaseOrders') AND name = 'Status')
    ALTER TABLE PurchaseOrders ADD Status NVARCHAR(50) NOT NULL CONSTRAINT DF_PO_Status DEFAULT N'نشط';

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Invoices')
BEGIN
    CREATE TABLE Invoices (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        InvoiceNumber NVARCHAR(50) NOT NULL,
        InvoiceDate DATETIME2 NOT NULL CONSTRAINT DF_Invoices_InvoiceDate DEFAULT GETUTCDATE(),
        ProjectCodeId INT NULL CONSTRAINT FK_Invoices_ProjectCodes REFERENCES ProjectCodes(Id) ON DELETE SET NULL,
        ProjectCodeValue NVARCHAR(50) NOT NULL CONSTRAINT DF_Invoices_ProjectCodeValue DEFAULT '',
        ProjectName NVARCHAR(200) NOT NULL CONSTRAINT DF_Invoices_ProjectName DEFAULT '',
        RelatedEntityType NVARCHAR(30) NOT NULL CONSTRAINT DF_Invoices_RelatedEntityType DEFAULT 'COMPANY',
        PurchaseOrderId INT NULL CONSTRAINT FK_Invoices_PurchaseOrders REFERENCES PurchaseOrders(Id) ON DELETE SET NULL,
        PONumber NVARCHAR(100) NULL,
        CompanyId INT NULL CONSTRAINT FK_Invoices_StorageClients REFERENCES StorageClients(Id) ON DELETE SET NULL,
        CompanyName NVARCHAR(200) NOT NULL CONSTRAINT DF_Invoices_CompanyName DEFAULT '',
        CompanyAddress NVARCHAR(300) NULL,
        CompanyTaxNumber NVARCHAR(50) NULL,
        CompanyPhone NVARCHAR(50) NULL,
        Subtotal DECIMAL(18, 3) NOT NULL CONSTRAINT DF_Invoices_Subtotal DEFAULT 0,
        TaxRate DECIMAL(5, 2) NOT NULL CONSTRAINT DF_Invoices_TaxRate DEFAULT 14.00,
        TaxAmount DECIMAL(18, 3) NOT NULL CONSTRAINT DF_Invoices_TaxAmount DEFAULT 0,
        DiscountAmount DECIMAL(18, 3) NOT NULL CONSTRAINT DF_Invoices_DiscountAmount DEFAULT 0,
        TotalAmount DECIMAL(18, 3) NOT NULL CONSTRAINT DF_Invoices_TotalAmount DEFAULT 0,
        Status NVARCHAR(30) NOT NULL CONSTRAINT DF_Invoices_Status DEFAULT 'ISSUED',
        IsPrinted BIT NOT NULL CONSTRAINT DF_Invoices_IsPrinted DEFAULT 0,
        PrintedAt DATETIME2 NULL,
        Notes NVARCHAR(MAX) NULL,
        CreatedBy NVARCHAR(150) NOT NULL CONSTRAINT DF_Invoices_CreatedBy DEFAULT '',
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Invoices_CreatedAt DEFAULT GETUTCDATE(),
        UpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_Invoices_UpdatedAt DEFAULT GETUTCDATE()
    );

    CREATE UNIQUE INDEX IX_Invoices_InvoiceNumber ON Invoices(InvoiceNumber);
    CREATE INDEX IX_Invoices_ProjectCodeId ON Invoices(ProjectCodeId);
    CREATE INDEX IX_Invoices_PurchaseOrderId ON Invoices(PurchaseOrderId);
    CREATE INDEX IX_Invoices_CompanyId ON Invoices(CompanyId);
    CREATE INDEX IX_Invoices_Status ON Invoices(Status);
    CREATE INDEX IX_Invoices_InvoiceDate ON Invoices(InvoiceDate);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InvoiceItems')
BEGIN
    CREATE TABLE InvoiceItems (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        InvoiceId INT NOT NULL CONSTRAINT FK_InvoiceItems_Invoices REFERENCES Invoices(Id) ON DELETE CASCADE,
        TransportationId INT NOT NULL CONSTRAINT FK_InvoiceItems_Transportation REFERENCES Transportation(Id),
        TransportationTransactionNumber INT NOT NULL CONSTRAINT DF_InvoiceItems_TxNum DEFAULT 0,
        WarehouseExportNumber NVARCHAR(100) NULL,
        ProductName NVARCHAR(200) NOT NULL,
        ReferenceNumber NVARCHAR(100) NULL,
        BatchNumber NVARCHAR(100) NULL,
        ProductionOrderNumber NVARCHAR(100) NULL,
        Quantity DECIMAL(18, 3) NOT NULL CONSTRAINT DF_InvoiceItems_Quantity DEFAULT 0,
        Unit NVARCHAR(50) NOT NULL CONSTRAINT DF_InvoiceItems_Unit DEFAULT N'كجم',
        UnitPrice DECIMAL(18, 3) NOT NULL CONSTRAINT DF_InvoiceItems_UnitPrice DEFAULT 0,
        LineTotal DECIMAL(18, 3) NOT NULL CONSTRAINT DF_InvoiceItems_LineTotal DEFAULT 0,
        Destination NVARCHAR(200) NULL,
        TransactionDate DATETIME2 NULL
    );

    CREATE INDEX IX_InvoiceItems_InvoiceId ON InvoiceItems(InvoiceId);
    CREATE INDEX IX_InvoiceItems_TransportationId ON InvoiceItems(TransportationId);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SupplierFinancialTransactions')
BEGIN
    CREATE TABLE SupplierFinancialTransactions (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        SupplierId INT NOT NULL CONSTRAINT FK_SupplierFin_Suppliers REFERENCES Suppliers(Id) ON DELETE CASCADE,
        TransactionType NVARCHAR(30) NOT NULL,
        Amount DECIMAL(18, 3) NOT NULL,
        TransactionDate DATETIME2 NOT NULL CONSTRAINT DF_SupplierFin_TxDate DEFAULT GETUTCDATE(),
        Description NVARCHAR(500) NOT NULL,
        ReferenceNumber NVARCHAR(100) NULL,
        InvoiceId INT NULL CONSTRAINT FK_SupplierFin_Invoices REFERENCES Invoices(Id) ON DELETE SET NULL,
        CreatedBy NVARCHAR(150) NOT NULL CONSTRAINT DF_SupplierFin_CreatedBy DEFAULT '',
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_SupplierFin_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_SupplierFin_SupplierId ON SupplierFinancialTransactions(SupplierId);
    CREATE INDEX IX_SupplierFin_Type ON SupplierFinancialTransactions(TransactionType);
    CREATE INDEX IX_SupplierFin_Date ON SupplierFinancialTransactions(TransactionDate);
END;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('SupplierFinancialTransactions') AND name = 'PaymentMethod')
    ALTER TABLE SupplierFinancialTransactions ADD PaymentMethod NVARCHAR(50) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('SupplierFinancialTransactions') AND name = 'Notes')
    ALTER TABLE SupplierFinancialTransactions ADD Notes NVARCHAR(MAX) NULL;

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SupplierMaterials')
BEGIN
    CREATE TABLE SupplierMaterials (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        SupplierId INT NOT NULL CONSTRAINT FK_SupplierMaterials_Suppliers REFERENCES Suppliers(Id) ON DELETE CASCADE,
        RawMaterialId INT NOT NULL CONSTRAINT FK_SupplierMaterials_RawMaterials REFERENCES RawMaterials(Id) ON DELETE CASCADE,
        MaterialCode NVARCHAR(100) NOT NULL,
        MaterialNameAr NVARCHAR(250) NOT NULL,
        MaterialNameEn NVARCHAR(250) NOT NULL,
        DisplayName NVARCHAR(500) NOT NULL,
        MaterialClassification NVARCHAR(50) NOT NULL,
        SuppliedCategoryAlias NVARCHAR(100) NOT NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_SupplierMaterials_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_SupplierMaterials_SupplierId ON SupplierMaterials(SupplierId);
    CREATE INDEX IX_SupplierMaterials_RawMaterialId ON SupplierMaterials(RawMaterialId);
END;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'SupplierId')
BEGIN
    ALTER TABLE LaboratoryRawMaterialReports ADD SupplierId INT NULL CONSTRAINT FK_LaboratoryRawMaterialReports_Suppliers REFERENCES Suppliers(Id) ON DELETE SET NULL;
    CREATE INDEX IX_LaboratoryRawMaterialReports_SupplierId ON LaboratoryRawMaterialReports(SupplierId);
END;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'ShippingPrice')
    ALTER TABLE Invoices ADD ShippingPrice DECIMAL(18, 3) NOT NULL CONSTRAINT DF_Invoices_ShippingPrice DEFAULT 0;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'SupplierId')
    ALTER TABLE Invoices ADD SupplierId INT NULL CONSTRAINT FK_Invoices_Suppliers REFERENCES Suppliers(Id) ON DELETE SET NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'SupplierName')
    ALTER TABLE Invoices ADD SupplierName NVARCHAR(200) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'MaterialName')
    ALTER TABLE Invoices ADD MaterialName NVARCHAR(200) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'OrderedQuantity')
    ALTER TABLE Invoices ADD OrderedQuantity DECIMAL(18, 3) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'InvoicedQuantity')
    ALTER TABLE Invoices ADD InvoicedQuantity DECIMAL(18, 3) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'PoUnitPrice')
    ALTER TABLE Invoices ADD PoUnitPrice DECIMAL(18, 3) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'InvoiceUnitPrice')
    ALTER TABLE Invoices ADD InvoiceUnitPrice DECIMAL(18, 3) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'PriceChangedBy')
    ALTER TABLE Invoices ADD PriceChangedBy NVARCHAR(150) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Invoices') AND name = 'PriceChangedAt')
    ALTER TABLE Invoices ADD PriceChangedAt DATETIME2 NULL;

IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InvoiceItems') AND name = 'TransportationId' AND is_nullable = 0)
BEGIN
    ALTER TABLE InvoiceItems ALTER COLUMN TransportationId INT NULL;
END;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InvoiceItems') AND name = 'PurchaseOrderId')
    ALTER TABLE InvoiceItems ADD PurchaseOrderId INT NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InvoiceItems') AND name = 'PONumber')
    ALTER TABLE InvoiceItems ADD PONumber NVARCHAR(100) NULL;

", cts.Token);

                    // Step 2: In a separate batch, normalize any legacy location rows now that columns exist
                    await db.Database.ExecuteSqlRawAsync(@"
UPDATE ChatMessages SET MessageType = 'LIVE_LOCATION', MessageText = '' WHERE LiveSessionId IS NOT NULL OR MessageType = 'LiveLocation' OR MessageText = 'Live Location';
UPDATE ChatMessages SET MessageType = 'LOCATION', MessageText = '' WHERE (MessageType = 'Location' OR MessageText = 'Shared Location') AND LiveSessionId IS NULL;
UPDATE ChatMessages SET Status = 'ACTIVE' WHERE MessageType = 'LIVE_LOCATION' AND (Status IS NULL OR Status = '');
UPDATE LiveLocationSessions SET Status = 'ACTIVE' WHERE (Status IS NULL OR Status = '') AND IsActive = 1;
UPDATE LiveLocationSessions SET Status = 'ENDED' WHERE (Status IS NULL OR Status = '') AND IsActive = 0;
", cts.Token);

                    // Step 3: High-performance indexes for ChatMessages
                    await db.Database.ExecuteSqlRawAsync(@"
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ChatMessages_Sender_SentAt' AND object_id = OBJECT_ID('ChatMessages'))
    CREATE INDEX IX_ChatMessages_Sender_SentAt ON ChatMessages(SenderId, SentAt DESC);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ChatMessages_Recipient_SentAt' AND object_id = OBJECT_ID('ChatMessages'))
    CREATE INDEX IX_ChatMessages_Recipient_SentAt ON ChatMessages(RecipientId, SentAt DESC);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ChatMessages_Unread_Acc' AND object_id = OBJECT_ID('ChatMessages'))
    CREATE INDEX IX_ChatMessages_Unread_Acc ON ChatMessages(SenderId, IsFromAccountant, IsReadByAccountant);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ChatMessages_Unread_User' AND object_id = OBJECT_ID('ChatMessages'))
    CREATE INDEX IX_ChatMessages_Unread_User ON ChatMessages(RecipientId, IsFromAccountant, IsReadByUser);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ChatMessages_LiveSessionId' AND object_id = OBJECT_ID('ChatMessages'))
    CREATE INDEX IX_ChatMessages_LiveSessionId ON ChatMessages(LiveSessionId);
", cts.Token);

                    // Step 4: Attendance department tables and columns
                    await db.Database.ExecuteSqlRawAsync(@"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AttendanceSubmissions')
BEGIN
    CREATE TABLE AttendanceSubmissions (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        AttendanceDate DATETIME2 NOT NULL,
        SubmittedByUserId UNIQUEIDENTIFIER NULL,
        SubmittedBy NVARCHAR(150) NOT NULL,
        SubmittedAt DATETIME2 NOT NULL CONSTRAINT DF_AttSub_SubmittedAt DEFAULT GETUTCDATE(),
        ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_AttSub_ApprovalStatus DEFAULT 'PENDING',
        ReviewedByUserId UNIQUEIDENTIFIER NULL,
        ReviewedBy NVARCHAR(150) NULL,
        ReviewedAt DATETIME2 NULL,
        RejectionReason NVARCHAR(1000) NULL,
        Notes NVARCHAR(1000) NULL,
        TotalEmployeesCount INT NOT NULL CONSTRAINT DF_AttSub_Total DEFAULT 0,
        PresentCount INT NOT NULL CONSTRAINT DF_AttSub_Present DEFAULT 0,
        AbsentCount INT NOT NULL CONSTRAINT DF_AttSub_Absent DEFAULT 0
    );
    CREATE INDEX IX_AttSub_Date ON AttendanceSubmissions(AttendanceDate);
    CREATE INDEX IX_AttSub_ApprovalStatus ON AttendanceSubmissions(ApprovalStatus);
    CREATE INDEX IX_AttSub_SubmittedAt ON AttendanceSubmissions(SubmittedAt DESC);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AttendanceAttachments')
BEGIN
    CREATE TABLE AttendanceAttachments (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        AttendanceSubmissionId INT NOT NULL CONSTRAINT FK_AttAtt_Sub REFERENCES AttendanceSubmissions(Id) ON DELETE CASCADE,
        FileName NVARCHAR(255) NOT NULL,
        OriginalFileName NVARCHAR(255) NOT NULL,
        FilePath NVARCHAR(500) NOT NULL,
        FileType NVARCHAR(100) NOT NULL,
        FileSize BIGINT NOT NULL CONSTRAINT DF_AttAtt_FileSize DEFAULT 0,
        UploadedAt DATETIME2 NOT NULL CONSTRAINT DF_AttAtt_UploadedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_AttAtt_SubId ON AttendanceAttachments(AttendanceSubmissionId);
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'AttendanceRecords')
BEGIN
    -- Drop foreign key constraint on Users if present to allow isolated fake records
    IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Attendance_Users')
        ALTER TABLE AttendanceRecords DROP CONSTRAINT FK_Attendance_Users;
    IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_AttRec_User')
        ALTER TABLE AttendanceRecords DROP CONSTRAINT FK_AttRec_User;
    IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_AttendanceRecords_Users_UserId')
        ALTER TABLE AttendanceRecords DROP CONSTRAINT FK_AttendanceRecords_Users_UserId;

    -- Make UserId nullable
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'UserId')
        ALTER TABLE AttendanceRecords ALTER COLUMN UserId UNIQUEIDENTIFIER NULL;

    -- Drop unique index on (UserId, Date) if exists so fake employees / nulls do not conflict
    IF EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'IX_AttendanceRecords_UserDate')
        DROP INDEX IX_AttendanceRecords_UserDate ON AttendanceRecords;
    IF EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'IX_AttRec_UserId_Date')
        DROP INDEX IX_AttRec_UserId_Date ON AttendanceRecords;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'EmployeeName')
        ALTER TABLE AttendanceRecords ADD EmployeeName NVARCHAR(150) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'EmployeeRole')
        ALTER TABLE AttendanceRecords ADD EmployeeRole NVARCHAR(100) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'IsTestData')
        ALTER TABLE AttendanceRecords ADD IsTestData BIT NOT NULL CONSTRAINT DF_AttRec_IsTest DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'WorkingHours')
    BEGIN
        ALTER TABLE AttendanceRecords ADD WorkingHours DECIMAL(5,2) NULL;
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'AttendanceSubmissionId')
    BEGIN
        ALTER TABLE AttendanceRecords ADD AttendanceSubmissionId INT NULL CONSTRAINT FK_AttRec_Sub REFERENCES AttendanceSubmissions(Id) ON DELETE CASCADE;
        CREATE INDEX IX_AttRec_SubId ON AttendanceRecords(AttendanceSubmissionId);
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'ApprovalStatus')
    BEGIN
        ALTER TABLE AttendanceRecords ADD ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_AttRec_ApprovalStatus DEFAULT 'PENDING';
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'RejectionReason')
    BEGIN
        ALTER TABLE AttendanceRecords ADD RejectionReason NVARCHAR(1000) NULL;
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'ReviewedBy')
    BEGIN
        ALTER TABLE AttendanceRecords ADD ReviewedBy NVARCHAR(150) NULL;
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'ReviewedByUserId')
    BEGIN
        ALTER TABLE AttendanceRecords ADD ReviewedByUserId UNIQUEIDENTIFIER NULL;
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'ReviewedAt')
    BEGIN
        ALTER TABLE AttendanceRecords ADD ReviewedAt DATETIME2 NULL;
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AttendanceRecords') AND name = 'CreatedAt')
    BEGIN
        ALTER TABLE AttendanceRecords ADD CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AttRec_CreatedAt DEFAULT GETUTCDATE();
    END
END
ELSE
BEGIN
    CREATE TABLE AttendanceRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId UNIQUEIDENTIFIER NULL,
        EmployeeName NVARCHAR(150) NULL,
        EmployeeRole NVARCHAR(100) NULL,
        IsTestData BIT NOT NULL CONSTRAINT DF_AttRec_IsTest2 DEFAULT 1,
        Date DATETIME2 NOT NULL,
        Status NVARCHAR(50) NOT NULL CONSTRAINT DF_AttRec_Status DEFAULT 'Present',
        CheckInTime DATETIME2 NULL,
        CheckOutTime DATETIME2 NULL,
        Notes NVARCHAR(500) NULL,
        AttendanceSubmissionId INT NULL CONSTRAINT FK_AttRec_Sub2 REFERENCES AttendanceSubmissions(Id) ON DELETE CASCADE,
        ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_AttRec_ApprovalStatus DEFAULT 'PENDING',
        RejectionReason NVARCHAR(1000) NULL,
        ReviewedBy NVARCHAR(150) NULL,
        ReviewedByUserId UNIQUEIDENTIFIER NULL,
        ReviewedAt DATETIME2 NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AttRec_CreatedAt2 DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_AttRec_UserId ON AttendanceRecords(UserId);
    CREATE INDEX IX_AttRec_Date ON AttendanceRecords(Date);
    CREATE INDEX IX_AttRec_SubId ON AttendanceRecords(AttendanceSubmissionId);
END

-- Laboratory Department Resilient Schema
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LaboratoryProductionSequences')
BEGIN
    CREATE TABLE LaboratoryProductionSequences (
        SequenceName NVARCHAR(50) NOT NULL PRIMARY KEY,
        NextValue INT NOT NULL CONSTRAINT DF_LabSeq_NextValue DEFAULT 1
    );
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LaboratoryUserSampleSequences')
BEGIN
    CREATE TABLE LaboratoryUserSampleSequences (
        UserId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        NextSampleNumber INT NOT NULL CONSTRAINT DF_LabUserSeq_Next DEFAULT 1,
        UpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_LabUserSeq_Updated DEFAULT GETUTCDATE()
    );
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'ProductionReferenceNumber')
BEGIN
    ALTER TABLE StorageOperations ADD ProductionReferenceNumber INT NULL;
    CREATE INDEX IX_StorageOperations_ProductionReferenceNumber ON StorageOperations(ProductionReferenceNumber);
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionWorkInProcess') AND name = 'ProductionReferenceNumber')
BEGIN
    ALTER TABLE ProductionWorkInProcess ADD ProductionReferenceNumber INT NULL;
    CREATE INDEX IX_ProductionWorkInProcess_ProductionReferenceNumber ON ProductionWorkInProcess(ProductionReferenceNumber);
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Transportation') AND name = 'ProductionReferenceNumber')
BEGIN
    ALTER TABLE Transportation ADD ProductionReferenceNumber INT NULL;
    CREATE INDEX IX_Transportation_ProductionReferenceNumber ON Transportation(ProductionReferenceNumber);
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'SampleCode')
BEGIN
    ALTER TABLE StorageOperations ADD SampleCode NVARCHAR(50) NULL;
    CREATE INDEX IX_StorageOperations_SampleCode ON StorageOperations(SampleCode);
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperations') AND name = 'SelectionMode')
BEGIN
    ALTER TABLE StorageOperations ADD SelectionMode NVARCHAR(50) NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LaboratoryRawMaterialReports')
BEGIN
    CREATE TABLE LaboratoryRawMaterialReports (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductionReferenceNumber INT NOT NULL,
        SampleNumber INT NOT NULL CONSTRAINT DF_LabRaw_SampleNumber DEFAULT 0,
        SampleCode NVARCHAR(50) NULL,
        MaterialClassification NVARCHAR(50) NOT NULL CONSTRAINT DF_LabRaw_MatClass DEFAULT 'MECHANICAL',
        SampleName NVARCHAR(250) NOT NULL CONSTRAINT DF_LabRaw_SampleName DEFAULT 'سيليكا باودر (Micro Silica Powder)',
        SampleDescription NVARCHAR(500) NULL,
        BatchNumber NVARCHAR(100) NULL,
        SampleReceivedDate DATETIME2 NULL,
        ReportIssueDate DATETIME2 NULL,
        LabManagerName NVARCHAR(150) NULL,
        LabManagerSignature NVARCHAR(150) NULL,
        LabManagerDate DATETIME2 NULL,
        ComplyStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_LabRaw_ComplyStatus DEFAULT 'COMPLY',
        LaboratorySection NVARCHAR(20) NOT NULL,
        AnalysisDateTime DATETIME2 NOT NULL,
        RawMaterialDescription NVARCHAR(250) NOT NULL,
        RawMaterialId INT NULL CONSTRAINT FK_LabRaw_RawMat REFERENCES RawMaterials(Id) ON DELETE SET NULL,
        SupplierName NVARCHAR(200) NULL,
        SourceTransportationId INT NULL CONSTRAINT FK_LabRaw_Trans REFERENCES Transportation(Id) ON DELETE SET NULL,
        TransportationTransactionNumber INT NULL,
        PurchaseOrderId INT NULL CONSTRAINT FK_LabRaw_PO REFERENCES PurchaseOrders(Id) ON DELETE SET NULL,
        PONumber NVARCHAR(100) NULL,
        ReceivedQuantity DECIMAL(18,3) NOT NULL,
        TestedMaterialWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_LabRaw_TestedWeight DEFAULT 0,
        QuantityConfirmationPath NVARCHAR(500) NULL,
        QuantityConfirmationFileName NVARCHAR(255) NULL,
        QuantityConfirmationFileType NVARCHAR(100) NULL,
        QuantityConfirmationFileSize BIGINT NOT NULL CONSTRAINT DF_LabRaw_QtyConfSize DEFAULT 0,
        AcceptedQuantity DECIMAL(18,3) NOT NULL,
        RejectedQuantity DECIMAL(18,3) NOT NULL,
        AnalysisResultsJson NVARCHAR(MAX) NULL,
        InspectionDecision NVARCHAR(50) NOT NULL,
        Notes NVARCHAR(MAX) NULL,
        AttachmentPath NVARCHAR(MAX) NULL,
        AttachmentFileName NVARCHAR(MAX) NULL,
        AttachmentFileType NVARCHAR(MAX) NULL,
        AttachmentFileSize BIGINT NOT NULL CONSTRAINT DF_LabRaw_AttSize DEFAULT 0,
        ResponsibleEmployee NVARCHAR(150) NOT NULL,
        ResponsibleUserId UNIQUEIDENTIFIER NULL,
        ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_LabRaw_ApprovalStatus DEFAULT 'PENDING',
        ReviewedBy NVARCHAR(150) NULL,
        ReviewedByUserId UNIQUEIDENTIFIER NULL,
        ReviewedAt DATETIME2 NULL,
        RejectionReason NVARCHAR(500) NULL,
        IsStorageReceived BIT NOT NULL CONSTRAINT DF_LabRaw_IsStorageReceived DEFAULT 0,
        StorageReceivedAt DATETIME2 NULL,
        StorageOperationId INT NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_LabRaw_CreatedAt DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(150) NOT NULL
    );
    CREATE INDEX IX_LaboratoryRawMaterialReports_ProductionReferenceNumber ON LaboratoryRawMaterialReports(ProductionReferenceNumber);
    CREATE UNIQUE INDEX IX_LaboratoryRawMaterialReports_ResponsibleUserId_SampleNumber ON LaboratoryRawMaterialReports(ResponsibleUserId, SampleNumber) WHERE ResponsibleUserId IS NOT NULL AND SampleNumber > 0;
    CREATE INDEX IX_LaboratoryRawMaterialReports_SampleNumber ON LaboratoryRawMaterialReports(SampleNumber);
    CREATE INDEX IX_LaboratoryRawMaterialReports_BatchNumber ON LaboratoryRawMaterialReports(BatchNumber);
    CREATE INDEX IX_LaboratoryRawMaterialReports_ComplyStatus ON LaboratoryRawMaterialReports(ComplyStatus);
    CREATE INDEX IX_LaboratoryRawMaterialReports_LaboratorySection ON LaboratoryRawMaterialReports(LaboratorySection);
    CREATE INDEX IX_LaboratoryRawMaterialReports_ApprovalStatus ON LaboratoryRawMaterialReports(ApprovalStatus);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'SampleNumber')
        ALTER TABLE LaboratoryRawMaterialReports ADD SampleNumber INT NOT NULL CONSTRAINT DF_LabRaw_SampleNumber DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'SampleName')
        ALTER TABLE LaboratoryRawMaterialReports ADD SampleName NVARCHAR(250) NOT NULL CONSTRAINT DF_LabRaw_SampleName DEFAULT 'سيليكا باودر (Micro Silica Powder)';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'SampleDescription')
        ALTER TABLE LaboratoryRawMaterialReports ADD SampleDescription NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'BatchNumber')
        ALTER TABLE LaboratoryRawMaterialReports ADD BatchNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'SampleReceivedDate')
        ALTER TABLE LaboratoryRawMaterialReports ADD SampleReceivedDate DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'ReportIssueDate')
        ALTER TABLE LaboratoryRawMaterialReports ADD ReportIssueDate DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'LabManagerName')
        ALTER TABLE LaboratoryRawMaterialReports ADD LabManagerName NVARCHAR(150) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'LabManagerSignature')
        ALTER TABLE LaboratoryRawMaterialReports ADD LabManagerSignature NVARCHAR(150) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'LabManagerDate')
        ALTER TABLE LaboratoryRawMaterialReports ADD LabManagerDate DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'ComplyStatus')
        ALTER TABLE LaboratoryRawMaterialReports ADD ComplyStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_LabRaw_ComplyStatus DEFAULT 'COMPLY';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'SampleCode')
        ALTER TABLE LaboratoryRawMaterialReports ADD SampleCode NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'MaterialClassification')
        ALTER TABLE LaboratoryRawMaterialReports ADD MaterialClassification NVARCHAR(50) NOT NULL CONSTRAINT DF_LabRaw_MaterialClassification DEFAULT 'MECHANICAL';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'TestedMaterialWeight')
        ALTER TABLE LaboratoryRawMaterialReports ADD TestedMaterialWeight DECIMAL(18,3) NOT NULL CONSTRAINT DF_LabRaw_TestedWeight DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'QuantityConfirmationPath')
        ALTER TABLE LaboratoryRawMaterialReports ADD QuantityConfirmationPath NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'QuantityConfirmationFileName')
        ALTER TABLE LaboratoryRawMaterialReports ADD QuantityConfirmationFileName NVARCHAR(255) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'QuantityConfirmationFileType')
        ALTER TABLE LaboratoryRawMaterialReports ADD QuantityConfirmationFileType NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'QuantityConfirmationFileSize')
        ALTER TABLE LaboratoryRawMaterialReports ADD QuantityConfirmationFileSize BIGINT NOT NULL CONSTRAINT DF_LabRaw_QtyConfSize DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'Unit')
        ALTER TABLE LaboratoryRawMaterialReports ADD Unit NVARCHAR(50) NOT NULL CONSTRAINT DF_LabRaw_Unit DEFAULT N'كجم';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'PhysicalInspectionStatus')
        ALTER TABLE LaboratoryRawMaterialReports ADD PhysicalInspectionStatus NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'PhysicalInspectedBy')
        ALTER TABLE LaboratoryRawMaterialReports ADD PhysicalInspectedBy NVARCHAR(150) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'PhysicalInspectedAt')
        ALTER TABLE LaboratoryRawMaterialReports ADD PhysicalInspectedAt DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'PhysicalNotes')
        ALTER TABLE LaboratoryRawMaterialReports ADD PhysicalNotes NVARCHAR(MAX) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'ChemicalInspectionStatus')
        ALTER TABLE LaboratoryRawMaterialReports ADD ChemicalInspectionStatus NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'ChemicalInspectedBy')
        ALTER TABLE LaboratoryRawMaterialReports ADD ChemicalInspectedBy NVARCHAR(150) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'ChemicalInspectedAt')
        ALTER TABLE LaboratoryRawMaterialReports ADD ChemicalInspectedAt DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'ChemicalNotes')
        ALTER TABLE LaboratoryRawMaterialReports ADD ChemicalNotes NVARCHAR(MAX) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'ChemicalResultsJson')
        ALTER TABLE LaboratoryRawMaterialReports ADD ChemicalResultsJson NVARCHAR(MAX) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'OverallStatus')
        ALTER TABLE LaboratoryRawMaterialReports ADD OverallStatus NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND name = 'DF_LabRaw_AttSize')
        ALTER TABLE LaboratoryRawMaterialReports ADD CONSTRAINT DF_LabRaw_AttSize DEFAULT 0 FOR AttachmentFileSize;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_LaboratoryRawMaterialReports_ResponsibleUserId_SampleNumber')
    BEGIN
        CREATE UNIQUE INDEX IX_LaboratoryRawMaterialReports_ResponsibleUserId_SampleNumber 
        ON LaboratoryRawMaterialReports(ResponsibleUserId, SampleNumber) 
        WHERE ResponsibleUserId IS NOT NULL AND SampleNumber > 0;
    END
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LaboratoryInProcessReports')
BEGIN
    CREATE TABLE LaboratoryInProcessReports (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductionReferenceNumber INT NOT NULL,
        RawMaterialReportId INT NULL CONSTRAINT FK_LabInProc_RawReport REFERENCES LaboratoryRawMaterialReports(Id) ON DELETE SET NULL,
        ProductionBatchNumber NVARCHAR(100) NOT NULL,
        ProductionWorkInProcessId INT NULL CONSTRAINT FK_LabInProc_WIP REFERENCES ProductionWorkInProcess(Id) ON DELETE SET NULL,
        LaboratorySection NVARCHAR(20) NOT NULL,
        ProductName NVARCHAR(200) NOT NULL,
        TestDateTime DATETIME2 NOT NULL,
        ProductionStage NVARCHAR(100) NOT NULL,
        AnalysisResultsJson NVARCHAR(MAX) NULL,
        SpecificationCriteria NVARCHAR(MAX) NULL,
        InspectionDecision NVARCHAR(50) NOT NULL,
        Notes NVARCHAR(MAX) NULL,
        AttachmentPath NVARCHAR(MAX) NULL,
        AttachmentFileName NVARCHAR(MAX) NULL,
        AttachmentFileType NVARCHAR(MAX) NULL,
        AttachmentFileSize BIGINT NOT NULL CONSTRAINT DF_LabInProc_AttSize DEFAULT 0,
        ResponsibleEmployee NVARCHAR(150) NOT NULL,
        ResponsibleUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_LabInProc_CreatedAt DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(150) NOT NULL
    );
    CREATE INDEX IX_LaboratoryInProcessReports_ProductionReferenceNumber ON LaboratoryInProcessReports(ProductionReferenceNumber);
    CREATE INDEX IX_LaboratoryInProcessReports_LaboratorySection ON LaboratoryInProcessReports(LaboratorySection);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryInProcessReports') AND name = 'SampleCode')
        ALTER TABLE LaboratoryInProcessReports ADD SampleCode NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryInProcessReports') AND name = 'SampleNumber')
        ALTER TABLE LaboratoryInProcessReports ADD SampleNumber INT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LaboratoryFinalConformityCertificates')
BEGIN
    CREATE TABLE LaboratoryFinalConformityCertificates (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        CertificateNumber NVARCHAR(50) NOT NULL,
        ProductionReferenceNumber INT NOT NULL,
        RawMaterialReportId INT NULL CONSTRAINT FK_LabCert_RawReport REFERENCES LaboratoryRawMaterialReports(Id) ON DELETE SET NULL,
        LaboratorySection NVARCHAR(20) NOT NULL,
        FinalProductName NVARCHAR(200) NOT NULL,
        ActualFinalProductQuantity DECIMAL(18,3) NOT NULL,
        QuantityUnit NVARCHAR(50) NOT NULL CONSTRAINT DF_LabCert_QtyUnit DEFAULT N'كجم',
        ProductionBatchNumber NVARCHAR(100) NOT NULL,
        ProductionWorkInProcessId INT NULL CONSTRAINT FK_LabCert_WIP REFERENCES ProductionWorkInProcess(Id) ON DELETE SET NULL,
        ProductionCompletionDateTime DATETIME2 NOT NULL,
        ActualRawMaterialInputQuantity DECIMAL(18,3) NOT NULL,
        CalculatedDifference DECIMAL(18,3) NOT NULL,
        ActualMeasuredWaste DECIMAL(18,3) NULL,
        WasteClassification NVARCHAR(50) NOT NULL CONSTRAINT DF_LabCert_WasteClass DEFAULT 'ORDINARY_WASTE',
        ConformityDecision NVARCHAR(50) NOT NULL,
        NonConformityAction NVARCHAR(50) NULL,
        ClassifiedProductType NVARCHAR(100) NULL,
        ReworkInstructions NVARCHAR(MAX) NULL,
        SpecificationResultsJson NVARCHAR(MAX) NULL,
        Observations NVARCHAR(MAX) NULL,
        AttachmentPath NVARCHAR(MAX) NULL,
        AttachmentFileName NVARCHAR(MAX) NULL,
        AttachmentFileType NVARCHAR(MAX) NULL,
        AttachmentFileSize BIGINT NOT NULL CONSTRAINT DF_LabCert_AttSize DEFAULT 0,
        ResponsibleEmployee NVARCHAR(150) NOT NULL,
        ResponsibleUserId UNIQUEIDENTIFIER NULL,
        ApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_LabCert_ApprovalStatus DEFAULT 'PENDING',
        ReviewedBy NVARCHAR(150) NULL,
        ReviewedByUserId UNIQUEIDENTIFIER NULL,
        ReviewedAt DATETIME2 NULL,
        RejectionReason NVARCHAR(500) NULL,
        IsStoragePosted BIT NOT NULL CONSTRAINT DF_LabCert_IsStoragePosted DEFAULT 0,
        StoragePostedAt DATETIME2 NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_LabCert_CreatedAt DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(150) NOT NULL
    );
    CREATE UNIQUE INDEX IX_LaboratoryFinalConformityCertificates_CertificateNumber ON LaboratoryFinalConformityCertificates(CertificateNumber);
    CREATE INDEX IX_LaboratoryFinalConformityCertificates_ProductionReferenceNumber ON LaboratoryFinalConformityCertificates(ProductionReferenceNumber);
    CREATE INDEX IX_LaboratoryFinalConformityCertificates_LaboratorySection ON LaboratoryFinalConformityCertificates(LaboratorySection);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'SampleCode')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD SampleCode NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'SampleNumber')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD SampleNumber INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ProductionProcessId')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ProductionProcessId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ProductionProcessNumber')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ProductionProcessNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ProductionFinishedProductId')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ProductionFinishedProductId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ManufactureNumber')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ManufactureNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ProductionOrderId')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ProductionOrderId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ProductionOrderNumber')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ProductionOrderNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'TargetQuantity')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD TargetQuantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_LFC_TargetQty DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'AssociatedReferenceNumbers')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD AssociatedReferenceNumbers NVARCHAR(500) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'QualityParametersJson')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD QualityParametersJson NVARCHAR(MAX) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'CorrectiveAction')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD CorrectiveAction NVARCHAR(1000) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'PhysicalApprovalStatus')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD PhysicalApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_LabCert_PhysStatus DEFAULT 'PENDING';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'PhysicalApprovedBy')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD PhysicalApprovedBy NVARCHAR(150) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'PhysicalApprovedByUserId')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD PhysicalApprovedByUserId UNIQUEIDENTIFIER NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'PhysicalApprovedAt')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD PhysicalApprovedAt DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'PhysicalNotes')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD PhysicalNotes NVARCHAR(MAX) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'PhysicalTestResults')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD PhysicalTestResults NVARCHAR(MAX) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ChemicalApprovalStatus')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ChemicalApprovalStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_LabCert_ChemStatus DEFAULT 'PENDING';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ChemicalApprovedBy')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ChemicalApprovedBy NVARCHAR(150) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ChemicalApprovedByUserId')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ChemicalApprovedByUserId UNIQUEIDENTIFIER NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ChemicalApprovedAt')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ChemicalApprovedAt DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ChemicalNotes')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ChemicalNotes NVARCHAR(MAX) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'ChemicalTestResults')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD ChemicalTestResults NVARCHAR(MAX) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND name = 'OverallStatus')
        ALTER TABLE LaboratoryFinalConformityCertificates ADD OverallStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_LabCert_OverallStatus DEFAULT 'PENDING_PHYSICAL';

    -- Historical backfill for existing approved certificates
    EXEC(N'UPDATE LaboratoryFinalConformityCertificates
    SET PhysicalApprovalStatus = ''APPROVED'',
        ChemicalApprovalStatus = ''APPROVED'',
        OverallStatus = ''APPROVED''
    WHERE ApprovalStatus = ''APPROVED'' AND (PhysicalApprovalStatus = ''PENDING'' OR PhysicalApprovalStatus IS NULL);');
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseBatches')
BEGIN
    CREATE TABLE WarehouseBatches (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        LaboratoryReportId INT NOT NULL CONSTRAINT FK_WarehouseBatches_LabReport REFERENCES LaboratoryRawMaterialReports(Id),
        ProductionReferenceNumber INT NOT NULL,
        SampleCode NVARCHAR(50) NOT NULL,
        BatchNumber NVARCHAR(100) NOT NULL,
        RawMaterialId INT NOT NULL CONSTRAINT FK_WarehouseBatches_RawMaterial REFERENCES RawMaterials(Id),
        MaterialName NVARCHAR(250) NOT NULL,
        MaterialClassification NVARCHAR(50) NOT NULL CONSTRAINT DF_WarehouseBatches_MatClass DEFAULT 'MECHANICAL',
        SupplierName NVARCHAR(200) NULL,
        StorageLocationId INT NOT NULL CONSTRAINT FK_WarehouseBatches_Location REFERENCES StorageLocations(Id),
        InitialQuantity DECIMAL(18,3) NOT NULL,
        CurrentQuantity DECIMAL(18,3) NOT NULL,
        StorageOperationId INT NULL CONSTRAINT FK_WarehouseBatches_StorageOp REFERENCES StorageOperations(Id) ON DELETE SET NULL,
        StorageOperationItemId INT NULL CONSTRAINT FK_WarehouseBatches_StorageOpItem REFERENCES StorageOperationItems(Id) ON DELETE SET NULL,
        ImportDate DATETIME2 NOT NULL,
        Status NVARCHAR(50) NOT NULL CONSTRAINT DF_WarehouseBatches_Status DEFAULT 'PENDING',
        IsActive BIT NOT NULL CONSTRAINT DF_WarehouseBatches_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseBatches_CreatedAt DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(150) NULL,
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        Notes NVARCHAR(1000) NULL
    );
    CREATE UNIQUE INDEX IX_WarehouseBatches_BatchNumber ON WarehouseBatches(BatchNumber);
    CREATE INDEX IX_WarehouseBatches_SampleCode ON WarehouseBatches(SampleCode);
    CREATE INDEX IX_WarehouseBatches_ProductionReferenceNumber ON WarehouseBatches(ProductionReferenceNumber);
    CREATE INDEX IX_WarehouseBatches_LaboratoryReportId ON WarehouseBatches(LaboratoryReportId);
    CREATE INDEX IX_WarehouseBatches_StorageLocationId ON WarehouseBatches(StorageLocationId);
    CREATE INDEX IX_WarehouseBatches_RawMaterialId ON WarehouseBatches(RawMaterialId);
    CREATE INDEX IX_WarehouseBatches_Status ON WarehouseBatches(Status);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseEquipment')
BEGIN
    CREATE TABLE WarehouseEquipment (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        EquipmentName NVARCHAR(200) NOT NULL,
        Description NVARCHAR(1000) NULL,
        Notes NVARCHAR(1000) NULL,
        Status NVARCHAR(30) NOT NULL CONSTRAINT DF_WarehouseEquipment_Status DEFAULT 'Available',
        CurrentHolderUserId UNIQUEIDENTIFIER NULL,
        CurrentHolderName NVARCHAR(150) NULL,
        LentAt DATETIME2 NULL,
        ActiveLendingRecordId INT NULL,
        CreatedBy NVARCHAR(150) NOT NULL DEFAULT '',
        ClientRequestId NVARCHAR(64) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseEquipment_CreatedAt DEFAULT GETUTCDATE(),
        UpdatedAt DATETIME2 NULL
    );
    CREATE INDEX IX_WarehouseEquipment_Status ON WarehouseEquipment(Status);
    CREATE INDEX IX_WarehouseEquipment_EquipmentName ON WarehouseEquipment(EquipmentName);
    CREATE UNIQUE INDEX IX_WarehouseEquipment_ClientRequestId ON WarehouseEquipment(ClientRequestId) WHERE ClientRequestId IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseEquipment') AND name = 'ClientRequestId')
BEGIN
    ALTER TABLE WarehouseEquipment ADD ClientRequestId NVARCHAR(64) NULL;
    CREATE UNIQUE INDEX IX_WarehouseEquipment_ClientRequestId ON WarehouseEquipment(ClientRequestId) WHERE ClientRequestId IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'RevokedTokens')
BEGIN
    CREATE TABLE RevokedTokens (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        TokenKey NVARCHAR(128) NOT NULL,
        UserId UNIQUEIDENTIFIER NOT NULL,
        ExpiresAt DATETIME2 NOT NULL,
        RevokedAt DATETIME2 NOT NULL CONSTRAINT DF_RevokedTokens_RevokedAt DEFAULT GETUTCDATE()
    );
    CREATE UNIQUE INDEX IX_RevokedTokens_TokenKey ON RevokedTokens(TokenKey);
    CREATE INDEX IX_RevokedTokens_ExpiresAt ON RevokedTokens(ExpiresAt);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseEquipmentLendingRecords')
BEGIN
    CREATE TABLE WarehouseEquipmentLendingRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        EquipmentId INT NOT NULL CONSTRAINT FK_WarehouseEquipmentLendingRecords_Equipment REFERENCES WarehouseEquipment(Id) ON DELETE CASCADE,
        EmployeeUserId UNIQUEIDENTIFIER NOT NULL,
        EmployeeName NVARCHAR(150) NOT NULL,
        EmployeeUsername NVARCHAR(100) NULL,
        EmployeeDepartment NVARCHAR(100) NULL,
        LentAt DATETIME2 NOT NULL,
        LendingNotes NVARCHAR(1000) NULL,
        LentBy NVARCHAR(150) NOT NULL DEFAULT '',
        IsReturned BIT NOT NULL CONSTRAINT DF_WarehouseEquipmentLending_IsReturned DEFAULT 0,
        ReturnedAt DATETIME2 NULL,
        ReturnNotes NVARCHAR(1000) NULL,
        ReturnedBy NVARCHAR(150) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseEquipmentLending_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WarehouseEquipmentLendingRecords_EquipmentId ON WarehouseEquipmentLendingRecords(EquipmentId);
    CREATE INDEX IX_WarehouseEquipmentLendingRecords_EmployeeUserId ON WarehouseEquipmentLendingRecords(EmployeeUserId);
    CREATE INDEX IX_WarehouseEquipmentLendingRecords_IsReturned ON WarehouseEquipmentLendingRecords(IsReturned);
    CREATE INDEX IX_WarehouseEquipmentLendingRecords_LentAt ON WarehouseEquipmentLendingRecords(LentAt);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CustodyAccounts')
BEGIN
    CREATE TABLE CustodyAccounts (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        SectionType NVARCHAR(40) NOT NULL,
        OwnerName NVARCHAR(150) NOT NULL,
        NormalizedOwnerName NVARCHAR(150) NOT NULL,
        IsSystemDefault BIT NOT NULL CONSTRAINT DF_CustodyAccounts_IsSystemDefault DEFAULT 0,
        CreatedBy NVARCHAR(150) NOT NULL DEFAULT N'',
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_CustodyAccounts_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE UNIQUE INDEX IX_CustodyAccounts_SectionType_NormalizedOwnerName ON CustodyAccounts(SectionType, NormalizedOwnerName);
    CREATE INDEX IX_CustodyAccounts_SectionType ON CustodyAccounts(SectionType);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CustodyTransactions')
BEGIN
    CREATE TABLE CustodyTransactions (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        CustodyAccountId INT NOT NULL CONSTRAINT FK_CustodyTransactions_CustodyAccounts_CustodyAccountId REFERENCES CustodyAccounts(Id) ON DELETE NO ACTION,
        SectionType NVARCHAR(40) NOT NULL,
        TransactionDateTime DATETIME2 NOT NULL,
        RecipientNumber NVARCHAR(100) NULL,
        Description NVARCHAR(500) NOT NULL,
        Amount DECIMAL(18,2) NOT NULL,
        Currency NVARCHAR(10) NOT NULL CONSTRAINT DF_CustodyTransactions_Currency DEFAULT N'EGP',
        Beneficiary NVARCHAR(200) NOT NULL,
        PaymentMethod NVARCHAR(40) NOT NULL,
        Notes NVARCHAR(1000) NULL,
        ClientRequestId NVARCHAR(64) NULL,
        CreatedBy NVARCHAR(150) NOT NULL DEFAULT N'',
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_CustodyTransactions_CreatedAt DEFAULT GETUTCDATE(),
        UpdatedBy NVARCHAR(150) NULL,
        UpdatedByUserId UNIQUEIDENTIFIER NULL,
        UpdatedAt DATETIME2 NULL
    );
    CREATE INDEX IX_CustodyTransactions_CustodyAccountId_TransactionDateTime ON CustodyTransactions(CustodyAccountId, TransactionDateTime);
    CREATE INDEX IX_CustodyTransactions_SectionType ON CustodyTransactions(SectionType);
    CREATE UNIQUE INDEX IX_CustodyTransactions_ClientRequestId ON CustodyTransactions(ClientRequestId) WHERE [ClientRequestId] IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseStoreItems')
BEGIN
    CREATE TABLE WarehouseStoreItems (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        StoreType NVARCHAR(30) NOT NULL,
        ImportKey NVARCHAR(120) NULL,
        ItemName NVARCHAR(250) NOT NULL,
        NormalizedItemName NVARCHAR(250) NOT NULL,
        Description NVARCHAR(1000) NULL,
        TotalQuantity DECIMAL(18,2) NOT NULL DEFAULT 0,
        BorrowedQuantity DECIMAL(18,2) NOT NULL CONSTRAINT DF_WarehouseStoreItems_BorrowedQuantity DEFAULT 0,
        IssuedQuantity DECIMAL(18,2) NOT NULL DEFAULT 0,
        Unit NVARCHAR(40) NOT NULL CONSTRAINT DF_WarehouseStoreItems_Unit DEFAULT N'قطعة',
        Notes NVARCHAR(1000) NULL,
        ClientRequestId NVARCHAR(64) NULL,
        IsInitialSeed BIT NOT NULL CONSTRAINT DF_WarehouseStoreItems_IsInitialSeed DEFAULT 0,
        CreatedBy NVARCHAR(150) NOT NULL DEFAULT N'',
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseStoreItems_CreatedAt DEFAULT GETUTCDATE(),
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(150) NULL
    );
    CREATE INDEX IX_WarehouseStoreItems_StoreType ON WarehouseStoreItems(StoreType);
    CREATE INDEX IX_WarehouseStoreItems_StoreType_NormalizedItemName ON WarehouseStoreItems(StoreType, NormalizedItemName);
    CREATE UNIQUE INDEX IX_WarehouseStoreItems_StoreType_ImportKey ON WarehouseStoreItems(StoreType, ImportKey) WHERE [ImportKey] IS NOT NULL;
    CREATE UNIQUE INDEX IX_WarehouseStoreItems_ClientRequestId ON WarehouseStoreItems(ClientRequestId) WHERE [ClientRequestId] IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseStoreIssueRecords')
BEGIN
    CREATE TABLE WarehouseStoreIssueRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        StoreItemId INT NOT NULL CONSTRAINT FK_WarehouseStoreIssueRecords_Item REFERENCES WarehouseStoreItems(Id) ON DELETE NO ACTION,
        StoreType NVARCHAR(30) NOT NULL,
        IssueType NVARCHAR(30) NOT NULL CONSTRAINT DF_WarehouseStoreIssueRecords_IssueType DEFAULT N'PERMANENT',
        ItemNameSnapshot NVARCHAR(250) NOT NULL,
        UnitSnapshot NVARCHAR(40) NOT NULL,
        EmployeeUserId UNIQUEIDENTIFIER NOT NULL,
        EmployeeName NVARCHAR(150) NOT NULL,
        EmployeeUsername NVARCHAR(100) NULL,
        EmployeeDepartment NVARCHAR(100) NULL,
        QuantityIssued DECIMAL(18,2) NOT NULL,
        ReturnedQuantity DECIMAL(18,2) NOT NULL CONSTRAINT DF_WarehouseStoreIssueRecords_ReturnedQuantity DEFAULT 0,
        IssuedAt DATETIME2 NOT NULL,
        ExpectedReturnDate DATETIME2 NULL,
        ActualReturnAt DATETIME2 NULL,
        ReturnNotes NVARCHAR(1000) NULL,
        Status NVARCHAR(40) NOT NULL CONSTRAINT DF_WarehouseStoreIssueRecords_Status DEFAULT N'PERMANENTLY_ISSUED',
        Purpose NVARCHAR(500) NOT NULL,
        Notes NVARCHAR(1000) NULL,
        ClientRequestId NVARCHAR(64) NULL,
        IssuedBy NVARCHAR(150) NOT NULL DEFAULT N'',
        IssuedByUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseStoreIssueRecords_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WarehouseStoreIssueRecords_StoreType_IssuedAt ON WarehouseStoreIssueRecords(StoreType, IssuedAt);
    CREATE INDEX IX_WarehouseStoreIssueRecords_StoreItemId ON WarehouseStoreIssueRecords(StoreItemId);
    CREATE INDEX IX_WarehouseStoreIssueRecords_EmployeeUserId ON WarehouseStoreIssueRecords(EmployeeUserId);
    CREATE UNIQUE INDEX IX_WarehouseStoreIssueRecords_ClientRequestId ON WarehouseStoreIssueRecords(ClientRequestId) WHERE [ClientRequestId] IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseStoreAdjustmentRecords')
BEGIN
    CREATE TABLE WarehouseStoreAdjustmentRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        StoreItemId INT NOT NULL CONSTRAINT FK_WarehouseStoreAdjustmentRecords_Item REFERENCES WarehouseStoreItems(Id) ON DELETE NO ACTION,
        StoreType NVARCHAR(30) NOT NULL,
        ItemNameSnapshot NVARCHAR(250) NOT NULL,
        UnitSnapshot NVARCHAR(40) NOT NULL,
        AdjustmentType NVARCHAR(50) NOT NULL,
        Quantity DECIMAL(18,2) NOT NULL,
        QuantityDelta DECIMAL(18,2) NOT NULL,
        PreviousTotalQuantity DECIMAL(18,2) NOT NULL,
        NewTotalQuantity DECIMAL(18,2) NOT NULL,
        AdjustmentAt DATETIME2 NOT NULL,
        Reason NVARCHAR(500) NOT NULL,
        ResponsibleEmployeeUserId UNIQUEIDENTIFIER NULL,
        ResponsibleEmployeeName NVARCHAR(150) NOT NULL,
        ClientRequestId NVARCHAR(64) NULL,
        RecordedBy NVARCHAR(150) NOT NULL DEFAULT N'',
        RecordedByUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseStoreAdjustmentRecords_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WarehouseStoreAdjustmentRecords_StoreType_AdjustmentAt ON WarehouseStoreAdjustmentRecords(StoreType, AdjustmentAt);
    CREATE INDEX IX_WarehouseStoreAdjustmentRecords_StoreItemId ON WarehouseStoreAdjustmentRecords(StoreItemId);
    CREATE UNIQUE INDEX IX_WarehouseStoreAdjustmentRecords_ClientRequestId ON WarehouseStoreAdjustmentRecords(ClientRequestId) WHERE [ClientRequestId] IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreItems') AND name = 'BorrowedQuantity')
    ALTER TABLE WarehouseStoreItems ADD BorrowedQuantity DECIMAL(18,2) NOT NULL CONSTRAINT DF_WarehouseStoreItems_BorrowedQuantity2 DEFAULT 0;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreIssueRecords') AND name = 'IssueType')
    ALTER TABLE WarehouseStoreIssueRecords ADD IssueType NVARCHAR(30) NOT NULL CONSTRAINT DF_WarehouseStoreIssueRecords_IssueType2 DEFAULT N'PERMANENT';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreIssueRecords') AND name = 'ReturnedQuantity')
    ALTER TABLE WarehouseStoreIssueRecords ADD ReturnedQuantity DECIMAL(18,2) NOT NULL CONSTRAINT DF_WarehouseStoreIssueRecords_ReturnedQuantity2 DEFAULT 0;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreIssueRecords') AND name = 'ExpectedReturnDate')
    ALTER TABLE WarehouseStoreIssueRecords ADD ExpectedReturnDate DATETIME2 NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreIssueRecords') AND name = 'ActualReturnAt')
    ALTER TABLE WarehouseStoreIssueRecords ADD ActualReturnAt DATETIME2 NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreIssueRecords') AND name = 'ReturnNotes')
    ALTER TABLE WarehouseStoreIssueRecords ADD ReturnNotes NVARCHAR(1000) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreIssueRecords') AND name = 'Status')
    ALTER TABLE WarehouseStoreIssueRecords ADD Status NVARCHAR(40) NOT NULL CONSTRAINT DF_WarehouseStoreIssueRecords_Status2 DEFAULT N'PERMANENTLY_ISSUED';

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseStoreReturnRecords')
BEGIN
    CREATE TABLE WarehouseStoreReturnRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        IssueRecordId INT NOT NULL CONSTRAINT FK_WarehouseStoreReturnRecords_Issue REFERENCES WarehouseStoreIssueRecords(Id) ON DELETE NO ACTION,
        StoreItemId INT NOT NULL CONSTRAINT FK_WarehouseStoreReturnRecords_Item REFERENCES WarehouseStoreItems(Id) ON DELETE NO ACTION,
        StoreType NVARCHAR(30) NOT NULL,
        ReturnedQuantity DECIMAL(18,2) NOT NULL,
        ReturnedAt DATETIME2 NOT NULL,
        Notes NVARCHAR(1000) NULL,
        ClientRequestId NVARCHAR(64) NULL,
        RecordedBy NVARCHAR(150) NOT NULL DEFAULT N'',
        RecordedByUserId UNIQUEIDENTIFIER NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseStoreReturnRecords_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WarehouseStoreReturnRecords_IssueRecordId_ReturnedAt ON WarehouseStoreReturnRecords(IssueRecordId, ReturnedAt);
    CREATE INDEX IX_WarehouseStoreReturnRecords_StoreType ON WarehouseStoreReturnRecords(StoreType);
    CREATE UNIQUE INDEX IX_WarehouseStoreReturnRecords_ClientRequestId ON WarehouseStoreReturnRecords(ClientRequestId) WHERE [ClientRequestId] IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseStoreEmployees')
BEGIN
    CREATE TABLE WarehouseStoreEmployees (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        FullName NVARCHAR(150) NOT NULL,
        NormalizedFullName NVARCHAR(150) NOT NULL,
        DisplayOrder INT NOT NULL CONSTRAINT DF_WarehouseStoreEmployees_DisplayOrder DEFAULT 0,
        LinkedUserId UNIQUEIDENTIFIER NULL,
        Department NVARCHAR(100) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_WarehouseStoreEmployees_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseStoreEmployees_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE UNIQUE INDEX IX_WarehouseStoreEmployees_NormalizedFullName ON WarehouseStoreEmployees(NormalizedFullName);
    CREATE INDEX IX_WarehouseStoreEmployees_LinkedUserId ON WarehouseStoreEmployees(LinkedUserId);
    CREATE INDEX IX_WarehouseStoreEmployees_DisplayOrder ON WarehouseStoreEmployees(DisplayOrder);
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreItems') AND name = 'ConditionStatus')
BEGIN
    ALTER TABLE WarehouseStoreItems ADD ConditionStatus NVARCHAR(30) NOT NULL CONSTRAINT DF_WarehouseStoreItems_ConditionStatus DEFAULT N'WORKING';
    CREATE INDEX IX_WarehouseStoreItems_StoreType_ConditionStatus ON WarehouseStoreItems(StoreType, ConditionStatus);
END
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreItems') AND name = 'ConditionDetails')
    ALTER TABLE WarehouseStoreItems ADD ConditionDetails NVARCHAR(500) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreItems') AND name = 'ConditionUpdatedAt')
    ALTER TABLE WarehouseStoreItems ADD ConditionUpdatedAt DATETIME2 NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreItems') AND name = 'ConditionUpdatedBy')
    ALTER TABLE WarehouseStoreItems ADD ConditionUpdatedBy NVARCHAR(150) NULL;

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'WarehouseStoreConditionHistory')
BEGIN
    CREATE TABLE WarehouseStoreConditionHistory (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        StoreItemId INT NOT NULL CONSTRAINT FK_WarehouseStoreConditionHistory_Item REFERENCES WarehouseStoreItems(Id) ON DELETE NO ACTION,
        StoreType NVARCHAR(30) NOT NULL,
        ItemNameSnapshot NVARCHAR(250) NOT NULL,
        PreviousCondition NVARCHAR(30) NOT NULL,
        NewCondition NVARCHAR(30) NOT NULL,
        ConditionDetails NVARCHAR(500) NULL,
        Notes NVARCHAR(1000) NULL,
        ClientRequestId NVARCHAR(64) NULL,
        ChangedBy NVARCHAR(150) NOT NULL DEFAULT N'',
        ChangedByUserId UNIQUEIDENTIFIER NULL,
        ChangedAt DATETIME2 NOT NULL CONSTRAINT DF_WarehouseStoreConditionHistory_ChangedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WarehouseStoreConditionHistory_StoreType_ChangedAt ON WarehouseStoreConditionHistory(StoreType, ChangedAt);
    CREATE INDEX IX_WarehouseStoreConditionHistory_StoreItemId ON WarehouseStoreConditionHistory(StoreItemId);
    CREATE UNIQUE INDEX IX_WarehouseStoreConditionHistory_ClientRequestId ON WarehouseStoreConditionHistory(ClientRequestId) WHERE [ClientRequestId] IS NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseStoreIssueRecords') AND name = 'StoreEmployeeId')
BEGIN
    ALTER TABLE WarehouseStoreIssueRecords ADD StoreEmployeeId INT NULL;
    CREATE INDEX IX_WarehouseStoreIssueRecords_StoreEmployeeId ON WarehouseStoreIssueRecords(StoreEmployeeId);
    ALTER TABLE WarehouseStoreIssueRecords
        ADD CONSTRAINT FK_WarehouseStoreIssueRecords_StoreEmployee
        FOREIGN KEY (StoreEmployeeId) REFERENCES WarehouseStoreEmployees(Id) ON DELETE NO ACTION;
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseBatches') AND name = 'LaboratoryCertificateId')
BEGIN
    ALTER TABLE WarehouseBatches ADD LaboratoryCertificateId INT NULL;
    CREATE INDEX IX_WarehouseBatches_LaboratoryCertificateId ON WarehouseBatches(LaboratoryCertificateId);
END
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseBatches') AND name = 'ProductionFinishedProductId')
BEGIN
    ALTER TABLE WarehouseBatches ADD ProductionFinishedProductId INT NULL;
    CREATE INDEX IX_WarehouseBatches_ProductionFinishedProductId ON WarehouseBatches(ProductionFinishedProductId);
END
IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('WarehouseBatches') AND name = 'LaboratoryReportId' AND is_nullable = 0)
BEGIN
    ALTER TABLE WarehouseBatches ALTER COLUMN LaboratoryReportId INT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperationItems') AND name = 'WarehouseBatchId')
BEGIN
    ALTER TABLE StorageOperationItems ADD WarehouseBatchId INT NULL CONSTRAINT FK_StorageOperationItems_Batch REFERENCES WarehouseBatches(Id);
    CREATE INDEX IX_StorageOperationItems_WarehouseBatchId ON StorageOperationItems(WarehouseBatchId);
END
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperationItems') AND name = 'BatchNumber')
    ALTER TABLE StorageOperationItems ADD BatchNumber NVARCHAR(100) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperationItems') AND name = 'SampleCode')
    ALTER TABLE StorageOperationItems ADD SampleCode NVARCHAR(50) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageOperationItems') AND name = 'ProductionReferenceNumber')
    ALTER TABLE StorageOperationItems ADD ProductionReferenceNumber INT NULL;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageInventoryLedger') AND name = 'WarehouseBatchId')
BEGIN
    ALTER TABLE StorageInventoryLedger ADD WarehouseBatchId INT NULL CONSTRAINT FK_StorageInventoryLedger_Batch REFERENCES WarehouseBatches(Id);
    CREATE INDEX IX_StorageInventoryLedger_WarehouseBatchId ON StorageInventoryLedger(WarehouseBatchId);
END
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('StorageInventoryLedger') AND name = 'BatchNumber')
    ALTER TABLE StorageInventoryLedger ADD BatchNumber NVARCHAR(100) NULL;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionWorkInProcess') AND name = 'WarehouseBatchId')
BEGIN
    ALTER TABLE ProductionWorkInProcess ADD WarehouseBatchId INT NULL CONSTRAINT FK_ProductionWorkInProcess_Batch REFERENCES WarehouseBatches(Id);
    CREATE INDEX IX_ProductionWorkInProcess_WarehouseBatchId ON ProductionWorkInProcess(WarehouseBatchId);
END
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionWorkInProcess') AND name = 'BatchNumber')
    ALTER TABLE ProductionWorkInProcess ADD BatchNumber NVARCHAR(100) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionWorkInProcess') AND name = 'SampleCode')
    ALTER TABLE ProductionWorkInProcess ADD SampleCode NVARCHAR(50) NULL;

IF NOT EXISTS (SELECT * FROM StorageSequences WHERE SequenceType = 'BATCH')
    INSERT INTO StorageSequences (SequenceType, NextValue) VALUES ('BATCH', 1);

IF NOT EXISTS (SELECT * FROM ProductionSequences WHERE SequenceType = 'PROCESS')
    INSERT INTO ProductionSequences (SequenceType, NextValue) VALUES ('PROCESS', 1);

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionProcesses')
BEGIN
    CREATE TABLE ProductionProcesses (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProcessNumber NVARCHAR(100) NOT NULL,
        ProductionDate DATETIME2 NOT NULL,
        StorageLocationId INT NULL,
        StorageLocationName NVARCHAR(255) NULL,
        TotalInputQuantity DECIMAL(18,3) NOT NULL DEFAULT 0,
        TotalOutputQuantity DECIMAL(18,3) NOT NULL DEFAULT 0,
        TotalWasteQuantity DECIMAL(18,3) NOT NULL DEFAULT 0,
        WastePercentage DECIMAL(18,2) NOT NULL DEFAULT 0,
        Unit NVARCHAR(50) NOT NULL DEFAULT N'كجم',
        Status NVARCHAR(50) NOT NULL DEFAULT N'IN_PROGRESS',
        ResponsibleEmployee NVARCHAR(255) NOT NULL DEFAULT N'',
        ResponsibleUserId UNIQUEIDENTIFIER NULL,
        Notes NVARCHAR(MAX) NULL,
        IncomingWeighbridgePath NVARCHAR(1000) NULL,
        IncomingWeighbridgeFileName NVARCHAR(255) NULL,
        IncomingWeighbridgeFileType NVARCHAR(100) NULL,
        IncomingWeighbridgeFileSize BIGINT NOT NULL DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(255) NOT NULL DEFAULT N'',
        CONSTRAINT FK_ProductionProcesses_StorageLocations FOREIGN KEY (StorageLocationId) REFERENCES StorageLocations(Id)
    );
    CREATE UNIQUE INDEX IX_ProductionProcesses_ProcessNumber ON ProductionProcesses (ProcessNumber);
    CREATE INDEX IX_ProductionProcesses_ProductionDate ON ProductionProcesses (ProductionDate);
    CREATE INDEX IX_ProductionProcesses_Status ON ProductionProcesses (Status);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionProcessMaterials')
BEGIN
    CREATE TABLE ProductionProcessMaterials (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductionProcessId INT NOT NULL,
        WarehouseBatchId INT NOT NULL,
        BatchNumber NVARCHAR(100) NOT NULL,
        LaboratoryReportId INT NULL,
        ProductionReferenceNumber INT NOT NULL,
        SampleCode NVARCHAR(100) NOT NULL DEFAULT N'',
        RawMaterialId INT NOT NULL,
        MaterialName NVARCHAR(255) NOT NULL DEFAULT N'',
        MaterialClassification NVARCHAR(100) NOT NULL DEFAULT N'',
        StorageLocationId INT NOT NULL,
        StorageLocationName NVARCHAR(255) NOT NULL DEFAULT N'',
        AvailableQuantityBefore DECIMAL(18,3) NOT NULL DEFAULT 0,
        ConsumedQuantity DECIMAL(18,3) NOT NULL,
        RemainingQuantityAfter DECIMAL(18,3) NOT NULL DEFAULT 0,
        Unit NVARCHAR(50) NOT NULL DEFAULT N'كجم',
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_ProductionProcessMaterials_ProductionProcesses FOREIGN KEY (ProductionProcessId) REFERENCES ProductionProcesses(Id) ON DELETE CASCADE,
        CONSTRAINT FK_ProductionProcessMaterials_WarehouseBatches FOREIGN KEY (WarehouseBatchId) REFERENCES WarehouseBatches(Id),
        CONSTRAINT FK_ProductionProcessMaterials_RawMaterials FOREIGN KEY (RawMaterialId) REFERENCES RawMaterials(Id),
        CONSTRAINT FK_ProductionProcessMaterials_StorageLocations FOREIGN KEY (StorageLocationId) REFERENCES StorageLocations(Id)
    );
    CREATE INDEX IX_ProductionProcessMaterials_ProductionProcessId ON ProductionProcessMaterials (ProductionProcessId);
    CREATE INDEX IX_ProductionProcessMaterials_WarehouseBatchId ON ProductionProcessMaterials (WarehouseBatchId);
    CREATE INDEX IX_ProductionProcessMaterials_ProductionReferenceNumber ON ProductionProcessMaterials (ProductionReferenceNumber);
    CREATE INDEX IX_ProductionProcessMaterials_BatchNumber ON ProductionProcessMaterials (BatchNumber);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionFinishedProducts')
BEGIN
    CREATE TABLE ProductionFinishedProducts (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductionProcessId INT NOT NULL,
        ProductionOrderId INT NULL,
        ProductionOrderNumber NVARCHAR(100) NULL,
        FinishedProductName NVARCHAR(255) NOT NULL,
        ManufactureNumber NVARCHAR(100) NOT NULL,
        ManufacturedQuantity DECIMAL(18,3) NOT NULL,
        Unit NVARCHAR(50) NOT NULL DEFAULT N'كجم',
        ProductionDate DATETIME2 NOT NULL,
        Notes NVARCHAR(MAX) NULL,
        WeighbridgeAttachmentPath NVARCHAR(1000) NULL,
        WeighbridgeFileName NVARCHAR(255) NULL,
        WeighbridgeFileType NVARCHAR(100) NULL,
        WeighbridgeFileSize BIGINT NOT NULL DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(255) NOT NULL DEFAULT N'',
        CONSTRAINT FK_ProductionFinishedProducts_ProductionProcesses FOREIGN KEY (ProductionProcessId) REFERENCES ProductionProcesses(Id) ON DELETE CASCADE,
        CONSTRAINT FK_ProductionFinishedProducts_ProductionOrders FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id)
    );
    CREATE INDEX IX_ProductionFinishedProducts_ProductionProcessId ON ProductionFinishedProducts (ProductionProcessId);
    CREATE INDEX IX_ProductionFinishedProducts_ProductionOrderId ON ProductionFinishedProducts (ProductionOrderId);
    CREATE INDEX IX_ProductionFinishedProducts_ManufactureNumber ON ProductionFinishedProducts (ManufactureNumber);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'ProductionOrderId')
    BEGIN
        ALTER TABLE ProductionFinishedProducts ADD ProductionOrderId INT NULL;
        ALTER TABLE ProductionFinishedProducts ADD CONSTRAINT FK_ProductionFinishedProducts_ProductionOrders FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id);
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'ProductionOrderNumber')
        ALTER TABLE ProductionFinishedProducts ADD ProductionOrderNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'DestinationStorageLocationId')
    BEGIN
        ALTER TABLE ProductionFinishedProducts ADD DestinationStorageLocationId INT NULL CONSTRAINT FK_ProdFinished_StorageLocation REFERENCES StorageLocations(Id);
        CREATE INDEX IX_ProductionFinishedProducts_DestinationStorageLocationId ON ProductionFinishedProducts(DestinationStorageLocationId);
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'DestinationStorageLocationName')
        ALTER TABLE ProductionFinishedProducts ADD DestinationStorageLocationName NVARCHAR(255) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'ManufacturedQuantity')
    BEGIN
        ALTER TABLE ProductionFinishedProducts ADD ManufacturedQuantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_PFP_MfgQty DEFAULT 0;
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'ProducedQuantity')
            EXEC sp_executesql N'UPDATE ProductionFinishedProducts SET ManufacturedQuantity = ProducedQuantity WHERE ManufacturedQuantity = 0 AND ProducedQuantity > 0;';
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'WeighbridgeAttachmentPath')
        ALTER TABLE ProductionFinishedProducts ADD WeighbridgeAttachmentPath NVARCHAR(1000) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'WeighbridgeFileName')
        ALTER TABLE ProductionFinishedProducts ADD WeighbridgeFileName NVARCHAR(255) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'WeighbridgeFileType')
        ALTER TABLE ProductionFinishedProducts ADD WeighbridgeFileType NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'WeighbridgeFileSize')
        ALTER TABLE ProductionFinishedProducts ADD WeighbridgeFileSize BIGINT NOT NULL CONSTRAINT DF_PFP_WbFileSize DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryConformityStatus')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryConformityStatus NVARCHAR(50) NOT NULL CONSTRAINT DF_PFP_LabStatus DEFAULT 'PENDING_INSPECTION';
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryCertificateId')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryCertificateId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryCertificateNumber')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryCertificateNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryCertifiedAt')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryCertifiedAt DATETIME2 NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryCertifiedBy')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryCertifiedBy NVARCHAR(150) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryRejectionReason')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryRejectionReason NVARCHAR(1000) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryCorrectiveAction')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryCorrectiveAction NVARCHAR(1000) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryNotes')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryNotes NVARCHAR(1000) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'LaboratoryQualityParametersJson')
        ALTER TABLE ProductionFinishedProducts ADD LaboratoryQualityParametersJson NVARCHAR(MAX) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'IsStorageReceived')
        ALTER TABLE ProductionFinishedProducts ADD IsStorageReceived BIT NOT NULL CONSTRAINT DF_PFP_IsStorageReceived DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'WarehouseImportOperationId')
        ALTER TABLE ProductionFinishedProducts ADD WarehouseImportOperationId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'StorageReceivedDate')
        ALTER TABLE ProductionFinishedProducts ADD StorageReceivedDate DATETIME2 NULL;

    -- Normalize finished product status to 2-stage workflow
    EXEC(N'UPDATE ProductionFinishedProducts 
    SET LaboratoryConformityStatus = ''PENDING_PHYSICAL'' 
    WHERE LaboratoryConformityStatus = ''PENDING_INSPECTION'' OR LaboratoryConformityStatus = ''PENDING'' OR LaboratoryConformityStatus IS NULL;');

    EXEC(N'UPDATE pfp
    SET pfp.LaboratoryConformityStatus = ''APPROVED''
    FROM ProductionFinishedProducts pfp
    INNER JOIN LaboratoryFinalConformityCertificates c ON (c.ProductionFinishedProductId = pfp.Id OR (c.ManufactureNumber IS NOT NULL AND c.ManufactureNumber = pfp.ManufactureNumber))
    WHERE c.OverallStatus = ''APPROVED'' OR c.ApprovalStatus = ''APPROVED'';');
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ProductionFinishedProducts_ProductionOrderId' AND object_id = OBJECT_ID('ProductionFinishedProducts'))
        CREATE INDEX IX_ProductionFinishedProducts_ProductionOrderId ON ProductionFinishedProducts (ProductionOrderId);
    IF EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ProductionFinishedProducts' AND COLUMN_NAME = 'StorageLocationId' AND IS_NULLABLE = 'NO')
        ALTER TABLE ProductionFinishedProducts ALTER COLUMN StorageLocationId INT NULL;
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionFinishedProducts') AND name = 'ProducedQuantity')
    BEGIN
        IF EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ProductionFinishedProducts' AND COLUMN_NAME = 'ProducedQuantity' AND IS_NULLABLE = 'NO')
            ALTER TABLE ProductionFinishedProducts ALTER COLUMN ProducedQuantity DECIMAL(18,2) NULL;
        IF NOT EXISTS (SELECT * FROM sys.default_constraints WHERE name = 'DF_PFP_ProducedQty')
            ALTER TABLE ProductionFinishedProducts ADD CONSTRAINT DF_PFP_ProducedQty DEFAULT 0 FOR ProducedQuantity;
    END
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionAttachments')
BEGIN
    CREATE TABLE ProductionAttachments (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductionProcessId INT NOT NULL,
        FinishedProductId INT NULL,
        AttachmentType NVARCHAR(100) NOT NULL,
        FilePath NVARCHAR(1000) NOT NULL,
        FileName NVARCHAR(255) NOT NULL,
        FileType NVARCHAR(100) NOT NULL,
        FileSize BIGINT NOT NULL DEFAULT 0,
        UploadedBy NVARCHAR(255) NOT NULL DEFAULT N'',
        UploadedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_ProductionAttachments_ProductionProcesses FOREIGN KEY (ProductionProcessId) REFERENCES ProductionProcesses(Id) ON DELETE CASCADE,
        CONSTRAINT FK_ProductionAttachments_ProductionFinishedProducts FOREIGN KEY (FinishedProductId) REFERENCES ProductionFinishedProducts(Id)
    );
    CREATE INDEX IX_ProductionAttachments_ProductionProcessId ON ProductionAttachments (ProductionProcessId);
    CREATE INDEX IX_ProductionAttachments_FinishedProductId ON ProductionAttachments (FinishedProductId);
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionAttachments') AND name = 'FileType')
    BEGIN
        ALTER TABLE ProductionAttachments ADD FileType NVARCHAR(100) NOT NULL CONSTRAINT DF_PA_FileType DEFAULT '';
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionAttachments') AND name = 'ContentType')
            EXEC sp_executesql N'UPDATE ProductionAttachments SET FileType = ContentType WHERE FileType = '''' AND ContentType IS NOT NULL;';
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionAttachments') AND name = 'UploadedBy')
        ALTER TABLE ProductionAttachments ADD UploadedBy NVARCHAR(255) NOT NULL CONSTRAINT DF_PA_UploadedBy DEFAULT '';
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionAttachments') AND name = 'StoredFileName')
    BEGIN
        IF EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ProductionAttachments' AND COLUMN_NAME = 'StoredFileName' AND IS_NULLABLE = 'NO')
            ALTER TABLE ProductionAttachments ALTER COLUMN StoredFileName NVARCHAR(255) NULL;
        IF NOT EXISTS (SELECT * FROM sys.default_constraints WHERE name = 'DF_PA_StoredFileName')
            ALTER TABLE ProductionAttachments ADD CONSTRAINT DF_PA_StoredFileName DEFAULT '' FOR StoredFileName;
    END
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionAttachments') AND name = 'ContentType')
    BEGIN
        IF EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ProductionAttachments' AND COLUMN_NAME = 'ContentType' AND IS_NULLABLE = 'NO')
            ALTER TABLE ProductionAttachments ALTER COLUMN ContentType NVARCHAR(100) NULL;
        IF NOT EXISTS (SELECT * FROM sys.default_constraints WHERE name = 'DF_PA_ContentType')
            ALTER TABLE ProductionAttachments ADD CONSTRAINT DF_PA_ContentType DEFAULT '' FOR ContentType;
    END
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionWasteRecords')
BEGIN
    CREATE TABLE ProductionWasteRecords (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductionProcessId INT NOT NULL,
        TotalInputQuantity DECIMAL(18,3) NOT NULL,
        TotalOutputQuantity DECIMAL(18,3) NOT NULL,
        WasteQuantity DECIMAL(18,3) NOT NULL,
        WastePercentage DECIMAL(18,2) NOT NULL,
        Unit NVARCHAR(50) NOT NULL DEFAULT N'كجم',
        CalculatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CalculatedBy NVARCHAR(255) NOT NULL DEFAULT N'',
        CONSTRAINT FK_ProductionWasteRecords_ProductionProcesses FOREIGN KEY (ProductionProcessId) REFERENCES ProductionProcesses(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_ProductionWasteRecords_ProductionProcessId ON ProductionWasteRecords (ProductionProcessId);
END

IF NOT EXISTS (SELECT * FROM ProductionSequences WHERE SequenceType = 'LAB_PO')
    INSERT INTO ProductionSequences (SequenceType, NextValue) VALUES ('LAB_PO', 1);

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionOrders')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'ProductDescription')
        ALTER TABLE ProductionOrders ADD ProductDescription NVARCHAR(1000) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'LaboratoryManagerName')
        ALTER TABLE ProductionOrders ADD LaboratoryManagerName NVARCHAR(255) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'LaboratoryManagerId')
        ALTER TABLE ProductionOrders ADD LaboratoryManagerId UNIQUEIDENTIFIER NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'ProductionInstructions')
        ALTER TABLE ProductionOrders ADD ProductionInstructions NVARCHAR(MAX) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'FormulaVersion')
        ALTER TABLE ProductionOrders ADD FormulaVersion INT NOT NULL CONSTRAINT DF_ProdOrders_FormulaVer DEFAULT 1;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'TotalPlannedRawMaterialQuantity')
        ALTER TABLE ProductionOrders ADD TotalPlannedRawMaterialQuantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_ProdOrders_TotPlanned DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'TotalTransferredQuantity')
        ALTER TABLE ProductionOrders ADD TotalTransferredQuantity DECIMAL(18,3) NOT NULL CONSTRAINT DF_ProdOrders_TotTrans DEFAULT 0;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'LinkedProductionProcessId')
        ALTER TABLE ProductionOrders ADD LinkedProductionProcessId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrders') AND name = 'LinkedProductionProcessNumber')
        ALTER TABLE ProductionOrders ADD LinkedProductionProcessNumber NVARCHAR(100) NULL;
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionOrderItems')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrderItems') AND name = 'MaterialType')
        ALTER TABLE ProductionOrderItems ADD MaterialType NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrderItems') AND name = 'WarehouseBatchId')
        ALTER TABLE ProductionOrderItems ADD WarehouseBatchId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrderItems') AND name = 'BatchNumber')
        ALTER TABLE ProductionOrderItems ADD BatchNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrderItems') AND name = 'ProductionReferenceNumber')
        ALTER TABLE ProductionOrderItems ADD ProductionReferenceNumber INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrderItems') AND name = 'SampleCode')
        ALTER TABLE ProductionOrderItems ADD SampleCode NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrderItems') AND name = 'StorageLocationName')
        ALTER TABLE ProductionOrderItems ADD StorageLocationName NVARCHAR(255) NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionOrderItems') AND name = 'AvailableQuantityBefore')
        ALTER TABLE ProductionOrderItems ADD AvailableQuantityBefore DECIMAL(18,3) NOT NULL CONSTRAINT DF_ProdOrderItems_AvailBefore DEFAULT 0;
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionProcesses')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionProcesses') AND name = 'ProductionOrderId')
        ALTER TABLE ProductionProcesses ADD ProductionOrderId INT NULL;
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('ProductionProcesses') AND name = 'ProductionOrderNumber')
        ALTER TABLE ProductionProcesses ADD ProductionOrderNumber NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ProductionProcesses_ProductionOrderId' AND object_id = OBJECT_ID('ProductionProcesses'))
        CREATE INDEX IX_ProductionProcesses_ProductionOrderId ON ProductionProcesses (ProductionOrderId);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionOrderTransfers')
BEGIN
    CREATE TABLE ProductionOrderTransfers (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductionOrderId INT NOT NULL,
        ProductionOrderItemId INT NOT NULL,
        WarehouseBatchId INT NOT NULL,
        BatchNumber NVARCHAR(100) NOT NULL,
        RawMaterialId INT NOT NULL,
        MaterialName NVARCHAR(255) NOT NULL,
        ProductionReferenceNumber INT NULL,
        StorageOperationId INT NULL,
        TransferTransactionNumber NVARCHAR(100) NULL,
        TransferredQuantity DECIMAL(18,3) NOT NULL,
        Unit NVARCHAR(50) NOT NULL DEFAULT N'كجم',
        StorageLocationId INT NOT NULL,
        StorageLocationName NVARCHAR(255) NOT NULL,
        ConfirmedBy NVARCHAR(255) NOT NULL,
        ConfirmedByUserId UNIQUEIDENTIFIER NULL,
        ConfirmedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        Notes NVARCHAR(1000) NULL,
        CONSTRAINT FK_ProductionOrderTransfers_ProductionOrders FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id) ON DELETE CASCADE,
        CONSTRAINT FK_ProductionOrderTransfers_ProductionOrderItems FOREIGN KEY (ProductionOrderItemId) REFERENCES ProductionOrderItems(Id),
        CONSTRAINT FK_ProductionOrderTransfers_WarehouseBatches FOREIGN KEY (WarehouseBatchId) REFERENCES WarehouseBatches(Id),
        CONSTRAINT FK_ProductionOrderTransfers_RawMaterials FOREIGN KEY (RawMaterialId) REFERENCES RawMaterials(Id),
        CONSTRAINT FK_ProductionOrderTransfers_StorageLocations FOREIGN KEY (StorageLocationId) REFERENCES StorageLocations(Id)
    );
    CREATE INDEX IX_ProductionOrderTransfers_ProductionOrderId ON ProductionOrderTransfers(ProductionOrderId);
    CREATE INDEX IX_ProductionOrderTransfers_WarehouseBatchId ON ProductionOrderTransfers(WarehouseBatchId);
    CREATE INDEX IX_ProductionOrderTransfers_TransferTransactionNumber ON ProductionOrderTransfers(TransferTransactionNumber);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductionOrderFormulaVersions')
BEGIN
    CREATE TABLE ProductionOrderFormulaVersions (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductionOrderId INT NOT NULL,
        VersionNumber INT NOT NULL DEFAULT 1,
        ProductName NVARCHAR(255) NOT NULL,
        ProductDescription NVARCHAR(1000) NULL,
        TargetOutputQuantity DECIMAL(18,3) NOT NULL,
        TotalInputQuantity DECIMAL(18,3) NOT NULL,
        Unit NVARCHAR(50) NOT NULL DEFAULT N'كجم',
        FormulaJson NVARCHAR(MAX) NOT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(255) NOT NULL,
        CONSTRAINT FK_ProductionOrderFormulaVersions_ProductionOrders FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_ProductionOrderFormulaVersions_ProductionOrderId ON ProductionOrderFormulaVersions(ProductionOrderId);
END

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = '__EFMigrationsHistory')
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END

IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20260927125002_AddTransportationTable')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20260927125002_AddTransportationTable', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20260927133035_AddManagementTable')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20260927133035_AddManagementTable', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261001105431_AddFinanceTransactionsAndPoEnhancements')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261001105431_AddFinanceTransactionsAndPoEnhancements', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261003082328_UpdateTransportationDepartment')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261003082328_UpdateTransportationDepartment', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261003103405_AddSectionAttachmentsAndPerPoTransactionNumberIndex')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261003103405_AddSectionAttachmentsAndPerPoTransactionNumberIndex', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261003113538_AddCustodyAmountToTransportation')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261003113538_AddCustodyAmountToTransportation', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261004125029_RedesignStorageDepartment')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261004125029_RedesignStorageDepartment', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261005075013_AddTonPriceToPurchaseOrders')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261005075013_AddTonPriceToPurchaseOrders', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261012065711_AddStorageItemCardAndRawMaterials')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261012065711_AddStorageItemCardAndRawMaterials', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261013115024_AddStorageRedesignThreeCards')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261013115024_AddStorageRedesignThreeCards', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261019122421_AddStorageEnhancementsWeighingAndWaste')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261019122421_AddStorageEnhancementsWeighingAndWaste', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261024105637_AddLaboratoryDepartment')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261024105637_AddLaboratoryDepartment', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261025065700_AddProductionDepartment')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261025065700_AddProductionDepartment', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261026084230_UpdateLaboratoryDepartmentForm')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261026084230_UpdateLaboratoryDepartmentForm', '8.0.8');
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = '20261114082122_SynchronizeFaceStoneModules')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ('20261114082122_SynchronizeFaceStoneModules', '8.0.8');
", cts.Token);
                }
            }
            catch (Exception ex)
            {
                logger.LogInformation("Database schema synchronization notice: {Msg}", ex.Message);
            }

            // Standardize all units and historical quantities from Tons to Kilograms (idempotent, once per DB)
            await EnsureKgUnitStandardizationAsync(db, logger, cts.Token);

            // Seed initial ProjectCodes from StorageClientDestinations if empty
            try
            {
                if (!await db.ProjectCodes.AnyAsync(cts.Token))
                {
                    var destinations = await db.StorageClientDestinations
                        .Include(d => d.StorageClient)
                        .ToListAsync(cts.Token);

                    var defaultProjectCodes = new List<ProjectCode>
                    {
                        new() { Code = "PRJ-NAC-R3", ProjectName = "مشروع العاصمة الإدارية - الحي السكني R3", ClientName = "شركة المقاولون العرب" },
                        new() { Code = "PRJ-MONO-E2", ProjectName = "مشروع مونوريل شرق النيل - قطاع 2", ClientName = "شركة المقاولون العرب" },
                        new() { Code = "PRJ-ROD-FARG", ProjectName = "مشروع محور روض الفرج وكوبري تحيا مصر", ClientName = "شركة المقاولون العرب" },
                        new() { Code = "PRJ-GEM-GIZA", ProjectName = "مشروع المتحف المصري الكبير", ClientName = "أوراسكوم للإنشاءات" },
                        new() { Code = "PRJ-DABAA-NUC", ProjectName = "مشروع محطة الضبعة النووية", ClientName = "أوراسكوم للإنشاءات" },
                        new() { Code = "PRJ-METRO-L4", ProjectName = "مشروع مترو الأنفاق الخط الرابع", ClientName = "أوراسكوم للإنشاءات" },
                        new() { Code = "PRJ-ALAMEIN-TW", ProjectName = "مشروع أبراج مدينة العلمين الجديدة", ClientName = "حسن علام القابضة" },
                        new() { Code = "PRJ-BASHTIL-ST", ProjectName = "مشروع محطة قطارات بشتيل الذكية", ClientName = "حسن علام القابضة" },
                        new() { Code = "PRJ-MADINATY-S4", ProjectName = "مشروع مدينتي - قطاع البناء 4", ClientName = "مجموعة طلعت مصطفى" },
                        new() { Code = "PRJ-NOOR-CAP", ProjectName = "مشروع مدينة نور كابيتال سيتي", ClientName = "مجموعة طلعت مصطفى" },
                        new() { Code = "PRJ-BADYA-OCT", ProjectName = "مشروع بادية - 6 أكتوبر", ClientName = "شركة بالم هيلز للتعمير" },
                        new() { Code = "PRJ-PALMHILLS-5TH", ProjectName = "مشروع كمبوند بالم هيلز التجمع الخامس", ClientName = "شركة بالم هيلز للتعمير" },
                        new() { Code = "PRJ-RAMADAN-IND", ProjectName = "مجمع العاشر من رمضان الصناعي", ClientName = "السويدي إليكتريك" },
                        new() { Code = "PRJ-BENBAN-SOLAR", ProjectName = "مشروع محطة بنبان للطاقة الشمسية", ClientName = "السويدي إليكتريك" },
                    };

                    foreach (var p in defaultProjectCodes)
                    {
                        var match = destinations.FirstOrDefault(d => d.DestinationName == p.ProjectName);
                        if (match != null)
                        {
                            p.StorageClientDestinationId = match.Id;
                            if (match.StorageClient != null) p.ClientName = match.StorageClient.Name;
                        }
                    }

                    await db.ProjectCodes.AddRangeAsync(defaultProjectCodes, cts.Token);
                    await db.SaveChangesAsync(cts.Token);
                    logger.LogInformation("[Seed] Seeded {Count} ProjectCodes mapped to existing client destinations.", defaultProjectCodes.Count);
                }
            }
            catch (Exception exPrj)
            {
                logger.LogWarning(exPrj, "[Seed] ProjectCodes seeding notice.");
            }

            // Clean up legacy test/demo accounts and idempotently ensure real employee accounts exist
            await SynchronizeRealEmployeeAccountsAsync(db, logger, cts.Token);

            // Idempotently ensure initial Cash Custody (العهدة) accounts exist once without fake transactions
            await SeedCustodyAccountsAsync(db, logger, cts.Token);

            // Idempotently seed initial Mechanical Store (84 items) & Electrical Store (54 items) inventory once
            await SeedWarehouseStoresAsync(db, logger, cts.Token);

            // Idempotently seed initial Motors Store (12 working + 12 broken/maintenance motors) once
            await SeedMotorsStoreAsync(db, logger, cts.Token);

            // Idempotently seed dedicated Warehouse Store equipment lending employee directory (28 names, no login accounts created)
            await SeedWarehouseStoreEmployeesAsync(db, logger, cts.Token);

            // Idempotently seed QOC Department master-data suppliers (S, A, M, AL)
            await SeedQocSuppliersAsync(db, logger, cts.Token);

            // Idempotently seed Coordinator Hub employees (Company & Factory) and import the 4 real DB suppliers
            // Note: Clients section intentionally stays empty; ZERO sample/test tasks or folders are seeded.
            await SeedCoordinatorHubAsync(db, logger, cts.Token);

            // Initialize Production Sequences if needed
            var seqTypes = new[] { "ORDER", "BATCH", "OUTPUT", "REWORK", "DAILY_SUBMISSION" };
            foreach (var st in seqTypes)
            {
                if (!await db.ProductionSequences.AnyAsync(s => s.SequenceType == st, cts.Token))
                {
                    await db.ProductionSequences.AddAsync(new ProductionSequence { SequenceType = st, NextValue = 1 }, cts.Token);
                }
            }
            await db.SaveChangesAsync(cts.Token);

            // ========================================================================
            // SEED: STORAGE REDESIGN (Locations, Clients, Sequences, Ledger Stock)
            // ========================================================================
            if (!await db.StorageLocations.AnyAsync(cts.Token))
            {
                logger.LogInformation("Seeding default storage locations...");
                await db.StorageLocations.AddRangeAsync(new[]
                {
                    new StorageLocation { Name = "مستودع الخامات الرئيسي", Code = "WH-MAIN", Description = "المستودع المركزي لتخزين الإسمنت والركام والمواد الخام", IsActive = true },
                    new StorageLocation { Name = "صوامع الإسمنت الرئيسية", Code = "SILO-CEM", Description = "صوامع تخزين بودرة الإسمنت البورتلاندي السائب", IsActive = true },
                    new StorageLocation { Name = "مستودع قطاع ج", Code = "WH-SEC-C", Description = "مستودع تشوين الركام والسن والرمل بموقع حلوان", IsActive = true },
                    new StorageLocation { Name = "مستودع الكيماويات والمضافات", Code = "WH-CHEM", Description = "مستودع تخزين مضافات الخرسانة السائلة والكيميائية", IsActive = true }
                }, cts.Token);
                await db.SaveChangesAsync(cts.Token);
            }

            if (!await db.StorageClients.AnyAsync(cts.Token))
            {
                logger.LogInformation("Seeding default FaceStone clients and destinations...");
                var client1 = new StorageClient
                {
                    Name = "شركة المقاولون العرب",
                    PhoneNumber = "+20 10 1234 5678",
                    IsActive = true,
                    Destinations = new List<StorageClientDestination>
                    {
                        new StorageClientDestination { DestinationName = "مشروع العاصمة الإدارية - الحي السكني R3", IsActive = true },
                        new StorageClientDestination { DestinationName = "مشروع مونوريل شرق النيل - قطاع 2", IsActive = true },
                        new StorageClientDestination { DestinationName = "مشروع محور روض الفرج وكوبري تحيا مصر", IsActive = true }
                    }
                };

                var client2 = new StorageClient
                {
                    Name = "أوراسكوم للإنشاءات",
                    PhoneNumber = "+20 10 2345 6789",
                    IsActive = true,
                    Destinations = new List<StorageClientDestination>
                    {
                        new StorageClientDestination { DestinationName = "مشروع المتحف المصري الكبير", IsActive = true },
                        new StorageClientDestination { DestinationName = "مشروع محطة الضبعة النووية", IsActive = true },
                        new StorageClientDestination { DestinationName = "مشروع مترو الأنفاق الخط الرابع", IsActive = true }
                    }
                };

                var client3 = new StorageClient
                {
                    Name = "حسن علام القابضة",
                    PhoneNumber = "+20 10 3456 7890",
                    IsActive = true,
                    Destinations = new List<StorageClientDestination>
                    {
                        new StorageClientDestination { DestinationName = "مشروع أبراج مدينة العلمين الجديدة", IsActive = true },
                        new StorageClientDestination { DestinationName = "مشروع محطة قطارات بشتيل الذكية", IsActive = true }
                    }
                };

                var client4 = new StorageClient
                {
                    Name = "مجموعة طلعت مصطفى",
                    PhoneNumber = "+20 10 4567 8901",
                    IsActive = true,
                    Destinations = new List<StorageClientDestination>
                    {
                        new StorageClientDestination { DestinationName = "مشروع مدينتي - قطاع البناء 4", IsActive = true },
                        new StorageClientDestination { DestinationName = "مشروع مدينة نور كابيتال سيتي", IsActive = true }
                    }
                };

                var client5 = new StorageClient
                {
                    Name = "شركة بالم هيلز للتعمير",
                    PhoneNumber = "+20 10 5678 9012",
                    IsActive = true,
                    Destinations = new List<StorageClientDestination>
                    {
                        new StorageClientDestination { DestinationName = "مشروع بادية - 6 أكتوبر", IsActive = true },
                        new StorageClientDestination { DestinationName = "مشروع كمبوند بالم هيلز التجمع الخامس", IsActive = true }
                    }
                };

                var client6 = new StorageClient
                {
                    Name = "السويدي إليكتريك",
                    PhoneNumber = "+20 10 6789 0123",
                    IsActive = true,
                    Destinations = new List<StorageClientDestination>
                    {
                        new StorageClientDestination { DestinationName = "مجمع العاشر من رمضان الصناعي", IsActive = true },
                        new StorageClientDestination { DestinationName = "مشروع محطة بنبان للطاقة الشمسية", IsActive = true }
                    }
                };

                await db.StorageClients.AddRangeAsync(new[] { client1, client2, client3, client4, client5, client6 }, cts.Token);
                await db.SaveChangesAsync(cts.Token);
            }

            if (!await db.StorageSequences.AnyAsync(cts.Token))
            {
                logger.LogInformation("Seeding initial storage sequence values...");
                await db.StorageSequences.AddRangeAsync(new[]
                {
                    new StorageSequence { SequenceType = "IMPORT", NextValue = 1 },
                    new StorageSequence { SequenceType = "EXPORT", NextValue = 1 },
                    new StorageSequence { SequenceType = "TRANSFER", NextValue = 1 }
                }, cts.Token);
                await db.SaveChangesAsync(cts.Token);
            }

            // Seed standard materials and initial inventory ledger balances if needed
            var mainLocation = await db.StorageLocations.FirstOrDefaultAsync(l => l.Code == "WH-MAIN", cts.Token);
            if (mainLocation != null)
            {
                var standardMaterials = new (string Name, decimal Stock, string Type)[]
                {
                    ("إسمنت بورتلاندي عادي رتبة 42.5", 500000.000m, MaterialProcessType.Mechanical),
                    ("ركام خرساني متدرج (سن 1)", 450000.000m, MaterialProcessType.Mechanical),
                    ("ركام خرساني متدرج (سن 2)", 400000.000m, MaterialProcessType.Mechanical),
                    ("رمل سيليكا ناعم معتمد", 350000.000m, MaterialProcessType.Mechanical),
                    ("بودرة كربونات الكالسيوم", 200000.000m, MaterialProcessType.Mechanical),
                    ("مضافات ومخفضات مياه فائقة (Slurry)", 150000.000m, MaterialProcessType.Chemical)
                };

                foreach (var matInfo in standardMaterials)
                {
                    var mat = await db.RawMaterials.FirstOrDefaultAsync(m => m.Name == matInfo.Name, cts.Token);
                    if (mat == null)
                    {
                        mat = new RawMaterial
                        {
                            Name = matInfo.Name,
                            MaterialType = matInfo.Type,
                            InitialQuantity = matInfo.Stock,
                            CreatedAt = DateTime.UtcNow,
                            CreatedBy = "Storage Manager"
                        };
                        await db.RawMaterials.AddAsync(mat, cts.Token);
                        await db.SaveChangesAsync(cts.Token);
                    }
                    else if (string.IsNullOrEmpty(mat.MaterialType) || mat.MaterialType == "MECHANICAL" && matInfo.Type == MaterialProcessType.Chemical)
                    {
                        mat.MaterialType = matInfo.Type;
                        await db.SaveChangesAsync(cts.Token);
                    }

                    // Check if opening stock exists in ledger
                    var hasLedgerStock = await db.StorageInventoryLedger.AnyAsync(l => 
                        l.StorageLocationId == mainLocation.Id && l.RawMaterialId == mat.Id, cts.Token);
                    
                    if (!hasLedgerStock)
                    {
                        await db.StorageInventoryLedger.AddAsync(new StorageInventoryLedger
                        {
                            StorageLocationId = mainLocation.Id,
                            RawMaterialId = mat.Id,
                            MovementType = "OPENING_BALANCE",
                            Quantity = matInfo.Stock,
                            RunningBalance = matInfo.Stock,
                            MovementDate = DateTime.UtcNow.AddDays(-7),
                            CreatedAt = DateTime.UtcNow.AddDays(-7),
                            CreatedBy = "System Initializer"
                        }, cts.Token);
                    }
                }
                await db.SaveChangesAsync(cts.Token);
            }

            // Initialize Laboratory Production Reference Sequence if needed
            var labSeq = await db.LaboratoryProductionSequences.FirstOrDefaultAsync(s => s.SequenceName == "PRODUCTION_REFERENCE", cts.Token);
            if (labSeq == null)
            {
                labSeq = new LaboratoryProductionSequence
                {
                    SequenceName = "PRODUCTION_REFERENCE",
                    NextValue = 1
                };
                await db.LaboratoryProductionSequences.AddAsync(labSeq, cts.Token);
                await db.SaveChangesAsync(cts.Token);
            }

            // Seed initial demo Laboratory records for Reference #1 and Reference #2
            if (!await db.LaboratoryRawMaterialReports.AnyAsync(cts.Token))
            {
                logger.LogInformation("Seeding initial Laboratory Raw Material Reports and production traceability records...");

                var cementMat = await db.RawMaterials.FirstOrDefaultAsync(m => m.Name.Contains("إسمنت") || m.MaterialType == "MECHANICAL", cts.Token);
                var slurryMat = await db.RawMaterials.FirstOrDefaultAsync(m => m.Name.Contains("مضافات") || m.MaterialType == "CHEMICAL", cts.Token);
                var trans1 = await db.Transportations.FirstOrDefaultAsync(t => t.ApprovalStatus == "APPROVED", cts.Token);
                var po1 = await db.PurchaseOrders.FirstOrDefaultAsync(cts.Token);

                var ref1 = new LaboratoryRawMaterialReport
                {
                    ProductionReferenceNumber = 1,
                    LaboratorySection = "PHYSICAL",
                    AnalysisDateTime = DateTime.UtcNow.AddDays(-5),
                    RawMaterialDescription = "إسمنت بورتلاندي عادي رتبة 42.5N فحص ميكانيكي وفيزيائي",
                    RawMaterialId = cementMat?.Id,
                    SupplierName = "شركة أسمنت السويس الوطنية",
                    SourceTransportationId = trans1?.Id,
                    TransportationTransactionNumber = trans1?.TransactionNumber ?? 1001,
                    PurchaseOrderId = po1?.Id,
                    PONumber = po1?.PONumber ?? "PO-2026-ST-001",
                    ReceivedQuantity = 60000.000m,
                    AcceptedQuantity = 55000.000m,
                    RejectedQuantity = 5000.000m,
                    AnalysisResultsJson = "{\"fineness\":\"3450\",\"sieveResidue90\":\"4.2\",\"moisture\":\"0.75\",\"specificGravity\":\"3.12\",\"compStrength2D\":\"22.5\",\"compStrength28D\":\"46.8\",\"soundness\":\"1.4\",\"initialSettingTime\":\"145\",\"finalSettingTime\":\"210\"}",
                    InspectionDecision = "PARTIALLY_ACCEPTED",
                    Notes = "تم قبول 55,000 كجم مطابقة للمواصفة القياسية المصرية، واستبعاد 5,000 كجم لوجود تكتلات رطوبة جزئية أثناء النقل.",
                    ResponsibleEmployee = "Eng. Tarek Mahmoud (مسؤول المعمل الفيزيائي)",
                    ApprovalStatus = "APPROVED",
                    ReviewedBy = "مراقب ومراجع العمليات (Control & Monitoring)",
                    ReviewedAt = DateTime.UtcNow.AddDays(-5),
                    IsStorageReceived = true,
                    StorageReceivedAt = DateTime.UtcNow.AddDays(-4),
                    CreatedAt = DateTime.UtcNow.AddDays(-5),
                    CreatedBy = "phys_lab"
                };

                var ref2 = new LaboratoryRawMaterialReport
                {
                    ProductionReferenceNumber = 2,
                    LaboratorySection = "CHEMICAL",
                    AnalysisDateTime = DateTime.UtcNow.AddDays(-3),
                    RawMaterialDescription = "مضافات ومخفضات مياه فائقة للأداء العالي (Slurry Admixture)",
                    RawMaterialId = slurryMat?.Id,
                    SupplierName = "سولفاي كيميكالز الشرق الأوسط",
                    SourceTransportationId = null,
                    PurchaseOrderId = po1?.Id,
                    PONumber = po1?.PONumber ?? "PO-2026-ST-001",
                    ReceivedQuantity = 30000.000m,
                    AcceptedQuantity = 30000.000m,
                    RejectedQuantity = 0.000m,
                    AnalysisResultsJson = "{\"activeSolids\":\"38.5\",\"pH\":\"7.4\",\"density\":\"1.18\",\"chlorideContent\":\"0.02\",\"sulfateSO3\":\"0.15\",\"insolubleResidue\":\"0.05\",\"lossOnIgnition\":\"0.6\"}",
                    InspectionDecision = "ACCEPTED",
                    Notes = "عينة مطابقة لمتطلبات المواصفات الكيميائية والاشتراطات البيئية وتم اعتماد كامل الكمية.",
                    ResponsibleEmployee = "Chemist Mona Adel (مسؤولة المعمل الكيميائي)",
                    ApprovalStatus = "APPROVED",
                    ReviewedBy = "مراقب ومراجع العمليات (Control & Monitoring)",
                    ReviewedAt = DateTime.UtcNow.AddDays(-3),
                    IsStorageReceived = false,
                    CreatedAt = DateTime.UtcNow.AddDays(-3),
                    CreatedBy = "chem_lab"
                };

                await db.LaboratoryRawMaterialReports.AddRangeAsync(new[] { ref1, ref2 }, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                // In-Process test report linked to Ref #1
                var inProc1 = new LaboratoryInProcessReport
                {
                    ProductionReferenceNumber = 1,
                    RawMaterialReportId = ref1.Id,
                    ProductionBatchNumber = "BATCH-2026-C35-01",
                    LaboratorySection = "PHYSICAL",
                    ProductName = "خلطة خرسانية جاهزة عالية الإجهاد رتبة C35",
                    TestDateTime = DateTime.UtcNow.AddDays(-3),
                    ProductionStage = "الخلط الأولي (Mixing)",
                    AnalysisResultsJson = "{\"slump\":\"12.5\",\"slumpFlow\":\"550\",\"concreteTemp\":\"24.5\",\"airContent\":\"1.8\",\"unitWeight\":\"2385\"}",
                    SpecificationCriteria = "الهبوط: 10-14 سم | درجة الحرارة: < 30°C | المحتوى الهوائي: < 2%",
                    InspectionDecision = "MEETS_REQUIREMENTS",
                    Notes = "فحص متجانس، القوام مطابق ونسبة السيولة والدمك ممتازة داخل الخلاط المركزي.",
                    ResponsibleEmployee = "Eng. Tarek Mahmoud (مسؤول المعمل الفيزيائي)",
                    CreatedAt = DateTime.UtcNow.AddDays(-3),
                    CreatedBy = "phys_lab"
                };

                await db.LaboratoryInProcessReports.AddAsync(inProc1, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                // Final Product Conformity Certificate linked to Ref #1
                var finalCert1 = new LaboratoryFinalConformityCertificate
                {
                    CertificateNumber = "CERT-2026-0001",
                    ProductionReferenceNumber = 1,
                    RawMaterialReportId = ref1.Id,
                    LaboratorySection = "PHYSICAL",
                    FinalProductName = "خرسانة جاهزة عالية الإجهاد رتبة C35",
                    ActualFinalProductQuantity = 52000.000m,
                    QuantityUnit = MeasurementUnit.KilogramAr,
                    ProductionBatchNumber = "BATCH-2026-C35-01",
                    ProductionCompletionDateTime = DateTime.UtcNow.AddDays(-2),
                    ActualRawMaterialInputQuantity = 55000.000m,
                    CalculatedDifference = 3000.000m,
                    ActualMeasuredWaste = 1500.000m,
                    WasteClassification = "RECOVERABLE_MATERIAL",
                    ConformityDecision = "CONFORMS",
                    NonConformityAction = null,
                    SpecificationResultsJson = "{\"compStrength7D\":\"28.5\",\"compStrength28D\":\"38.4\",\"waterAbsorption\":\"3.2\",\"flexuralStrength\":\"4.8\",\"density\":\"2410\"}",
                    Observations = "المنتج حقق مقاومة ضغط تتجاوز الرتبة التصميمية C35 بعد 7 و 28 يوماً. الهالك تم استرداده كركام تدوير.",
                    ResponsibleEmployee = "Eng. Tarek Mahmoud (مسؤول المعمل الفيزيائي)",
                    ApprovalStatus = "APPROVED",
                    ReviewedBy = "مراقب ومراجع العمليات (Control & Monitoring)",
                    ReviewedAt = DateTime.UtcNow.AddDays(-2),
                    IsStoragePosted = true,
                    StoragePostedAt = DateTime.UtcNow.AddDays(-2),
                    CreatedAt = DateTime.UtcNow.AddDays(-2),
                    CreatedBy = "phys_lab"
                };

                await db.LaboratoryFinalConformityCertificates.AddAsync(finalCert1, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                // Update sequence NextValue to 3
                labSeq.NextValue = 3;
                await db.SaveChangesAsync(cts.Token);
            }

            // Seed initial demo Production Orders, Batches, and Outputs if table is empty
            if (!await db.ProductionOrders.AnyAsync(cts.Token))
            {
                logger.LogInformation("Seeding initial Production Orders, Batches, and Outputs...");
                var loc = await db.StorageLocations.FirstOrDefaultAsync(cts.Token);
                var cementMat = await db.RawMaterials.FirstOrDefaultAsync(m => m.Name.Contains("إسمنت"), cts.Token);
                var slurryMat = await db.RawMaterials.FirstOrDefaultAsync(m => m.Name.Contains("مضافات"), cts.Token);

                var pOrder1 = new ProductionOrder
                {
                    OrderNumber = "ORD-2026-0001",
                    ProductionReferenceNumber = 1,
                    ProductName = "حجر صناعي واجهات بيج نخب أول",
                    RequestedQuantity = 100000.000m,
                    Unit = MeasurementUnit.KilogramAr,
                    StorageLocationId = loc?.Id ?? 1,
                    StorageLocationName = loc?.Name ?? "مستودع الخامات الرئيسي",
                    Status = "IN_PRODUCTION",
                    CurrentStage = "التشكيل والصب",
                    ResponsibleEmployee = "Eng. Hesham Farouk (مدير الإنتاج)",
                    PlannedStartDate = DateTime.UtcNow.AddDays(-2),
                    ActualStartDate = DateTime.UtcNow.AddDays(-2),
                    IsStorageApproved = true,
                    StorageApprovedAt = DateTime.UtcNow.AddDays(-2),
                    StorageApprovedBy = "Storage & Factory Operations Manager",
                    CreatedAt = DateTime.UtcNow.AddDays(-2),
                    CreatedBy = "prod_manager"
                };

                if (cementMat != null)
                {
                    pOrder1.Items.Add(new ProductionOrderItem
                    {
                        RawMaterialId = cementMat.Id,
                        MaterialName = cementMat.Name,
                        RequestedQuantity = 75000.000m,
                        IssuedQuantity = 75000.000m,
                        ConsumedQuantity = 75000.000m,
                        Unit = MeasurementUnit.KilogramAr
                    });
                }

                if (slurryMat != null)
                {
                    pOrder1.Items.Add(new ProductionOrderItem
                    {
                        RawMaterialId = slurryMat.Id,
                        MaterialName = slurryMat.Name,
                        RequestedQuantity = 25000.000m,
                        IssuedQuantity = 25000.000m,
                        ConsumedQuantity = 25000.000m,
                        Unit = MeasurementUnit.KilogramAr
                    });
                }

                await db.ProductionOrders.AddAsync(pOrder1, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                var pBatch1 = new ProductionBatch
                {
                    BatchNumber = "BATCH-2026-0001",
                    ProductionOrderId = pOrder1.Id,
                    ProductionReferenceNumber = 1,
                    CurrentStage = "التشكيل والصب",
                    Status = "IN_PROGRESS",
                    QualityHold = false,
                    TotalInputQuantity = 100000.000m,
                    TotalOutputQuantity = 92000.000m,
                    TotalWasteQuantity = 8000.000m,
                    StartedAt = DateTime.UtcNow.AddDays(-2),
                    ResponsibleEmployee = "Eng. Hesham Farouk (مدير الإنتاج)",
                    CreatedAt = DateTime.UtcNow.AddDays(-2),
                    CreatedBy = "prod_manager"
                };

                await db.ProductionBatches.AddAsync(pBatch1, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                // Add demo outputs: 1 Semi-Finished, 1 Finished, 1 Recoverable Waste
                var out1 = new ProductionOutput
                {
                    OutputNumber = "OUT-2026-0001",
                    ProductionOrderId = pOrder1.Id,
                    ProductionBatchId = pBatch1.Id,
                    ProductionReferenceNumber = 1,
                    ProductName = "حجر واجهات بيج نخب أول - معالج نصف مصنع",
                    Classification = "SEMI_FINISHED",
                    Quantity = 40000.000m,
                    Unit = MeasurementUnit.KilogramAr,
                    ProductionStage = "التشكيل والصب",
                    NextStage = "المعالجة الكيميائية والتجفيف",
                    DestinationStorageLocationId = loc?.Id,
                    DestinationStorageLocationName = loc?.Name,
                    LaboratoryConformityStatus = "NOT_APPLICABLE",
                    ResponsibleEmployee = "Ahmed Nabil (مسؤول خط الإنتاج والتشغيل)",
                    CreatedAt = DateTime.UtcNow.AddDays(-1),
                    CreatedBy = "prod_employee"
                };

                var out2 = new ProductionOutput
                {
                    OutputNumber = "OUT-2026-0002",
                    ProductionOrderId = pOrder1.Id,
                    ProductionBatchId = pBatch1.Id,
                    ProductionReferenceNumber = 1,
                    ProductName = "حجر صناعي واجهات بيج نخب أول تام الصنع",
                    Classification = "FINISHED",
                    Quantity = 52000.000m,
                    Unit = MeasurementUnit.KilogramAr,
                    ProductionStage = "المرحلة النهائية",
                    DestinationStorageLocationId = loc?.Id,
                    DestinationStorageLocationName = loc?.Name,
                    LaboratoryConformityStatus = "CONFORMS",
                    ResponsibleEmployee = "Eng. Hesham Farouk (مدير الإنتاج)",
                    CreatedAt = DateTime.UtcNow.AddHours(-12),
                    CreatedBy = "prod_manager"
                };

                var out3 = new ProductionOutput
                {
                    OutputNumber = "OUT-2026-0003",
                    ProductionOrderId = pOrder1.Id,
                    ProductionBatchId = pBatch1.Id,
                    ProductionReferenceNumber = 1,
                    ProductName = "كسارة وركام خرساني مسترد لإعادة التدوير",
                    Classification = "RECOVERABLE_WASTE",
                    Quantity = 8000.000m,
                    Unit = MeasurementUnit.KilogramAr,
                    ProductionStage = "المرحلة النهائية",
                    DestinationStorageLocationId = loc?.Id,
                    DestinationStorageLocationName = loc?.Name,
                    LaboratoryConformityStatus = "NOT_APPLICABLE",
                    ResponsibleEmployee = "Ahmed Nabil (مسؤول خط الإنتاج والتشغيل)",
                    CreatedAt = DateTime.UtcNow.AddHours(-10),
                    CreatedBy = "prod_employee"
                };

                await db.ProductionOutputs.AddRangeAsync(new[] { out1, out2, out3 }, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                // Update sequence next values
                var ordSeq = await db.ProductionSequences.FirstOrDefaultAsync(s => s.SequenceType == "ORDER", cts.Token);
                if (ordSeq != null) ordSeq.NextValue = 2;

                var batSeq = await db.ProductionSequences.FirstOrDefaultAsync(s => s.SequenceType == "BATCH", cts.Token);
                if (batSeq != null) batSeq.NextValue = 2;

                var outSeq = await db.ProductionSequences.FirstOrDefaultAsync(s => s.SequenceType == "OUTPUT", cts.Token);
                if (outSeq != null) outSeq.NextValue = 4;

                await db.SaveChangesAsync(cts.Token);
            }

            // Seed initial Storage Transactions if table is empty
            if (!await db.StorageTransactions.AnyAsync(cts.Token))
            {
                logger.LogInformation("Seeding initial storage transactions...");
                var tx1 = new StorageTransaction
                {
                    MovementNumber = 5001,
                    TransactionDate = DateTime.UtcNow.AddDays(-2),
                    ServiceType = "إضافة",
                    ReferenceNumber = 7001,
                    PONumber = "PO-2026-FS-101",
                    IncomingQuantity = 150000.000m,
                    OutgoingQuantity = 0.000m,
                    OpeningBalance = 0.000m,
                    ClosingBalance = 150000.000m,
                    StorageLocation = "مستودع الخامات الرئيسي (صوامع وتخزين الركام)",
                    ReceivingEmployee = "Storage & Factory Operations Manager",
                    Notes = "رصيد افتتاحي وتوريد مواد خام خرسانية معتمد",
                    CreatedAt = DateTime.UtcNow.AddDays(-2),
                    TransportationMovements = new List<StorageTransactionMovement>
                    {
                        new() { TransportationMovementNumber = 1001 },
                        new() { TransportationMovementNumber = 1002 }
                    }
                };

                var tx2 = new StorageTransaction
                {
                    MovementNumber = 5002,
                    TransactionDate = DateTime.UtcNow.AddDays(-1),
                    ServiceType = "صرف",
                    ReferenceNumber = 7002,
                    PONumber = "PO-2026-FS-101",
                    IncomingQuantity = 0.000m,
                    OutgoingQuantity = 35500.000m,
                    OpeningBalance = 150000.000m,
                    ClosingBalance = 114500.000m,
                    StorageLocation = "مستودع الخامات الرئيسي (صوامع وتخزين الركام)",
                    ReceivingEmployee = "Storage & Factory Operations Manager",
                    Notes = "صرف مواد لخط إنتاج الصب الجاهز",
                    CreatedAt = DateTime.UtcNow.AddDays(-1),
                    TransportationMovements = new List<StorageTransactionMovement>
                    {
                        new() { TransportationMovementNumber = 1003 }
                    }
                };

                await db.StorageTransactions.AddRangeAsync(new[] { tx1, tx2 }, cts.Token);
            }

            // Seed initial Purchase Orders if table is empty
            if (!await db.PurchaseOrders.AnyAsync(cts.Token))
            {
                logger.LogInformation("Seeding initial Purchase Orders for Finance Department...");
                var po1 = new PurchaseOrder
                {
                    PONumber = "PO-2026-9810",
                    Supplier = "Suez Quarry Sector 4",
                    OrderDate = DateTime.UtcNow.AddDays(-10),
                    Quantity = 200000.000m,
                    RemainingQuantity = 200000.000m,
                    Destination = "Factory Sector B - Precast Yard",
                    PricePerTon = 1.4500m,
                    TotalValue = 200000.000m * 1.4500m, // 290,000.00 EGP
                    InvoiceNumber = "FS-2026-INV-892",
                    Notes = "توريد خرسانة مسلحة C35/45 - موقع البرج الإداري بالعاصمة الإدارية",
                    CreatedAt = DateTime.UtcNow.AddDays(-10)
                };

                var po2 = new PurchaseOrder
                {
                    PONumber = "PO-2026-FS-101",
                    Supplier = "FaceStone Raw Materials & Silos",
                    OrderDate = DateTime.UtcNow.AddDays(-12),
                    Quantity = 300000.000m,
                    RemainingQuantity = 300000.000m,
                    Destination = "Cairo Factory - Main Silos",
                    PricePerTon = 1.2000m,
                    TotalValue = 300000.000m * 1.2000m, // 360,000.00 EGP
                    InvoiceNumber = "FS-2026-INV-750",
                    Notes = "رصيد وتوريد مواد خام خرسانية ومواد إسمنتية معتمدة للصوامع",
                    CreatedAt = DateTime.UtcNow.AddDays(-12)
                };

                var po3 = new PurchaseOrder
                {
                    PONumber = "PO-2026-ST-001",
                    Supplier = "Misr Concrete Technologies",
                    OrderDate = DateTime.UtcNow.AddDays(-8),
                    Quantity = 150000.000m,
                    RemainingQuantity = 150000.000m,
                    Destination = "Cairo Factory - Chemical Additives Plant",
                    PricePerTon = 1.8500m,
                    TotalValue = 150000.000m * 1.8500m, // 277,500.00 EGP
                    InvoiceNumber = "FS-2026-INV-810",
                    Notes = "عقد توريد إضافات خرسانية فائقة الأداء للمشروعات التخصصية",
                    CreatedAt = DateTime.UtcNow.AddDays(-8)
                };

                var po4 = new PurchaseOrder
                {
                    PONumber = "PO-2026-TR-001",
                    Supplier = "Sinai Aggregates Company",
                    OrderDate = DateTime.UtcNow.AddDays(-7),
                    Quantity = 100000.000m,
                    RemainingQuantity = 100000.000m,
                    Destination = "Ain Sokhna Port Logistics Hub",
                    PricePerTon = 0.9500m,
                    TotalValue = 100000.000m * 0.9500m, // 95,000.00 EGP
                    InvoiceNumber = "FS-2026-INV-815",
                    Notes = "ركام وسن خرساني متدرج قطاع سيناء والمنطقة الشرقية",
                    CreatedAt = DateTime.UtcNow.AddDays(-7)
                };

                var po5 = new PurchaseOrder
                {
                    PONumber = "po-01",
                    Supplier = "محجر السويس",
                    OrderDate = DateTime.UtcNow.AddDays(-5),
                    Quantity = 120000.000m,
                    RemainingQuantity = 120000.000m,
                    Destination = "Factory Sector C - Silos & Aggregate Storage",
                    PricePerTon = 1.3500m,
                    TotalValue = 120000.000m * 1.3500m, // 162,000.00 EGP
                    InvoiceNumber = null,
                    Notes = "أمر توريد تجريبي جاري استكمال مستندات الفاتورة",
                    CreatedAt = DateTime.UtcNow.AddDays(-5)
                };

                var po6 = new PurchaseOrder
                {
                    PONumber = "123",
                    Supplier = "orascom",
                    OrderDate = DateTime.UtcNow.AddDays(-3),
                    Quantity = 50000.000m,
                    RemainingQuantity = 50000.000m,
                    Destination = "Factory Sector B - Precast Yard",
                    PricePerTon = 2.1000m,
                    TotalValue = 50000.000m * 2.1000m, // 105,000.00 EGP
                    InvoiceNumber = null,
                    Notes = "خرسانة عالية الإجهاد HPC قيد الفحص المعملي",
                    CreatedAt = DateTime.UtcNow.AddDays(-3)
                };

                var po7 = new PurchaseOrder
                {
                    PONumber = "578",
                    Supplier = "orascom",
                    OrderDate = DateTime.UtcNow.AddDays(-2),
                    Quantity = 60000.000m,
                    RemainingQuantity = 60000.000m,
                    Destination = "6th of October Industrial Complex",
                    PricePerTon = 2.0500m,
                    TotalValue = 60000.000m * 2.0500m, // 123,000.00 EGP
                    InvoiceNumber = "FS-2026-INV-902",
                    Notes = "إسمنت بورتلاندي 42.5N معتمد",
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                };

            }

            // Ensure PO-100 and PO-200 exist for Transportation testing
            if (!await db.PurchaseOrders.AnyAsync(p => p.PONumber == "PO-100", cts.Token))
            {
                await db.PurchaseOrders.AddAsync(new PurchaseOrder
                {
                    PONumber = "PO-100",
                    Supplier = "FaceStone Concrete Solutions",
                    OrderDate = DateTime.UtcNow.AddDays(-1),
                    Quantity = 20000000.000m,
                    RemainingQuantity = 20000000.000m,
                    Destination = "Cairo Factory",
                    PricePerTon = 1.2000m,
                    TotalValue = 20000000.000m * 1.2000m,
                    InvoiceNumber = "FS-PO-100-INV",
                    Notes = "أمر شراء معتمد لاختبارات النقل المتتابعة"
                }, cts.Token);
            }

            if (!await db.PurchaseOrders.AnyAsync(p => p.PONumber == "PO-200", cts.Token))
            {
                await db.PurchaseOrders.AddAsync(new PurchaseOrder
                {
                    PONumber = "PO-200",
                    Supplier = "Suez Quarry Sector",
                    OrderDate = DateTime.UtcNow.AddDays(-1),
                    Quantity = 20000000.000m,
                    RemainingQuantity = 20000000.000m,
                    Destination = "Cairo Factory",
                    PricePerTon = 1.4000m,
                    TotalValue = 20000000.000m * 1.4000m,
                    InvoiceNumber = "FS-PO-200-INV",
                    Notes = "أمر شراء معتمد لاختبارات النقل المتتابعة"
                }, cts.Token);
            }

            if (!await db.PurchaseOrders.AnyAsync(p => p.PONumber == "PO-300", cts.Token))
            {
                await db.PurchaseOrders.AddAsync(new PurchaseOrder
                {
                    PONumber = "PO-300",
                    Supplier = "FaceStone Concrete Solutions",
                    OrderDate = DateTime.UtcNow.AddDays(-1),
                    Quantity = 50000000.000m,
                    RemainingQuantity = 50000000.000m,
                    Destination = "Cairo Factory",
                    PricePerTon = 1.2000m,
                    TotalValue = 50000000.000m * 1.2000m,
                    InvoiceNumber = "FS-PO-300-INV",
                    Notes = "أمر شراء معتمد لاختبارات النقل المتتابعة"
                }, cts.Token);
            }

            if (!await db.PurchaseOrders.AnyAsync(p => p.PONumber == "PO-400", cts.Token))
            {
                await db.PurchaseOrders.AddAsync(new PurchaseOrder
                {
                    PONumber = "PO-400",
                    Supplier = "Suez Quarry Sector",
                    OrderDate = DateTime.UtcNow.AddDays(-1),
                    Quantity = 50000000.000m,
                    RemainingQuantity = 50000000.000m,
                    Destination = "Cairo Factory",
                    PricePerTon = 1.4000m,
                    TotalValue = 50000000.000m * 1.4000m,
                    InvoiceNumber = "FS-PO-400-INV",
                    Notes = "أمر شراء معتمد لاختبارات النقل المتتابعة"
                }, cts.Token);
            }

            // ========================================================================
            // FAKE TEST DATA (Requirement 5: Clearly identifiable fake test data)
            // Stored in the existing source tables; used to test Management monitoring.
            // ========================================================================
            if (!await db.PurchaseOrders.AnyAsync(p => p.PONumber == "TEST-PO-001", cts.Token))
            {
                logger.LogInformation("Seeding clearly identifiable fake test POs and supplier records...");
                var testPo1 = new PurchaseOrder
                {
                    PONumber = "TEST-PO-001",
                    Supplier = "TEST-SUPPLIER-001",
                    OrderDate = DateTime.UtcNow.AddDays(-4),
                    Quantity = 500000.000m,
                    RemainingQuantity = 320000.000m,
                    Destination = "مصنع حلوان - قطاع ج",
                    PricePerTon = 1.5000m,
                    TotalValue = 750000.00m,
                    PaymentStatus = "مدفوع جزئياً",
                    InvoiceNumber = "INV-TEST-001",
                    Notes = "أمر شراء تجريبي معتمد لاختبار منظومة المراقبة والإدارة",
                    CreatedAt = DateTime.UtcNow.AddDays(-4)
                };

                var testPo2 = new PurchaseOrder
                {
                    PONumber = "TEST-PO-002",
                    Supplier = "TEST-SUPPLIER-002",
                    OrderDate = DateTime.UtcNow.AddDays(-2),
                    Quantity = 300000.000m,
                    RemainingQuantity = 300000.000m,
                    Destination = "صوامع الإسمنت الرئيسية",
                    PricePerTon = 1.8000m,
                    TotalValue = 540000.00m,
                    PaymentStatus = "غير مدفوع",
                    InvoiceNumber = "INV-TEST-002",
                    Notes = "أمر شراء تجريبي غير مسدد لاختبار تنوع حالات الدفع",
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                };

                await db.PurchaseOrders.AddRangeAsync(new[] { testPo1, testPo2 }, cts.Token);
            }

            // Fake Transportation Transactions
            if (!await db.Transportations.AnyAsync(t => t.PONumber == "TEST-PO-001", cts.Token))
            {
                logger.LogInformation("Seeding fake transportation transactions...");
                var transTx1 = new Transportation
                {
                    TransactionNumber = 8801,
                    TransactionDate = DateTime.UtcNow.AddHours(-18),
                    CarNumber = "ت س ت 1234",
                    DriverName = "سائق تجريبي - أحمد فؤاد",
                    Source = "محاجر بني سويف - قطاع الاختبار",
                    PONumber = "TEST-PO-001",
                    CompanyName = "TEST-SUPPLIER-001",
                    MaterialType = "سن وركام خرساني تدرج 1",
                    ExpectedWeight = 100000.000m,
                    WeightBeforeLoading = 36500.000m,
                    WeightWhenEnteringFactory = 135000.000m,
                    WeightWhenExitingFactory = 36500.000m,
                    InternalWeight = 98500.000m,
                    ExternalLoadedWeight = 136500.000m,
                    ExternalEmptyWeight = 36500.000m,
                    ExternalNetWeight = 100000.000m,
                    NetWeight = 98500.000m,
                    WasteQuantity = 1500.000m, // Difference example
                    Destination = "مصنع حلوان - قطاع ج",
                    TransactionStatus = "Approved",
                    ReceivingStatus = "Approved / Accepted",
                    DepartureTime = DateTime.UtcNow.AddHours(-22),
                    ArrivalTime = DateTime.UtcNow.AddHours(-19),
                    ShippingDurationMinutes = 180,
                    InternalWeighbridgeCode = "WB-INT-TEST-01",
                    ExternalWeighbridgeCode = "WB-EXT-TEST-01",
                    Notes = "حركة نقل تجريبية معتمدة توضح فرق الميزان وهالك النقل (1,500 كجم)",
                    DateOfSubmit = DateTime.UtcNow.AddHours(-18)
                };

                var transTx2 = new Transportation
                {
                    TransactionNumber = 8802,
                    TransactionDate = DateTime.UtcNow.AddHours(-8),
                    CarNumber = "ت س ت 5678",
                    DriverName = "سائق تجريبي - محمود علي",
                    Source = "محاجر بني سويف - قطاع الاختبار",
                    PONumber = "TEST-PO-001",
                    CompanyName = "TEST-SUPPLIER-001",
                    MaterialType = "سن وركام خرساني تدرج 1",
                    ExpectedWeight = 81500.000m,
                    WeightBeforeLoading = 34000.000m,
                    WeightWhenEnteringFactory = 115500.000m,
                    WeightWhenExitingFactory = 34000.000m,
                    InternalWeight = 81500.000m,
                    ExternalLoadedWeight = 115500.000m,
                    ExternalEmptyWeight = 34000.000m,
                    ExternalNetWeight = 81500.000m,
                    NetWeight = 81500.000m,
                    WasteQuantity = 0.000m,
                    Destination = "مصنع حلوان - قطاع ج",
                    TransactionStatus = "Approved",
                    ReceivingStatus = "Approved / Accepted",
                    DepartureTime = DateTime.UtcNow.AddHours(-11),
                    ArrivalTime = DateTime.UtcNow.AddHours(-9),
                    ShippingDurationMinutes = 120,
                    InternalWeighbridgeCode = "WB-INT-TEST-02",
                    ExternalWeighbridgeCode = "WB-EXT-TEST-02",
                    Notes = "حركة نقل تجريبية ثانية مطابقة تماماً دون هالك",
                    DateOfSubmit = DateTime.UtcNow.AddHours(-8)
                };

                var transTx3 = new Transportation
                {
                    TransactionNumber = 8803,
                    TransactionDate = DateTime.UtcNow.AddHours(-2),
                    CarNumber = "ت س ت 9999",
                    DriverName = "سائق تجريبي - حسن إبراهيم",
                    Source = "صوامع السويس الحديثة",
                    PONumber = "TEST-PO-002",
                    CompanyName = "TEST-SUPPLIER-002",
                    MaterialType = "إسمنت بورتلاندي فائق",
                    ExpectedWeight = 50000.000m,
                    WeightBeforeLoading = 32800.000m,
                    WeightWhenEnteringFactory = 82000.000m,
                    WeightWhenExitingFactory = 32800.000m,
                    InternalWeight = 49200.000m,
                    ExternalLoadedWeight = 82800.000m,
                    ExternalEmptyWeight = 32800.000m,
                    ExternalNetWeight = 50000.000m,
                    NetWeight = 49200.000m,
                    WasteQuantity = 800.000m,
                    Destination = "صوامع الإسمنت الرئيسية",
                    TransactionStatus = "InTransit",
                    ReceivingStatus = "قيد المراجعة",
                    DepartureTime = DateTime.UtcNow.AddHours(-3),
                    ArrivalTime = DateTime.UtcNow.AddHours(-2),
                    ShippingDurationMinutes = 60,
                    InternalWeighbridgeCode = "WB-INT-TEST-03",
                    ExternalWeighbridgeCode = "WB-EXT-TEST-03",
                    Notes = "شحنة تجريبية قيد المراجعة والاستلام",
                    DateOfSubmit = DateTime.UtcNow.AddHours(-2)
                };

                await db.Transportations.AddRangeAsync(new[] { transTx1, transTx2, transTx3 }, cts.Token);
            }

            // Fake Storage Transactions
            if (!await db.StorageTransactions.AnyAsync(s => s.PONumber == "TEST-PO-001", cts.Token))
            {
                logger.LogInformation("Seeding fake storage transactions...");
                var st1 = new StorageTransaction
                {
                    MovementNumber = 8901,
                    TransactionDate = DateTime.UtcNow.AddHours(-16),
                    Action = "Import",
                    ServiceType = "إضافة",
                    ReferenceNumber = 8901,
                    PONumber = "TEST-PO-001",
                    Material = "سن وركام خرساني تدرج 1",
                    IncomingQuantity = 180000.000m,
                    OutgoingQuantity = 0.000m,
                    OpeningBalance = 200000.000m,
                    ClosingBalance = 380000.000m,
                    StorageLocation = "مستودع الخامات الرئيسي - قطاع C",
                    ReceivingEmployee = "أمين مخزن تجريبي - هاني شاكر",
                    InternalWeighbridgeReference = "WB-REF-TEST-01",
                    InternalLoadedWeight = 216500.000m,
                    InternalEmptyWeight = 36500.000m,
                    InternalNetWeight = 180000.000m,
                    HasExternalWeighbridge = true,
                    ExternalWeighbridgeReference = "WB-EXT-REF-01",
                    ExternalLoadedWeight = 216500.000m,
                    ExternalEmptyWeight = 36500.000m,
                    ExternalNetWeight = 180000.000m,
                    IsExportRelatedToPO = false,
                    Notes = "إيداع مخزني تجريبي معتمد مرتبط بأمر الشراء TEST-PO-001",
                    CreatedAt = DateTime.UtcNow.AddHours(-16)
                };

                var st2 = new StorageTransaction
                {
                    MovementNumber = 8902,
                    TransactionDate = DateTime.UtcNow.AddHours(-6),
                    Action = "Export",
                    ServiceType = "صرف",
                    ReferenceNumber = 8902,
                    PONumber = "TEST-PO-001",
                    Material = "سن وركام خرساني تدرج 1",
                    IncomingQuantity = 0.000m,
                    OutgoingQuantity = 40000.000m,
                    OpeningBalance = 380000.000m,
                    ClosingBalance = 340000.000m,
                    StorageLocation = "مستودع الخامات الرئيسي - قطاع C",
                    ReceivingEmployee = "أمين مخزن تجريبي - هاني شاكر",
                    InternalWeighbridgeReference = "WB-REF-TEST-02",
                    InternalLoadedWeight = 74000.000m,
                    InternalEmptyWeight = 34000.000m,
                    InternalNetWeight = 40000.000m,
                    HasExternalWeighbridge = false,
                    IsExportRelatedToPO = true,
                    Notes = "صرف مخزني تجريبي لصالح خط خلط الخرسانة الجاهزة مرتبط بأمر الشراء TEST-PO-001",
                    CreatedAt = DateTime.UtcNow.AddHours(-6)
                };

                var st3 = new StorageTransaction
                {
                    MovementNumber = 8903,
                    TransactionDate = DateTime.UtcNow.AddHours(-2),
                    Action = "Import",
                    ServiceType = "إضافة",
                    ReferenceNumber = 8903,
                    PONumber = null,
                    Material = "إضافات خرسانية كيميائية",
                    IncomingQuantity = 25000.000m,
                    OutgoingQuantity = 0.000m,
                    OpeningBalance = 50000.000m,
                    ClosingBalance = 75000.000m,
                    StorageLocation = "مستودع الكيماويات والمحسنات",
                    ReceivingEmployee = "مسؤول المستودع - خالد سالم",
                    InternalWeighbridgeReference = "WB-REF-TEST-03",
                    InternalLoadedWeight = 55000.000m,
                    InternalEmptyWeight = 30000.000m,
                    InternalNetWeight = 25000.000m,
                    HasExternalWeighbridge = false,
                    IsExportRelatedToPO = false,
                    Notes = "وارد مخزني مستقل غير مربوط بأمر شراء",
                    CreatedAt = DateTime.UtcNow.AddHours(-2)
                };

                await db.StorageTransactions.AddRangeAsync(new[] { st1, st2, st3 }, cts.Token);
            }

            // Fake Finance Records (Payment, Expense, Bank Transaction)
            if (!await db.FinancePayments.AnyAsync(fp => fp.PONumber == "TEST-PO-001", cts.Token))
            {
                logger.LogInformation("Seeding fake finance payments and expenses...");
                await db.FinancePayments.AddAsync(new FinancePayment
                {
                    PONumber = "TEST-PO-001",
                    Amount = 270000.00m,
                    PaymentDate = DateTime.UtcNow.AddDays(-1),
                    PaidBy = "المحاسب المالي",
                    PaymentMethod = "تحويل بنكي",
                    Notes = "سداد دفعة نقدية بنكية عن كمية 180 طن مستلمة بأمر الشراء TEST-PO-001",
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                }, cts.Token);
            }

            if (!await db.Expenses.AnyAsync(e => e.ReferenceNumber == "CHK-TEST-001", cts.Token))
            {
                await db.Expenses.AddAsync(new Expense
                {
                    ExpenseDate = DateTime.UtcNow.AddDays(-2),
                    Category = "النقل واللوجستيات",
                    Amount = 14500.00m,
                    Title = "مصاريف شحن واختبارات معملية - TEST-EXP-001",
                    Beneficiary = "معمل ضبط الجودة الهندسي",
                    PaymentMethod = "شيك",
                    ReferenceNumber = "CHK-TEST-001",
                    CreatedBy = "sarah@facestone.com",
                    Notes = "سداد تكاليف فحص وضبط جودة الركام والشحنات",
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                }, cts.Token);
            }

            if (!await db.BankTransactions.AnyAsync(b => b.ReferenceNumber == "TRF-TEST-8891", cts.Token))
            {
                await db.BankTransactions.AddAsync(new BankTransaction
                {
                    TransactionDate = DateTime.UtcNow.AddDays(-1),
                    BankName = "البنك الأهلي المصري",
                    TransactionType = "تحويل بنكي",
                    Direction = "Out",
                    Amount = 270000.00m,
                    Description = "سداد دفعة للمورد TEST-SUPPLIER-001 عن أمر الشراء TEST-PO-001",
                    ReferenceNumber = "TRF-TEST-8891",
                    CreatedBy = "sarah@facestone.com",
                    Notes = "معاملة بنكية صادرة مؤكدة بالإشعار البنكي",
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                }, cts.Token);
            }

            // Legacy test employee rows removed — preserve genuine business and operational history.

            // ========================================================================
            // CONTROL & MONITORING TEST DATA (Requirement 18: Clearly identifiable TEST data)
            // - TEST-PO-CM-001
            // - One pending Transportation form (TEST-TRANSPORT-001)
            // - One pending Storage form (TEST-STORAGE-001)
            // - One approved form (TEST-TRANSPORT-002 / APPROVED)
            // - One rejected form (TEST-TRANSPORT-003 / REJECTED with reason)
            // ========================================================================
            if (!await db.PurchaseOrders.AnyAsync(p => p.PONumber == "TEST-PO-CM-001", cts.Token))
            {
                logger.LogInformation("Seeding Control & Monitoring test purchase order and verification records...");
                var cmPo = new PurchaseOrder
                {
                    PONumber = "TEST-PO-CM-001",
                    Supplier = "شركة السويس للركام والمحاجر (مورد تجريبي)",
                    OrderDate = DateTime.UtcNow.AddDays(-3),
                    Quantity = 500000.000m,
                    RemainingQuantity = 475000.000m,
                    Destination = "مصنع حلوان - قطاع ج",
                    PricePerTon = 1.6000m,
                    TotalValue = 800000.00m,
                    PaymentStatus = "غير مدفوع",
                    InvoiceNumber = "INV-CM-TEST-001",
                    Notes = "أمر شراء تجريبي مخصص للتحقق من تدفقات الرقابة والمتابعة",
                    CreatedAt = DateTime.UtcNow.AddDays(-3)
                };
                await db.PurchaseOrders.AddAsync(cmPo, cts.Token);
                await db.SaveChangesAsync(cts.Token);
            }

            // 1. One Pending Transportation Form (TEST-TRANSPORT-001)
            if (!await db.Transportations.AnyAsync(t => t.PONumber == "TEST-PO-CM-001" && t.TransactionNumber == 9901, cts.Token))
            {
                var transPending = new Transportation
                {
                    TransactionNumber = 9901,
                    TransactionDate = DateTime.UtcNow.AddHours(-3),
                    CarNumber = "ن ق ل 1001",
                    DriverName = "أحمد رضوان (سائق تجريبي)",
                    Source = "محجر السويس قطاع 2",
                    PONumber = "TEST-PO-CM-001",
                    CompanyName = "شركة السويس للركام والمحاجر (مورد تجريبي)",
                    MaterialType = "سن وركام خرساني تدرج 1",
                    ExpectedWeight = 25000.000m,
                    WeightBeforeLoading = 15000.000m,
                    WeightWhenEnteringFactory = 40000.000m,
                    WeightWhenExitingFactory = 15000.000m,
                    InternalWeight = 25000.000m,
                    ExternalLoadedWeight = 40000.000m,
                    ExternalEmptyWeight = 15000.000m,
                    ExternalNetWeight = 25000.000m,
                    NetWeight = 25000.000m,
                    WasteQuantity = 0.000m,
                    Destination = "مصنع حلوان - قطاع ج",
                    TransactionStatus = "Pending",
                    ReceivingStatus = "قيد المراجعة",
                    DepartureTime = DateTime.UtcNow.AddHours(-4),
                    ArrivalTime = DateTime.UtcNow.AddHours(-3),
                    ShippingDurationMinutes = 60,
                    InternalWeighbridgeCode = "WB-INT-CM-01",
                    ExternalWeighbridgeCode = "WB-EXT-CM-01",
                    ApprovalStatus = "PENDING",
                    SubmittedBy = "transport_manager",
                    Notes = "نموذج نقل تجريبي قيد المراجعة (TEST-TRANSPORT-001)",
                    DateOfSubmit = DateTime.UtcNow.AddHours(-3)
                };
                await db.Transportations.AddAsync(transPending, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                await db.FormApprovalHistories.AddAsync(new FormApprovalHistory
                {
                    FormType = "Transportation",
                    FormId = transPending.Id,
                    PONumber = transPending.PONumber,
                    TransactionOrMovementNumber = transPending.TransactionNumber.ToString(),
                    PreviousStatus = "NONE",
                    NewStatus = "PENDING",
                    Action = "SUBMITTED",
                    ActorName = "Transportation Manager",
                    ActorRole = "TRANSPORTATION_MANAGER",
                    Comment = "تم إرسال نموذج النقل بانتظار مراجعة قسم التحكم والمراقبة",
                    Timestamp = DateTime.UtcNow.AddHours(-3)
                }, cts.Token);
            }

            // 2. One Pending Storage Form (TEST-STORAGE-001)
            if (!await db.StorageTransactions.AnyAsync(s => s.PONumber == "TEST-PO-CM-001" && s.MovementNumber == 9902, cts.Token))
            {
                var storagePending = new StorageTransaction
                {
                    MovementNumber = 9902,
                    TransactionDate = DateTime.UtcNow.AddHours(-2),
                    Action = "Import",
                    ServiceType = "إضافة",
                    ReferenceNumber = 9902,
                    PONumber = "TEST-PO-CM-001",
                    Material = "سن وركام خرساني تدرج 1",
                    IncomingQuantity = 25000.000m,
                    OutgoingQuantity = 0.000m,
                    OpeningBalance = 100000.000m,
                    ClosingBalance = 125000.000m,
                    StorageLocation = "مستودع الخامات الرئيسي - قطاع C",
                    ReceivingEmployee = "أمين المخزن التجريبي",
                    InternalWeighbridgeReference = "WB-REF-CM-02",
                    InternalLoadedWeight = 40000.000m,
                    InternalEmptyWeight = 15000.000m,
                    InternalNetWeight = 25000.000m,
                    HasExternalWeighbridge = false,
                    IsExportRelatedToPO = false,
                    ApprovalStatus = "PENDING",
                    CreatedBy = "storage_manager",
                    Notes = "نموذج مخزن تجريبي قيد المراجعة (TEST-STORAGE-001)",
                    CreatedAt = DateTime.UtcNow.AddHours(-2)
                };
                await db.StorageTransactions.AddAsync(storagePending, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                await db.FormApprovalHistories.AddAsync(new FormApprovalHistory
                {
                    FormType = "Storage",
                    FormId = storagePending.Id,
                    PONumber = storagePending.PONumber,
                    TransactionOrMovementNumber = storagePending.MovementNumber.ToString(),
                    PreviousStatus = "NONE",
                    NewStatus = "PENDING",
                    Action = "SUBMITTED",
                    ActorName = "Storage Manager",
                    ActorRole = "STORAGE_MANAGER",
                    Comment = "تم إرسال حركة المستودع بانتظار مراجعة قسم التحكم والمراقبة",
                    Timestamp = DateTime.UtcNow.AddHours(-2)
                }, cts.Token);
            }

            // 3. One Approved Form (Transportation)
            if (!await db.Transportations.AnyAsync(t => t.PONumber == "TEST-PO-CM-001" && t.TransactionNumber == 9903, cts.Token))
            {
                var transApproved = new Transportation
                {
                    TransactionNumber = 9903,
                    TransactionDate = DateTime.UtcNow.AddHours(-5),
                    CarNumber = "ن ق ل 1002",
                    DriverName = "طارق سليم (سائق تجريبي)",
                    Source = "محجر السويس قطاع 2",
                    PONumber = "TEST-PO-CM-001",
                    CompanyName = "شركة السويس للركام والمحاجر (مورد تجريبي)",
                    MaterialType = "سن وركام خرساني تدرج 1",
                    ExpectedWeight = 25000.000m,
                    WeightBeforeLoading = 14500.000m,
                    WeightWhenEnteringFactory = 39500.000m,
                    WeightWhenExitingFactory = 14500.000m,
                    InternalWeight = 25000.000m,
                    ExternalLoadedWeight = 39500.000m,
                    ExternalEmptyWeight = 14500.000m,
                    ExternalNetWeight = 25000.000m,
                    NetWeight = 25000.000m,
                    WasteQuantity = 0.000m,
                    Destination = "مصنع حلوان - قطاع ج",
                    TransactionStatus = "Approved",
                    ReceivingStatus = "Approved / Accepted",
                    DepartureTime = DateTime.UtcNow.AddHours(-6),
                    ArrivalTime = DateTime.UtcNow.AddHours(-5),
                    ShippingDurationMinutes = 60,
                    InternalWeighbridgeCode = "WB-INT-CM-03",
                    ExternalWeighbridgeCode = "WB-EXT-CM-03",
                    ApprovalStatus = "APPROVED",
                    ReviewedBy = "Control & Monitoring Employee",
                    ReviewedAt = DateTime.UtcNow.AddHours(-4),
                    SubmittedBy = "transport_manager",
                    Notes = "نموذج نقل تجريبي معتمد مسبقاً (TEST-TRANSPORT-002)",
                    DateOfSubmit = DateTime.UtcNow.AddHours(-5)
                };
                await db.Transportations.AddAsync(transApproved, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                await db.FormApprovalHistories.AddRangeAsync(new[]
                {
                    new FormApprovalHistory
                    {
                        FormType = "Transportation",
                        FormId = transApproved.Id,
                        PONumber = transApproved.PONumber,
                        TransactionOrMovementNumber = transApproved.TransactionNumber.ToString(),
                        PreviousStatus = "NONE",
                        NewStatus = "PENDING",
                        Action = "SUBMITTED",
                        ActorName = "Transportation Manager",
                        ActorRole = "TRANSPORTATION_MANAGER",
                        Comment = "تم إرسال نموذج النقل",
                        Timestamp = DateTime.UtcNow.AddHours(-5)
                    },
                    new FormApprovalHistory
                    {
                        FormType = "Transportation",
                        FormId = transApproved.Id,
                        PONumber = transApproved.PONumber,
                        TransactionOrMovementNumber = transApproved.TransactionNumber.ToString(),
                        PreviousStatus = "PENDING",
                        NewStatus = "APPROVED",
                        Action = "ACCEPTED",
                        ActorName = "Control & Monitoring Employee",
                        ActorRole = "CONTROL_MONITORING",
                        Comment = "تم التحقق ومطابقة أوزان التذاكر مع المرفقات والموافقة",
                        Timestamp = DateTime.UtcNow.AddHours(-4)
                    }
                }, cts.Token);
            }

            // 4. One Rejected Form (Transportation with rejection reason)
            if (!await db.Transportations.AnyAsync(t => t.PONumber == "TEST-PO-CM-001" && t.TransactionNumber == 9904, cts.Token))
            {
                var transRejected = new Transportation
                {
                    TransactionNumber = 9904,
                    TransactionDate = DateTime.UtcNow.AddHours(-4),
                    CarNumber = "ن ق ل 1003",
                    DriverName = "سالم فؤاد (سائق تجريبي)",
                    Source = "محجر السويس قطاع 2",
                    PONumber = "TEST-PO-CM-001",
                    CompanyName = "شركة السويس للركام والمحاجر (مورد تجريبي)",
                    MaterialType = "سن وركام خرساني تدرج 1",
                    ExpectedWeight = 30000.000m,
                    WeightBeforeLoading = 16000.000m,
                    WeightWhenEnteringFactory = 47000.000m,
                    WeightWhenExitingFactory = 16000.000m,
                    InternalWeight = 31000.000m,
                    ExternalLoadedWeight = 46000.000m,
                    ExternalEmptyWeight = 16000.000m,
                    ExternalNetWeight = 30000.000m,
                    NetWeight = 31000.000m,
                    WasteQuantity = 1000.000m,
                    Destination = "مصنع حلوان - قطاع ج",
                    TransactionStatus = "Rejected",
                    ReceivingStatus = "مرفوض",
                    DepartureTime = DateTime.UtcNow.AddHours(-5),
                    ArrivalTime = DateTime.UtcNow.AddHours(-4),
                    ShippingDurationMinutes = 60,
                    InternalWeighbridgeCode = "WB-INT-CM-04",
                    ExternalWeighbridgeCode = "WB-EXT-CM-04",
                    ApprovalStatus = "REJECTED",
                    ReviewedBy = "Control & Monitoring Employee",
                    ReviewedAt = DateTime.UtcNow.AddHours(-3),
                    RejectionReason = "وزن البوليصة لا يطابق المرفق.",
                    SubmittedBy = "transport_manager",
                    Notes = "نموذج نقل تجريبي مرفوض للتصحيح (TEST-TRANSPORT-003)",
                    DateOfSubmit = DateTime.UtcNow.AddHours(-4)
                };
                await db.Transportations.AddAsync(transRejected, cts.Token);
                await db.SaveChangesAsync(cts.Token);

                await db.FormApprovalHistories.AddRangeAsync(new[]
                {
                    new FormApprovalHistory
                    {
                        FormType = "Transportation",
                        FormId = transRejected.Id,
                        PONumber = transRejected.PONumber,
                        TransactionOrMovementNumber = transRejected.TransactionNumber.ToString(),
                        PreviousStatus = "NONE",
                        NewStatus = "PENDING",
                        Action = "SUBMITTED",
                        ActorName = "Transportation Manager",
                        ActorRole = "TRANSPORTATION_MANAGER",
                        Comment = "تم إرسال نموذج النقل",
                        Timestamp = DateTime.UtcNow.AddHours(-4)
                    },
                    new FormApprovalHistory
                    {
                        FormType = "Transportation",
                        FormId = transRejected.Id,
                        PONumber = transRejected.PONumber,
                        TransactionOrMovementNumber = transRejected.TransactionNumber.ToString(),
                        PreviousStatus = "PENDING",
                        NewStatus = "REJECTED",
                        Action = "REJECTED",
                        ActorName = "Control & Monitoring Employee",
                        ActorRole = "CONTROL_MONITORING",
                        Comment = "وزن البوليصة لا يطابق المرفق.",
                        Timestamp = DateTime.UtcNow.AddHours(-3)
                    }
                }, cts.Token);
            }

            // Automatically reconcile and approve any existing pending requests across all departments
            await AutoAcceptExistingPendingRequestsAsync(db, logger, cts.Token);

            // Ensure Official 4 Suppliers, 4 Master Materials, and their assignments
            await EnsureOfficialSuppliersAndMaterialsAsync(db, logger, cts.Token);

            // Synchronize Suppliers from previous departments (Laboratory, Storage, Batches, POs)
            await SynchronizeSuppliersAndPOsAsync(db, logger, cts.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "DbInitializer completed with notice.");
        }
    }

    public static async Task EnsureOfficialSuppliersAndMaterialsAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct = default)
    {
        try
        {
            // 1. Ensure the 4 Official Raw Materials
            var expectedMaterials = LaboratoryPredefinedMaterials.All;
            foreach (var mat in expectedMaterials)
            {
                var existing = await db.RawMaterials.FirstOrDefaultAsync(r => 
                    r.Name.ToLower() == mat.DisplayName.ToLower() ||
                    r.Name.ToLower() == mat.NameAr.ToLower(), ct);
                if (existing == null)
                {
                    db.RawMaterials.Add(new RawMaterial
                    {
                        Name = mat.DisplayName,
                        MaterialType = mat.Classification,
                        InitialQuantity = 0,
                        CreatedAt = DateTime.UtcNow,
                        CreatedBy = "System"
                    });
                }
            }
            await db.SaveChangesAsync(ct);

            // 2. Ensure the 4 Official Suppliers
            var officialSuppliers = new[]
            {
                new { Code = "SUP-0001", Name = "م/ علاء", PrimaryMat = "شيبست / جير", Type = "MECHANICAL" },
                new { Code = "SUP-0002", Name = "م/ محمود جمال", PrimaryMat = "سيليكا", Type = "COMBINED" },
                new { Code = "SUP-0003", Name = "م/ أحمد مصطفى", PrimaryMat = "شيبست", Type = "MECHANICAL" },
                new { Code = "SUP-0004", Name = "أ/ إسلام مكاوي", PrimaryMat = "سيليكا", Type = "COMBINED" }
            };

            foreach (var sup in officialSuppliers)
            {
                var existing = await db.Suppliers.FirstOrDefaultAsync(s => s.Name.ToLower() == sup.Name.ToLower(), ct);
                if (existing == null)
                {
                    db.Suppliers.Add(new Supplier
                    {
                        SupplierCode = sup.Code,
                        Name = sup.Name,
                        PrimaryMaterialName = sup.PrimaryMat,
                        PrimaryMaterialType = sup.Type,
                        SourceDepartment = "LABORATORY & FINANCE",
                        RegistrationDate = DateTime.UtcNow,
                        TotalAmountOwed = 0,
                        TotalAmountPaid = 0,
                        RemainingBalance = 0,
                        IsActive = true,
                        CreatedBy = "System"
                    });
                }
            }
            await db.SaveChangesAsync(ct);

            // 3. Ensure Supplier-Material Assignments
            var supAlaa = await db.Suppliers.FirstOrDefaultAsync(s => s.Name == "م/ علاء", ct);
            var supMahmoud = await db.Suppliers.FirstOrDefaultAsync(s => s.Name == "م/ محمود جمال", ct);
            var supAhmed = await db.Suppliers.FirstOrDefaultAsync(s => s.Name == "م/ أحمد مصطفى", ct);
            var supIslam = await db.Suppliers.FirstOrDefaultAsync(s => s.Name == "أ/ إسلام مكاوي", ct);

            var rawPowder = await db.RawMaterials.FirstOrDefaultAsync(r => r.Name.Contains("ميكرو سيليكا باودر"), ct);
            var rawLiquid = await db.RawMaterials.FirstOrDefaultAsync(r => r.Name.Contains("ميكرو سيليكا سائل"), ct);
            var rawLimestone = await db.RawMaterials.FirstOrDefaultAsync(r => r.Name.Contains("بيكربونات الصوديوم"), ct);

            async Task EnsureAssignment(Supplier? supplier, RawMaterial? rawMat, LaboratoryPredefinedMaterials.PredefinedMaterialItem matItem, string alias)
            {
                if (supplier == null || rawMat == null) return;
                var exists = await db.SupplierMaterials.AnyAsync(sm => sm.SupplierId == supplier.Id && sm.MaterialCode == matItem.Code, ct);
                if (!exists)
                {
                    db.SupplierMaterials.Add(new SupplierMaterial
                    {
                        SupplierId = supplier.Id,
                        RawMaterialId = rawMat.Id,
                        MaterialCode = matItem.Code,
                        MaterialNameAr = matItem.NameAr,
                        MaterialNameEn = matItem.NameEn,
                        DisplayName = matItem.DisplayName,
                        MaterialClassification = matItem.Classification,
                        SuppliedCategoryAlias = alias,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            if (supAlaa != null && rawLimestone != null)
                await EnsureAssignment(supAlaa, rawLimestone, LaboratoryPredefinedMaterials.Limestone, "شيبست / جير");

            if (supMahmoud != null)
            {
                if (rawPowder != null) await EnsureAssignment(supMahmoud, rawPowder, LaboratoryPredefinedMaterials.MicroSilicaPowder, "سيليكا");
                if (rawLiquid != null) await EnsureAssignment(supMahmoud, rawLiquid, LaboratoryPredefinedMaterials.MicroSilicaLiquid, "سيليكا");
            }

            if (supAhmed != null && rawLimestone != null)
                await EnsureAssignment(supAhmed, rawLimestone, LaboratoryPredefinedMaterials.Limestone, "شيبست");

            if (supIslam != null)
            {
                if (rawPowder != null) await EnsureAssignment(supIslam, rawPowder, LaboratoryPredefinedMaterials.MicroSilicaPowder, "سيليكا");
                if (rawLiquid != null) await EnsureAssignment(supIslam, rawLiquid, LaboratoryPredefinedMaterials.MicroSilicaLiquid, "سيليكا");
            }

            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Notice during EnsureOfficialSuppliersAndMaterialsAsync.");
        }
    }

    public static async Task SynchronizeSuppliersAndPOsAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct = default)
    {
        try
        {
            // 1. Fetch raw supplier names from Laboratory
            var labSuppliers = await db.LaboratoryRawMaterialReports
                .AsNoTracking()
                .Where(r => !string.IsNullOrWhiteSpace(r.SupplierName))
                .Select(r => new
                {
                    Name = r.SupplierName!.Trim(),
                    Material = r.RawMaterialDescription,
                    MaterialType = r.LaboratorySection,
                    LabRef = r.SampleCode ?? (!string.IsNullOrWhiteSpace(r.RawMaterialDescription) ? $"LAB-REF-{r.ProductionReferenceNumber}" : null),
                    Date = r.AnalysisDateTime
                })
                .ToListAsync(ct);

            // 2. Fetch raw supplier names from StorageOperations (IMPORT)
            var importSuppliers = await db.StorageOperations
                .AsNoTracking()
                .Where(s => s.OperationType == "IMPORT" && !string.IsNullOrWhiteSpace(s.Source) && !s.Source.Contains("إنتاج"))
                .Select(s => new
                {
                    Name = s.Source!.Trim(),
                    Phone = s.SourcePhone,
                    Material = s.MaterialType,
                    ImportNumber = $"#{s.TransactionNumber}",
                    Date = s.TransactionDate
                })
                .ToListAsync(ct);

            // 3. Fetch from WarehouseBatches
            var batchSuppliers = await db.WarehouseBatches
                .AsNoTracking()
                .Where(b => !string.IsNullOrWhiteSpace(b.SupplierName))
                .Select(b => new
                {
                    Name = b.SupplierName!.Trim(),
                    Material = b.MaterialName,
                    MaterialType = b.MaterialClassification,
                    LabRef = b.SampleCode
                })
                .ToListAsync(ct);

            // 4. Fetch from PurchaseOrders
            var poSuppliers = await db.PurchaseOrders
                .AsNoTracking()
                .Where(p => !string.IsNullOrWhiteSpace(p.Supplier))
                .Select(p => new
                {
                    Name = p.Supplier.Trim(),
                    Material = p.MaterialName,
                    Date = p.OrderDate
                })
                .ToListAsync(ct);

            // Collect all existing suppliers in db
            var existingSuppliers = await db.Suppliers.ToListAsync(ct);
            var supplierMap = existingSuppliers.ToDictionary(s => s.Name.Trim().ToLowerInvariant(), s => s);

            // Determine next sequence for SupplierCode
            int nextSeq = 1;
            if (existingSuppliers.Any())
            {
                var codes = existingSuppliers
                    .Select(s => s.SupplierCode)
                    .Where(c => c.StartsWith("SUP-"))
                    .Select(c => int.TryParse(c.Replace("SUP-", ""), out var v) ? v : 0)
                    .ToList();
                if (codes.Any()) nextSeq = codes.Max() + 1;
            }

            // Aggregate unique supplier names
            var allNames = labSuppliers.Select(x => x.Name)
                .Concat(importSuppliers.Select(x => x.Name))
                .Concat(batchSuppliers.Select(x => x.Name))
                .Concat(poSuppliers.Select(x => x.Name))
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            bool hasNew = false;
            foreach (var name in allNames)
            {
                var key = name.Trim().ToLowerInvariant();
                if (!supplierMap.TryGetValue(key, out var supplier))
                {
                    var labMatch = labSuppliers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    var impMatch = importSuppliers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    var batchMatch = batchSuppliers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    var poMatch = poSuppliers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

                    string sourceDept = "FINANCE";
                    if (labMatch != null && impMatch != null) sourceDept = "LABORATORY & WAREHOUSE";
                    else if (labMatch != null) sourceDept = "LABORATORY";
                    else if (impMatch != null) sourceDept = "WAREHOUSE_IMPORT";

                    var newSup = new Supplier
                    {
                        SupplierCode = $"SUP-{nextSeq:D4}",
                        Name = name.Trim(),
                        PhoneNumber = impMatch?.Phone,
                        PrimaryMaterialName = labMatch?.Material ?? batchMatch?.Material ?? poMatch?.Material ?? impMatch?.Material ?? "مواد خرسانية / ركام",
                        PrimaryMaterialType = labMatch?.MaterialType ?? batchMatch?.MaterialType ?? "MECHANICAL",
                        SourceDepartment = sourceDept,
                        RelatedLaboratoryReferenceNumber = labMatch?.LabRef ?? batchMatch?.LabRef,
                        RelatedWarehouseImportNumber = impMatch?.ImportNumber,
                        RegistrationDate = labMatch?.Date ?? impMatch?.Date ?? poMatch?.Date ?? DateTime.UtcNow,
                        TotalAmountOwed = 0m,
                        TotalAmountPaid = 0m,
                        RemainingBalance = 0m,
                        IsActive = true,
                        CreatedBy = "System Discovery Initializer",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };

                    nextSeq++;
                    db.Suppliers.Add(newSup);
                    supplierMap[key] = newSup;
                    hasNew = true;
                }
                else
                {
                    // Enrich existing record if info missing
                    var impMatch = importSuppliers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    var labMatch = labSuppliers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (string.IsNullOrWhiteSpace(supplier.PhoneNumber) && impMatch?.Phone != null)
                    {
                        supplier.PhoneNumber = impMatch.Phone;
                    }
                    if (string.IsNullOrWhiteSpace(supplier.RelatedLaboratoryReferenceNumber) && labMatch?.LabRef != null)
                    {
                        supplier.RelatedLaboratoryReferenceNumber = labMatch.LabRef;
                    }
                    if (string.IsNullOrWhiteSpace(supplier.RelatedWarehouseImportNumber) && impMatch?.ImportNumber != null)
                    {
                        supplier.RelatedWarehouseImportNumber = impMatch.ImportNumber;
                    }
                }
            }

            if (hasNew)
            {
                await db.SaveChangesAsync(ct);
                logger.LogInformation("[Suppliers Discovery] Discovered and synchronized {Count} unique suppliers from previous departments.", allNames.Count);
            }

            // Link Purchase Orders to Suppliers and calculate accurate DeliveredQuantity from Invoices
            var posToLink = await db.PurchaseOrders.ToListAsync(ct);
            bool poChanged = false;

            // Fetch finalized invoice quantities by PO
            var issuedInvoices = await db.Invoices
                .AsNoTracking()
                .Where(i => i.Status == "ISSUED" && i.PurchaseOrderId != null)
                .Select(i => new {
                    PoId = i.PurchaseOrderId!.Value,
                    InvoicedQty = i.InvoicedQuantity ?? (i.Items.Any() ? i.Items.Sum(it => it.Quantity) : 0m)
                })
                .ToListAsync(ct);

            var activeInvoices = issuedInvoices
                .GroupBy(x => x.PoId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.InvoicedQty));

            foreach (var po in posToLink)
            {
                var key = po.Supplier.Trim().ToLowerInvariant();
                if (supplierMap.TryGetValue(key, out var sup))
                {
                    if (po.SupplierId != sup.Id)
                    {
                        po.SupplierId = sup.Id;
                        poChanged = true;
                    }
                }

                var delivered = activeInvoices.TryGetValue(po.Id, out var invQty) ? invQty : 0m;
                if (po.DeliveredQuantity != delivered)
                {
                    po.DeliveredQuantity = delivered;
                    po.RemainingQuantity = Math.Max(0m, po.Quantity - delivered);
                    poChanged = true;
                }
            }

            if (poChanged)
            {
                await db.SaveChangesAsync(ct);
                logger.LogInformation("[PO Sync] Updated Purchase Orders with Supplier links and accurate Delivered/Remaining quantities from Invoices.");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error synchronizing suppliers and purchase orders.");
        }
    }

    private static string HashPassword(string password)
    {
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password + "_FaceStoneSalt_2026"));
        return Convert.ToBase64String(bytes);
    }

    /// <summary>
    /// Seeds dedicated, secure, idempotent test accounts for every department in FaceStone.
    /// Works seamlessly in both local development and published MonsterASP SQL Server environments.
    /// </summary>
    /// <summary>
    /// Idempotently removes legacy test/demo user accounts while preserving business/operational data,
    /// and creates the 8 official FaceStone employee accounts once using pre-computed secure hashes
    /// (zero plaintext passwords stored in source code, configuration, logs, or database).
    /// </summary>
    public static async Task SynchronizeRealEmployeeAccountsAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct = default)
    {
        var legacyTestUsernames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "sarah_acc", "alex_stone", "kareem_ceo", "it_admin", "transport_manager",
            "storage_manager", "factory_manager", "finance_director", "control_monitoring",
            "attendance_emp", "phys_lab", "chem_lab", "prod_manager", "prod_employee",
            "mohammed_nageh", "abdelkader", "hassan", "ashraf", "coordinator",
            "test_engineer", "test_operator", "test_management", "test_finance",
            "test_transport", "test_storage", "test_laboratory", "test_production",
            "test_attendance", "test_suppliers", "test_coordinator"
        };

        var legacyTestUsers = await db.Users
            .Where(u => legacyTestUsernames.Contains(u.Username) ||
                        u.Username.ToLower().StartsWith("test_") ||
                        u.Username.ToLower().StartsWith("demo_") ||
                        u.FullName.ToUpper().EndsWith("- TEST"))
            .ToListAsync(ct);

        if (legacyTestUsers.Count > 0)
        {
            var removedUsernames = legacyTestUsers.Select(u => u.Username).ToList();
            db.Users.RemoveRange(legacyTestUsers);
            await db.SaveChangesAsync(ct);

            await db.AccountAuditLogs.AddAsync(new AccountAuditLog
            {
                ActorUsername = "SYSTEM",
                ActorName = "System Startup",
                TargetUsername = "LEGACY_TEST_ACCOUNTS",
                TargetName = $"{legacyTestUsers.Count} Test Accounts",
                Action = "TEST_ACCOUNTS_CLEANUP",
                Details = $"Removed legacy test accounts: {string.Join(", ", removedUsernames)}",
                Timestamp = DateTime.UtcNow
            }, ct);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("[SECURITY] Removed {Count} legacy test/demo accounts from Users table.", legacyTestUsers.Count);
        }

        // Pre-computed salted SHA256 hashes (compatible with AuthService.HashPassword) — no plaintext passwords in code
        var realEmployees = new[]
        {
            new
            {
                FullName = "Mohammed Daha",
                Username = "m.daha",
                Email = "m.daha@facestone.com",
                Phone = "+20 10 0000 0001",
                Role = AppRoles.CEO,
                Department = "Management",
                PasswordHash = "RhsI+atpv56BKOfz1A7vIhiXoNhRodA9Kj1RvYlE3/w="
            },
            new
            {
                FullName = "Rashad",
                Username = "rashad.it",
                Email = "rashad.it@facestone.com",
                Phone = "+20 10 0000 0002",
                Role = AppRoles.IT,
                Department = "IT / Admin",
                PasswordHash = "mm3oZG9xEEQcGF9OY8Cms5SZbFVTAJ9NpBk/vTczAYY="
            },
            new
            {
                FullName = "Mohammed Nagah",
                Username = "m.nagah",
                Email = "m.nagah@facestone.com",
                Phone = "+20 10 0000 0003",
                Role = AppRoles.TransportationManager,
                Department = "Transportation & Logistics",
                PasswordHash = "Zqov3bFHckMVc4YLefMf+5R/ft7qWAQ3u8GJeWkxqg4="
            },
            new
            {
                FullName = "Mohammed Abdel Kader",
                Username = "m.abdelkader",
                Email = "m.abdelkader@facestone.com",
                Phone = "+20 10 0000 0004",
                Role = AppRoles.StorageManager,
                Department = "Warehouse",
                PasswordHash = "NEJIlQVblFq5xivpEAOBWA8WDlTEAcwKKtEkPdG+WaA="
            },
            new
            {
                FullName = "Aya",
                Username = "aya.lab",
                Email = "aya.lab@facestone.com",
                Phone = "+20 10 0000 0005",
                Role = AppRoles.LaboratoryManager,
                Department = "Laboratory",
                PasswordHash = "Y1HdHae91rShdmtqdAW6GOQrIU8tiEbYctfHEogvb44="
            },
            new
            {
                FullName = "Ahmed Fathy",
                Username = "a.fathy",
                Email = "a.fathy@facestone.com",
                Phone = "+20 10 0000 0006",
                Role = AppRoles.ProductionManager,
                Department = "Production",
                PasswordHash = "bqLczrSPqeI+FV655gHrk0y4dREjL7jS908Ck0U0khw="
            },
            new
            {
                FullName = "Hanaa",
                Username = "hanaa.mgmt",
                Email = "hanaa.mgmt@facestone.com",
                Phone = "+20 10 0000 0007",
                Role = AppRoles.ManagementEmployee,
                Department = "Management",
                PasswordHash = "umRPWdC/zfEPtEx2NGm6u511V2UOdfotDswQtoPbEOg="
            },
            new
            {
                FullName = "Rana",
                Username = "rana.mgmt",
                Email = "rana.mgmt@facestone.com",
                Phone = "+20 10 0000 0008",
                Role = AppRoles.ManagementEmployee,
                Department = "Management",
                PasswordHash = "4oJtHAaiYHoc3G9VjrruP270vVyKzyP3fdQIsu4k6gA="
            }
        };

        var existingUsersCount = await db.Users.CountAsync(ct);
        var alreadyInitiallySeeded = await db.AccountAuditLogs
            .AnyAsync(a => a.Action == "INITIAL_EMPLOYEES_SEEDED", ct);

        if (existingUsersCount == 0)
        {
            if (alreadyInitiallySeeded)
            {
                logger.LogWarning("[SECURITY] Users table is EMPTY even though INITIAL_EMPLOYEES_SEEDED exists in AccountAuditLogs (likely schema-only DB recreation or accidental data loss). Recovering baseline employee accounts with MustChangePassword=true.");
            }

            var createdUsers = new List<string>();
            foreach (var emp in realEmployees)
            {
                var exists = await db.Users.AnyAsync(
                    u => u.Username.ToLower() == emp.Username.ToLower() ||
                         u.Email.ToLower() == emp.Email.ToLower(), ct);

                if (!exists)
                {
                    await db.Users.AddAsync(new UserAccount
                    {
                        Id = Guid.NewGuid(),
                        FullName = emp.FullName,
                        Username = emp.Username,
                        Email = emp.Email,
                        CountryCode = "+20",
                        PhoneNumber = emp.Phone,
                        Role = emp.Role,
                        Department = emp.Department,
                        Status = "Active",
                        IsActive = true,
                        IsSuspended = false,
                        MustChangePassword = true,
                        PasswordHash = emp.PasswordHash,
                        CreatedAt = DateTime.UtcNow
                    }, ct);
                    createdUsers.Add($"{emp.Username} ({emp.Role})");
                }
            }

            await db.SaveChangesAsync(ct);

            await db.AccountAuditLogs.AddAsync(new AccountAuditLog
            {
                ActorUsername = "SYSTEM",
                ActorName = "System Startup",
                TargetUsername = "ALL_INITIAL_EMPLOYEES",
                TargetName = "8 Real Employee Accounts",
                Action = alreadyInitiallySeeded ? "BASELINE_EMPLOYEES_RECOVERED" : "INITIAL_EMPLOYEES_SEEDED",
                Details = createdUsers.Count > 0
                    ? $"{(alreadyInitiallySeeded ? "Recovered" : "Initialized")} baseline accounts with MustChangePassword=true: {string.Join(", ", createdUsers)}"
                    : "Verified initial employee accounts already present.",
                Timestamp = DateTime.UtcNow
            }, ct);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("[SEED] Baseline employee accounts verified/provisioned ({CreatedCount} created, recovery={IsRecovery}).", createdUsers.Count, alreadyInitiallySeeded);
        }
        else
        {
            // On subsequent restarts/deployments: NEVER duplicate accounts, recreate deleted/renamed users, or reset passwords.
            // Only ensure Department/Status metadata is populated if empty.
            var usersMissingDept = await db.Users
                .Where(u => string.IsNullOrEmpty(u.Department) || string.IsNullOrEmpty(u.Status))
                .ToListAsync(ct);
            if (usersMissingDept.Count > 0)
            {
                foreach (var u in usersMissingDept)
                {
                    if (string.IsNullOrWhiteSpace(u.Department))
                        u.Department = AppRoles.GetDefaultDepartmentForRole(u.Role);
                    if (string.IsNullOrWhiteSpace(u.Status))
                        u.Status = u.IsSuspended ? "Suspended" : (u.IsActive ? "Active" : "Inactive");
                }
                await db.SaveChangesAsync(ct);
            }

            var hasActiveIt = await db.Users.AsNoTracking()
                .AnyAsync(u => u.Role.ToUpper() == AppRoles.IT && u.IsActive && !u.IsSuspended, ct);
            if (!hasActiveIt)
            {
                logger.LogWarning("[SECURITY] Users table has {Count} account(s), but NO active, non-suspended IT administrator account was found. Verify IT account status immediately.", existingUsersCount);
            }
            else
            {
                logger.LogInformation("[SEED] Users table already populated ({Count} accounts); preserving existing accounts, roles, and passwords.", existingUsersCount);
            }
        }
    }

    /// <summary>
    /// Seeds safe, cohesive, idempotent test records across all departments prefixed with TEST-.
    /// Safe for production test runs - never overwrites real data and cleanly removable.
    /// <summary>
    /// Seeds safe, isolated, and completely idempotent test data prefixed with TEST-
    /// across all FaceStone operational departments.
    /// Can be called on startup or via admin API (/api/management/db/seed-test-data).
    /// </summary>
    public static async Task<Dictionary<string, object>> SeedSafeTestDataAsync(FaceStoneDbContext db, ILogger logger)
    {
        var summary = new Dictionary<string, object>();
        var now = DateTime.UtcNow;

        // 1. Raw Materials
        var rawLimestone = await db.RawMaterials.FirstOrDefaultAsync(r => r.Name == "TEST-حجر جيري نقي (Limestone Powder)");
        if (rawLimestone == null)
        {
            rawLimestone = new RawMaterial
            {
                Name = "TEST-حجر جيري نقي (Limestone Powder)",
                InitialQuantity = 450500.000m,
                MaterialType = MaterialProcessType.Mechanical,
                CreatedAt = now,
                CreatedBy = "System Seeder"
            };
            await db.RawMaterials.AddAsync(rawLimestone);
        }

        var rawSilica = await db.RawMaterials.FirstOrDefaultAsync(r => r.Name == "TEST-سيليكا ميكرو باودر (Micro Silica)");
        if (rawSilica == null)
        {
            rawSilica = new RawMaterial
            {
                Name = "TEST-سيليكا ميكرو باودر (Micro Silica)",
                InitialQuantity = 180250.000m,
                MaterialType = MaterialProcessType.Chemical,
                CreatedAt = now,
                CreatedBy = "System Seeder"
            };
            await db.RawMaterials.AddAsync(rawSilica);
        }
        await db.SaveChangesAsync();

        // 2. Storage Locations
        var locYard = await db.StorageLocations.FirstOrDefaultAsync(l => l.Code == "TEST-YARD-A1");
        if (locYard == null)
        {
            locYard = new StorageLocation
            {
                Code = "TEST-YARD-A1",
                Name = "ساحة التخزين الرئيسية - قطاع A1",
                Description = "TEST-موقع تخزين تجريبي",
                IsActive = true,
                CreatedAt = now
            };
            await db.StorageLocations.AddAsync(locYard);
        }

        var locSilo = await db.StorageLocations.FirstOrDefaultAsync(l => l.Code == "TEST-SILO-02");
        if (locSilo == null)
        {
            locSilo = new StorageLocation
            {
                Code = "TEST-SILO-02",
                Name = "صومعة التخزين الجاف 2",
                Description = "TEST-صومعة تخزين اسمنت ومواد ناعمة",
                IsActive = true,
                CreatedAt = now
            };
            await db.StorageLocations.AddAsync(locSilo);
        }
        await db.SaveChangesAsync();

        // 3. Storage Client & Destination
        var client = await db.StorageClients.Include(c => c.Destinations).FirstOrDefaultAsync(c => c.Name == "TEST-شركة المقاولون العرب للإنشاءات");
        if (client == null)
        {
            client = new StorageClient
            {
                Name = "TEST-شركة المقاولون العرب للإنشاءات",
                PhoneNumber = "01012345678",
                IsActive = true,
                CreatedAt = now,
                Destinations = new List<StorageClientDestination>
                {
                    new StorageClientDestination
                    {
                        DestinationName = "مشروع مونوريل العاصمة الإدارية",
                        IsActive = true,
                        CreatedAt = now
                    }
                }
            };
            await db.StorageClients.AddAsync(client);
            await db.SaveChangesAsync();
        }

        // 4. Purchase Order
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.PONumber == "TEST-PO-2026-001");
        if (po == null)
        {
            po = new PurchaseOrder
            {
                PONumber = "TEST-PO-2026-001",
                Supplier = "TEST-شركة محاجر سيناء للمواد الخام",
                Quantity = 100000.000m,
                RemainingQuantity = 65500.000m,
                PricePerTon = 1.4500m,
                TonPrice = 1.4500m,
                TotalValue = 145000.00m,
                OrderDate = now.AddDays(-3),
                PaymentStatus = "غير مدفوع",
                Destination = "مصنع فيستون بدر",
                Notes = "TEST-أمر شراء تجريبي لاختبار دورة التوريد",
                CreatedAt = now.AddDays(-3)
            };
            await db.PurchaseOrders.AddAsync(po);
            await db.SaveChangesAsync();
        }

        // 5. Transportation Movement
        var trans = await db.Transportations.FirstOrDefaultAsync(t => t.TransactionNumber == 99001);
        if (trans == null)
        {
            trans = new Transportation
            {
                TransactionNumber = 99001,
                TransactionDate = now.AddDays(-2),
                CarNumber = "ق هـ د 4821",
                DriverName = "محمود أحمد حسن",
                Source = "محاجر السويس",
                PONumber = "TEST-PO-2026-001",
                MaterialType = "حجر جيري نقي",
                WeightBeforeLoading = 13700.000m,
                WeightWhenEnteringFactory = 48200.000m,
                WeightWhenExitingFactory = 13700.000m,
                ExpectedWeight = 34500.000m,
                NetWeight = 34500.000m,
                InternalWeight = 34500.000m,
                ExternalLoadedWeight = 48200.000m,
                ExternalEmptyWeight = 13700.000m,
                ExternalNetWeight = 34500.000m,
                WasteQuantity = 0.000m,
                CompanyName = "TEST-شركة محاجر سيناء للمواد الخام",
                Destination = "مصنع فيستون بدر",
                TransactionStatus = "مكتملة",
                ReceivingStatus = "Approved / Accepted",
                Notes = "TEST-حركة نقل شاحنة تجريبية",
                ProductionReferenceNumber = 88001
            };
            await db.Transportations.AddAsync(trans);
            await db.SaveChangesAsync();
        }

        // 6. Storage Operation
        var storageOp = await db.StorageOperations.FirstOrDefaultAsync(o => o.TransactionNumber == 99001);
        if (storageOp == null)
        {
            storageOp = new StorageOperation
            {
                TransactionNumber = 99001,
                OperationType = "IMPORT",
                TransactionDate = now.AddDays(-2),
                MaterialType = MaterialProcessType.Mechanical,
                StorageLocationId = locYard.Id,
                StorageLocationName = locYard.Name,
                ClientId = client.Id,
                ClientName = client.Name,
                InternalNetWeight = 34500.000m,
                InternalLoadedWeight = 48200.000m,
                InternalEmptyWeight = 13700.000m,
                ExternalReportedWeight = 34500.000m,
                ProductionReferenceNumber = 88001,
                ApprovalStatus = "APPROVED",
                IsInventoryPosted = true,
                ResponsibleEmployee = "مسؤول استلام المخزن",
                Notes = "TEST-إذن استلام مخزني تجريبي",
                CreatedBy = "storage.employee@facestone.com",
                CreatedAt = now.AddDays(-2),
                Items = new List<StorageOperationItem>
                {
                    new StorageOperationItem
                    {
                        RawMaterialId = rawLimestone.Id,
                        MaterialName = rawLimestone.Name,
                        Quantity = 34500.000m,
                        TrackingNumber = "TEST-TRK-88001",
                        Notes = "TEST-دفعة استلام توريد أولي"
                    }
                }
            };
            await db.StorageOperations.AddAsync(storageOp);
            await db.SaveChangesAsync();
        }

        // 7. Laboratory Raw Material Report
        var labRaw = await db.LaboratoryRawMaterialReports.FirstOrDefaultAsync(r => r.ProductionReferenceNumber == 88001);
        if (labRaw == null)
        {
            labRaw = new LaboratoryRawMaterialReport
            {
                ProductionReferenceNumber = 88001,
                SampleNumber = 99001,
                SampleName = "TEST-حجر جيري نقي (Limestone Powder)",
                SampleDescription = "عينة بودرة بيضاء ناعمة متجانسة",
                BatchNumber = "TEST-BATCH-2026-01",
                RawMaterialId = rawLimestone.Id,
                SampleReceivedDate = now.AddDays(-2),
                ReportIssueDate = now.AddDays(-2),
                LaboratorySection = "PHYSICAL",
                ComplyStatus = "COMPLY",
                InspectionDecision = "ACCEPTED",
                ReceivedQuantity = 34500.000m,
                AcceptedQuantity = 34500.000m,
                RejectedQuantity = 0.000m,
                Notes = "TEST-مطابقة للمواصفة القياسية المصرية ES 4756-1",
                LabManagerName = "كيميائي/ رامي إبراهيم",
                ResponsibleEmployee = "كيميائي/ رامي إبراهيم",
                ApprovalStatus = "APPROVED",
                CreatedBy = "phys.lab@facestone.com",
                CreatedAt = now.AddDays(-2)
            };
            await db.LaboratoryRawMaterialReports.AddAsync(labRaw);
            await db.SaveChangesAsync();
        }

        // 8. Production Order, Batch & Output
        var prodOrder = await db.ProductionOrders.FirstOrDefaultAsync(o => o.OrderNumber == "TEST-ORD-2026-001");
        if (prodOrder == null)
        {
            prodOrder = new ProductionOrder
            {
                OrderNumber = "TEST-ORD-2026-001",
                ProductionReferenceNumber = 88001,
                ProductName = "انترلوك سداسي رمادي 6سم",
                RequestedQuantity = 50000.000m,
                Unit = MeasurementUnit.KilogramAr,
                StorageLocationId = locYard.Id,
                StorageLocationName = locYard.Name,
                Status = "COMPLETED",
                CurrentStage = "المرحلة النهائية",
                ResponsibleEmployee = "مهندس/ سامح عبد الله",
                PlannedStartDate = now.AddDays(-1),
                ActualStartDate = now.AddDays(-1),
                CompletedDate = now.AddDays(-1),
                Notes = "TEST-أمر إنتاج تجريبي مكتمل",
                CreatedAt = now.AddDays(-1),
                CreatedBy = "prod.manager@facestone.com"
            };
            await db.ProductionOrders.AddAsync(prodOrder);
            await db.SaveChangesAsync();

            var prodBatch = new ProductionBatch
            {
                ProductionOrderId = prodOrder.Id,
                BatchNumber = "TEST-BATCH-2026-01",
                ProductionReferenceNumber = 88001,
                CurrentStage = "المرحلة النهائية",
                Status = "COMPLETED",
                QualityHold = false,
                TotalInputQuantity = 34500.000m,
                TotalOutputQuantity = 34000.000m,
                TotalWasteQuantity = 500.000m,
                ResponsibleEmployee = "مهندس/ سامح عبد الله",
                StartedAt = now.AddDays(-1),
                CompletedAt = now.AddDays(-1),
                Notes = "TEST-تشغيلة إنتاج تجريبية",
                CreatedBy = "prod.manager@facestone.com",
                CreatedAt = now.AddDays(-1)
            };
            await db.ProductionBatches.AddAsync(prodBatch);
            await db.SaveChangesAsync();

            var prodOut = new ProductionOutput
            {
                OutputNumber = "TEST-OUT-2026-01",
                ProductionOrderId = prodOrder.Id,
                ProductionBatchId = prodBatch.Id,
                ProductName = "انترلوك سداسي رمادي 6سم",
                Classification = "FINISHED",
                Quantity = 34000.000m,
                Unit = MeasurementUnit.KilogramAr,
                ProductionStage = "المرحلة النهائية",
                ResponsibleEmployee = "مهندس/ سامح عبد الله",
                LaboratoryConformityStatus = "CONFORMS",
                Notes = "TEST-مخرجات إنتاج تجريبية تامة الصنع",
                CreatedBy = "prod.manager@facestone.com",
                CreatedAt = now.AddDays(-1)
            };
            await db.ProductionOutputs.AddAsync(prodOut);
            await db.SaveChangesAsync();
        }

        // 9. Laboratory Final Certificate
        var labCert = await db.LaboratoryFinalConformityCertificates.FirstOrDefaultAsync(c => c.CertificateNumber == "TEST-CERT-2026-01");
        if (labCert == null)
        {
            labCert = new LaboratoryFinalConformityCertificate
            {
                CertificateNumber = "TEST-CERT-2026-01",
                ProductionReferenceNumber = 88001,
                FinalProductName = "انترلوك سداسي رمادي 6سم",
                ActualFinalProductQuantity = 34000.000m,
                QuantityUnit = MeasurementUnit.KilogramAr,
                ProductionBatchNumber = "TEST-BATCH-2026-01",
                ActualRawMaterialInputQuantity = 34500.000m,
                CalculatedDifference = 500.000m,
                ActualMeasuredWaste = 500.000m,
                WasteClassification = "ORDINARY_WASTE",
                ConformityDecision = "CONFORMS",
                LaboratorySection = "PHYSICAL",
                Observations = "TEST-شهادة مطابقة نهائية معتمدة",
                ResponsibleEmployee = "كيميائي/ رامي إبراهيم",
                ApprovalStatus = "APPROVED",
                CreatedBy = "phys.lab@facestone.com",
                CreatedAt = now.AddDays(-1)
            };
            await db.LaboratoryFinalConformityCertificates.AddAsync(labCert);
            await db.SaveChangesAsync();
        }

        // 10. Daily Production Submission
        var dps = await db.DailyProductionSubmissions.FirstOrDefaultAsync(s => s.SubmissionNumber == "TEST-DPS-2026-001");
        if (dps == null)
        {
            dps = new DailyProductionSubmission
            {
                SubmissionNumber = "TEST-DPS-2026-001",
                ProductionDate = now.Date,
                EmployeeId = Guid.NewGuid(),
                EmployeeName = "مهندس/ سامح عبد الله",
                EmployeeEmail = "prod.manager@facestone.com",
                Shift = "الوردية الأولى (الصباحية)",
                ShiftStart = now.Date.AddHours(8),
                ShiftEnd = now.Date.AddHours(16),
                DurationHours = 8.0m,
                TotalGrossQuantity = 75000.000m,
                WasteQuantity = 1250.000m,
                NetProductionQuantity = 73750.000m,
                ProductionRatePerHour = 9375.000m,
                WastePercentage = 1.667m,
                Status = "SUBMITTED",
                Notes = "TEST-تشغيل منتظم للخطوط وسلاسة في تغذية الركام",
                ProductionReferenceNumber = 88001,
                CreatedBy = "prod.manager@facestone.com",
                CreatedAt = now,
                Details = new List<DailyProductionDetail>
                {
                    new DailyProductionDetail
                    {
                        ProductName = "انترلوك سداسي رمادي 6سم",
                        Quantity = 75000.000m,
                        ProductWaste = 1250.000m,
                        NetQuantity = 73750.000m,
                        ProductionRatePerHour = 9375.000m,
                        Unit = MeasurementUnit.KilogramAr,
                        CreatedAt = now
                    }
                }
            };
            await db.DailyProductionSubmissions.AddAsync(dps);
            await db.SaveChangesAsync();
        }

        // 11. Attendance Submission & Record
        var attSub = await db.AttendanceSubmissions.FirstOrDefaultAsync(s => s.Notes != null && s.Notes == "TEST-إرسالية حضور وانصراف تجريبية");
        if (attSub == null)
        {
            attSub = new AttendanceSubmission
            {
                AttendanceDate = now.Date,
                TotalEmployeesCount = 15,
                PresentCount = 14,
                AbsentCount = 1,
                ApprovalStatus = "APPROVED",
                Notes = "TEST-إرسالية حضور وانصراف تجريبية",
                SubmittedBy = "attendance.employee@facestone.com",
                SubmittedAt = now.AddHours(-4)
            };
            await db.AttendanceSubmissions.AddAsync(attSub);
            await db.SaveChangesAsync();

            var attRecord = new AttendanceRecord
            {
                AttendanceSubmissionId = attSub.Id,
                Date = now.Date,
                EmployeeName = "سامح عبد الله",
                EmployeeRole = "مهندس إنتاج",
                Status = "Present",
                IsTestData = true,
                Notes = "TEST-سجل حضور تجريبي",
                CheckInTime = now.Date.AddHours(8),
                CheckOutTime = now.Date.AddHours(16),
                ApprovalStatus = "APPROVED"
            };
            await db.AttendanceRecords.AddAsync(attRecord);
            await db.SaveChangesAsync();
        }

        summary["RawMaterials"] = 2;
        summary["StorageLocations"] = 2;
        summary["StorageClients"] = 1;
        summary["PurchaseOrders"] = 1;
        summary["Transportation"] = 1;
        summary["StorageOperations"] = 1;
        summary["LaboratoryRawMaterialReports"] = 1;
        summary["ProductionOrders"] = 1;
        summary["ProductionBatches"] = 1;
        summary["ProductionOutputs"] = 1;
        summary["LaboratoryFinalConformityCertificates"] = 1;
        summary["DailyProductionSubmissions"] = 1;
        summary["AttendanceSubmissions"] = 1;
        summary["TotalSeededRecords"] = 15;
        summary["Status"] = "Completed successfully. All records marked with TEST-.";

        return summary;
    }

    /// <summary>
    /// Safely purges only records created by the test seeding mechanism (prefixed with TEST-).
    /// Real production records remain 100% untouched.
    /// </summary>
    public static async Task<Dictionary<string, int>> CleanupSafeTestDataAsync(FaceStoneDbContext db, ILogger logger)
    {
        var result = new Dictionary<string, int>();

        // 1. Daily Production
        var testDps = await db.DailyProductionSubmissions.Where(s => s.SubmissionNumber.StartsWith("TEST-")).ToListAsync();
        var dpsIds = testDps.Select(s => s.Id).ToList();
        var testDetails = await db.DailyProductionDetails.Where(d => dpsIds.Contains(d.DailyProductionSubmissionId)).ToListAsync();
        db.DailyProductionDetails.RemoveRange(testDetails);
        db.DailyProductionSubmissions.RemoveRange(testDps);
        result["DailyProductionDetails"] = testDetails.Count;
        result["DailyProductionSubmissions"] = testDps.Count;

        // 2. Lab Certs
        var testCerts = await db.LaboratoryFinalConformityCertificates.Where(c => c.CertificateNumber.StartsWith("TEST-")).ToListAsync();
        db.LaboratoryFinalConformityCertificates.RemoveRange(testCerts);
        result["LaboratoryFinalConformityCertificates"] = testCerts.Count;

        // 3. Production Outputs, Batches, Orders
        var testOutputs = await db.ProductionOutputs.Where(o => o.OutputNumber.StartsWith("TEST-")).ToListAsync();
        db.ProductionOutputs.RemoveRange(testOutputs);
        result["ProductionOutputs"] = testOutputs.Count;

        var testBatches = await db.ProductionBatches.Where(b => b.BatchNumber.StartsWith("TEST-")).ToListAsync();
        db.ProductionBatches.RemoveRange(testBatches);
        result["ProductionBatches"] = testBatches.Count;

        var testOrders = await db.ProductionOrders.Where(o => o.OrderNumber.StartsWith("TEST-")).ToListAsync();
        db.ProductionOrders.RemoveRange(testOrders);
        result["ProductionOrders"] = testOrders.Count;

        // 4. Lab Raw Material Reports
        var testLabRaw = await db.LaboratoryRawMaterialReports.Where(r => (r.BatchNumber != null && r.BatchNumber.StartsWith("TEST-")) || (r.Notes != null && r.Notes.StartsWith("TEST-"))).ToListAsync();
        db.LaboratoryRawMaterialReports.RemoveRange(testLabRaw);
        result["LaboratoryRawMaterialReports"] = testLabRaw.Count;

        // 5. Storage Operations & Items
        var testOps = await db.StorageOperations.Where(o => (o.Notes != null && o.Notes.StartsWith("TEST-")) || o.TransactionNumber == 99001).ToListAsync();
        var opIds = testOps.Select(o => o.Id).ToList();
        var testOpItems = await db.StorageOperationItems.Where(i => opIds.Contains(i.StorageOperationId) || i.TrackingNumber.StartsWith("TEST-")).ToListAsync();
        db.StorageOperationItems.RemoveRange(testOpItems);
        db.StorageOperations.RemoveRange(testOps);
        result["StorageOperationItems"] = testOpItems.Count;
        result["StorageOperations"] = testOps.Count;

        // 6. Transportation
        var testTrans = await db.Transportations.Where(t => t.TransactionNumber == 99001 || (t.Notes != null && t.Notes.StartsWith("TEST-"))).ToListAsync();
        db.Transportations.RemoveRange(testTrans);
        result["Transportation"] = testTrans.Count;

        // 7. Attendance
        var testAttRecs = await db.AttendanceRecords.Where(r => r.Notes != null && r.Notes.StartsWith("TEST-")).ToListAsync();
        db.AttendanceRecords.RemoveRange(testAttRecs);
        result["AttendanceRecords"] = testAttRecs.Count;

        var testAttSubs = await db.AttendanceSubmissions.Where(s => s.Notes != null && s.Notes.StartsWith("TEST-")).ToListAsync();
        db.AttendanceSubmissions.RemoveRange(testAttSubs);
        result["AttendanceSubmissions"] = testAttSubs.Count;

        // 8. Purchase Orders
        var testPOs = await db.PurchaseOrders.Where(p => p.PONumber.StartsWith("TEST-")).ToListAsync();
        db.PurchaseOrders.RemoveRange(testPOs);
        result["PurchaseOrders"] = testPOs.Count;

        // 9. Storage Clients & Locations
        var testClients = await db.StorageClients.Include(c => c.Destinations).Where(c => c.Name.StartsWith("TEST-")).ToListAsync();
        var testClientDests = testClients.SelectMany(c => c.Destinations).ToList();
        db.StorageClientDestinations.RemoveRange(testClientDests);
        db.StorageClients.RemoveRange(testClients);
        result["StorageClients"] = testClients.Count;

        var testLocs = await db.StorageLocations.Where(l => l.Code.StartsWith("TEST-")).ToListAsync();
        db.StorageLocations.RemoveRange(testLocs);
        result["StorageLocations"] = testLocs.Count;

        // 10. Raw Materials
        var testRaw = await db.RawMaterials.Where(r => r.Name.StartsWith("TEST-")).ToListAsync();
        db.RawMaterials.RemoveRange(testRaw);
        result["RawMaterials"] = testRaw.Count;

        await db.SaveChangesAsync();
        return result;
    }

    /// <summary>
    /// Idempotent, single-execution SQL migration that widens unit-price precision and converts
    /// existing ton-denominated quantities and per-ton prices across all tables to Kilograms (كجم).
    /// Protected by SystemMigrationMarkers ('STANDARDIZE_UNITS_TON_TO_KG_V1') so double conversion cannot occur.
    /// </summary>
    public static async Task EnsureKgUnitStandardizationAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct = default)
    {
        if (!db.Database.IsSqlServer()) return;

        try
        {
            const string sql = @"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SystemMigrationMarkers')
BEGIN
    CREATE TABLE SystemMigrationMarkers (
        MarkerKey NVARCHAR(100) NOT NULL PRIMARY KEY,
        AppliedAt DATETIME2 NOT NULL CONSTRAINT DF_SysMigMarker_AppliedAt DEFAULT GETUTCDATE(),
        Notes NVARCHAR(500) NULL
    );
END

IF EXISTS (SELECT 1 FROM SystemMigrationMarkers WHERE MarkerKey = N'STANDARDIZE_UNITS_TON_TO_KG_V1')
    RETURN;

SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- Helper to drop existing default constraint on a column before ALTER COLUMN / updating default
DECLARE @dropSql NVARCHAR(MAX);

-- 1. Widen unit price columns to DECIMAL(18,4) so per-KG unit prices (e.g. 1.255 EGP/KG) never truncate
IF OBJECT_ID('PurchaseOrders') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE PurchaseOrders DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('PurchaseOrders') AND c.name = 'PricePerTon';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    SELECT @dropSql = N'ALTER TABLE PurchaseOrders DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('PurchaseOrders') AND c.name = 'TonPrice';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    SELECT @dropSql = N'ALTER TABLE PurchaseOrders DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('PurchaseOrders') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE PurchaseOrders ALTER COLUMN PricePerTon DECIMAL(18,4) NOT NULL;
    ALTER TABLE PurchaseOrders ALTER COLUMN TonPrice DECIMAL(18,4) NOT NULL;
    ALTER TABLE PurchaseOrders ADD CONSTRAINT DF_PurchaseOrders_TonPrice DEFAULT 0 FOR TonPrice;
    ALTER TABLE PurchaseOrders ADD CONSTRAINT DF_PurchaseOrders_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE PurchaseOrders
    SET Quantity = ROUND(Quantity * 1000.0, 3),
        RemainingQuantity = ROUND(RemainingQuantity * 1000.0, 3),
        DeliveredQuantity = ROUND(DeliveredQuantity * 1000.0, 3),
        PricePerTon = ROUND(PricePerTon / 1000.0, 4),
        TonPrice = ROUND(TonPrice / 1000.0, 4),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('Invoices') IS NOT NULL
BEGIN
    ALTER TABLE Invoices ALTER COLUMN PoUnitPrice DECIMAL(18,4) NULL;
    ALTER TABLE Invoices ALTER COLUMN InvoiceUnitPrice DECIMAL(18,4) NULL;

    UPDATE Invoices
    SET OrderedQuantity = CASE WHEN OrderedQuantity IS NOT NULL THEN ROUND(OrderedQuantity * 1000.0, 3) ELSE NULL END,
        InvoicedQuantity = CASE WHEN InvoicedQuantity IS NOT NULL THEN ROUND(InvoicedQuantity * 1000.0, 3) ELSE NULL END,
        PoUnitPrice = CASE WHEN PoUnitPrice IS NOT NULL THEN ROUND(PoUnitPrice / 1000.0, 4) ELSE NULL END,
        InvoiceUnitPrice = CASE WHEN InvoiceUnitPrice IS NOT NULL THEN ROUND(InvoiceUnitPrice / 1000.0, 4) ELSE NULL END;
END

IF OBJECT_ID('InvoiceItems') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE InvoiceItems DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('InvoiceItems') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE InvoiceItems ALTER COLUMN UnitPrice DECIMAL(18,4) NOT NULL;
    ALTER TABLE InvoiceItems ADD CONSTRAINT DF_InvoiceItems_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE InvoiceItems
    SET Quantity = ROUND(Quantity * 1000.0, 3),
        UnitPrice = ROUND(UnitPrice / 1000.0, 4),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('LaboratoryRawMaterialReports') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE LaboratoryRawMaterialReports DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('LaboratoryRawMaterialReports') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE LaboratoryRawMaterialReports ADD CONSTRAINT DF_LabRaw_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE LaboratoryRawMaterialReports
    SET ReceivedQuantity = ROUND(ReceivedQuantity * 1000.0, 3),
        TestedMaterialWeight = ROUND(TestedMaterialWeight * 1000.0, 3),
        AcceptedQuantity = ROUND(AcceptedQuantity * 1000.0, 3),
        RejectedQuantity = ROUND(RejectedQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('LaboratoryFinalConformityCertificates') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE LaboratoryFinalConformityCertificates DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('LaboratoryFinalConformityCertificates') AND c.name = 'QuantityUnit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE LaboratoryFinalConformityCertificates ADD CONSTRAINT DF_LabCert_QtyUnit DEFAULT N'كجم' FOR QuantityUnit;

    UPDATE LaboratoryFinalConformityCertificates
    SET ActualFinalProductQuantity = ROUND(ActualFinalProductQuantity * 1000.0, 3),
        ActualRawMaterialInputQuantity = ROUND(ActualRawMaterialInputQuantity * 1000.0, 3),
        CalculatedDifference = ROUND(CalculatedDifference * 1000.0, 3),
        ActualMeasuredWaste = CASE WHEN ActualMeasuredWaste IS NOT NULL THEN ROUND(ActualMeasuredWaste * 1000.0, 3) ELSE NULL END,
        TargetQuantity = ROUND(TargetQuantity * 1000.0, 3),
        QuantityUnit = N'كجم'
    WHERE QuantityUnit IS NULL OR LTRIM(RTRIM(QuantityUnit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionOrders') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionOrders DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionOrders') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionOrders ADD CONSTRAINT DF_ProductionOrders_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionOrders
    SET RequestedQuantity = ROUND(RequestedQuantity * 1000.0, 3),
        TotalPlannedRawMaterialQuantity = ROUND(TotalPlannedRawMaterialQuantity * 1000.0, 3),
        TotalTransferredQuantity = ROUND(TotalTransferredQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionOrderItems') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionOrderItems DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionOrderItems') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionOrderItems ADD CONSTRAINT DF_ProductionOrderItems_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionOrderItems
    SET RequestedQuantity = ROUND(RequestedQuantity * 1000.0, 3),
        IssuedQuantity = ROUND(IssuedQuantity * 1000.0, 3),
        ConsumedQuantity = ROUND(ConsumedQuantity * 1000.0, 3),
        AvailableQuantityBefore = ROUND(AvailableQuantityBefore * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionOrderFormulaVersions') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionOrderFormulaVersions DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionOrderFormulaVersions') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionOrderFormulaVersions ADD CONSTRAINT DF_ProdOrderFormula_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionOrderFormulaVersions
    SET TargetOutputQuantity = ROUND(TargetOutputQuantity * 1000.0, 3),
        TotalInputQuantity = ROUND(TotalInputQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionOrderTransfers') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionOrderTransfers DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionOrderTransfers') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionOrderTransfers ADD CONSTRAINT DF_ProdOrderTransfers_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionOrderTransfers
    SET TransferredQuantity = ROUND(TransferredQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionBatches') IS NOT NULL
BEGIN
    UPDATE ProductionBatches
    SET TotalInputQuantity = ROUND(TotalInputQuantity * 1000.0, 3),
        TotalOutputQuantity = ROUND(TotalOutputQuantity * 1000.0, 3),
        TotalWasteQuantity = ROUND(TotalWasteQuantity * 1000.0, 3);
END

IF OBJECT_ID('ProductionProcesses') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionProcesses DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionProcesses') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionProcesses ADD CONSTRAINT DF_ProdProcesses_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionProcesses
    SET TotalInputQuantity = ROUND(TotalInputQuantity * 1000.0, 3),
        TotalOutputQuantity = ROUND(TotalOutputQuantity * 1000.0, 3),
        TotalWasteQuantity = ROUND(TotalWasteQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionProcessMaterials') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionProcessMaterials DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionProcessMaterials') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionProcessMaterials ADD CONSTRAINT DF_ProdProcessMats_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionProcessMaterials
    SET AvailableQuantityBefore = ROUND(AvailableQuantityBefore * 1000.0, 3),
        ConsumedQuantity = ROUND(ConsumedQuantity * 1000.0, 3),
        RemainingQuantityAfter = ROUND(RemainingQuantityAfter * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionFinishedProducts') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionFinishedProducts DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionFinishedProducts') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionFinishedProducts ADD CONSTRAINT DF_ProdFinProd_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionFinishedProducts
    SET ManufacturedQuantity = ROUND(ManufacturedQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionOutputs') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionOutputs DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionOutputs') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionOutputs ADD CONSTRAINT DF_ProdOutputs_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionOutputs
    SET Quantity = ROUND(Quantity * 1000.0, 3),
        StorageReceivedQuantity = ROUND(StorageReceivedQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionWasteRecords') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionWasteRecords DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionWasteRecords') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionWasteRecords ADD CONSTRAINT DF_ProdWasteRecs_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE ProductionWasteRecords
    SET TotalInputQuantity = ROUND(TotalInputQuantity * 1000.0, 3),
        TotalOutputQuantity = ROUND(TotalOutputQuantity * 1000.0, 3),
        WasteQuantity = ROUND(WasteQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('ProductionWorkInProcess') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE ProductionWorkInProcess DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('ProductionWorkInProcess') AND c.name = 'RecoverableUnit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE ProductionWorkInProcess ADD CONSTRAINT DF_ProdWIP_RecUnit DEFAULT N'كجم' FOR RecoverableUnit;

    UPDATE ProductionWorkInProcess
    SET MaterialQuantityIssued = ROUND(MaterialQuantityIssued * 1000.0, 3),
        FinalProductQuantity = ROUND(FinalProductQuantity * 1000.0, 3),
        WasteQuantity = ROUND(WasteQuantity * 1000.0, 3),
        RecoverableQuantity = CASE WHEN RecoverableQuantity IS NOT NULL AND (RecoverableUnit IS NULL OR LTRIM(RTRIM(RecoverableUnit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N''))
                                   THEN ROUND(RecoverableQuantity * 1000.0, 3) ELSE RecoverableQuantity END,
        RecoverableUnit = CASE WHEN RecoverableUnit IS NOT NULL THEN N'كجم' ELSE NULL END;
END

IF OBJECT_ID('DailyProductionSubmissions') IS NOT NULL
BEGIN
    UPDATE DailyProductionSubmissions
    SET TotalGrossQuantity = ROUND(TotalGrossQuantity * 1000.0, 3),
        WasteQuantity = ROUND(WasteQuantity * 1000.0, 3),
        NetProductionQuantity = ROUND(NetProductionQuantity * 1000.0, 3),
        ProductionRatePerHour = ROUND(ProductionRatePerHour * 1000.0, 3);
END

IF OBJECT_ID('DailyProductionDetails') IS NOT NULL
BEGIN
    SELECT @dropSql = N'ALTER TABLE DailyProductionDetails DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('DailyProductionDetails') AND c.name = 'Unit';
    IF @dropSql IS NOT NULL BEGIN EXEC sp_executesql @dropSql; SET @dropSql = NULL; END

    ALTER TABLE DailyProductionDetails ADD CONSTRAINT DF_DailyProdDetails_Unit DEFAULT N'كجم' FOR Unit;

    UPDATE DailyProductionDetails
    SET Quantity = ROUND(Quantity * 1000.0, 3),
        ProductionRatePerHour = ROUND(ProductionRatePerHour * 1000.0, 3),
        ProductWaste = ROUND(ProductWaste * 1000.0, 3),
        NetQuantity = ROUND(NetQuantity * 1000.0, 3),
        Unit = N'كجم'
    WHERE Unit IS NULL OR LTRIM(RTRIM(Unit)) IN (N'طن', N'أطنان', N'ton', N'tons', N't', N'');
END

IF OBJECT_ID('RawMaterials') IS NOT NULL
BEGIN
    UPDATE RawMaterials SET InitialQuantity = ROUND(InitialQuantity * 1000.0, 3);
END

IF OBJECT_ID('WarehouseBatches') IS NOT NULL
BEGIN
    UPDATE WarehouseBatches
    SET InitialQuantity = ROUND(InitialQuantity * 1000.0, 3),
        CurrentQuantity = ROUND(CurrentQuantity * 1000.0, 3);
END

IF OBJECT_ID('StorageOperations') IS NOT NULL
BEGIN
    UPDATE StorageOperations
    SET ExternalReportedWeight = CASE WHEN ExternalReportedWeight IS NOT NULL THEN ROUND(ExternalReportedWeight * 1000.0, 3) ELSE NULL END,
        InternalLoadedWeight = CASE WHEN InternalLoadedWeight IS NOT NULL THEN ROUND(InternalLoadedWeight * 1000.0, 3) ELSE NULL END,
        InternalEmptyWeight = CASE WHEN InternalEmptyWeight IS NOT NULL THEN ROUND(InternalEmptyWeight * 1000.0, 3) ELSE NULL END,
        InternalNetWeight = CASE WHEN InternalNetWeight IS NOT NULL THEN ROUND(InternalNetWeight * 1000.0, 3) ELSE NULL END,
        WeightDifference = CASE WHEN WeightDifference IS NOT NULL THEN ROUND(WeightDifference * 1000.0, 3) ELSE NULL END;
END

IF OBJECT_ID('StorageOperationItems') IS NOT NULL
BEGIN
    UPDATE StorageOperationItems SET Quantity = ROUND(Quantity * 1000.0, 3);
END

IF OBJECT_ID('StorageInventoryLedger') IS NOT NULL
BEGIN
    UPDATE StorageInventoryLedger
    SET Quantity = ROUND(Quantity * 1000.0, 3),
        RunningBalance = ROUND(RunningBalance * 1000.0, 3);
END

IF OBJECT_ID('StorageTransactions') IS NOT NULL
BEGIN
    UPDATE StorageTransactions
    SET IncomingQuantity = ROUND(IncomingQuantity * 1000.0, 3),
        OutgoingQuantity = ROUND(OutgoingQuantity * 1000.0, 3),
        OpeningBalance = ROUND(OpeningBalance * 1000.0, 3),
        ClosingBalance = ROUND(ClosingBalance * 1000.0, 3),
        InternalLoadedWeight = ROUND(InternalLoadedWeight * 1000.0, 3),
        InternalEmptyWeight = ROUND(InternalEmptyWeight * 1000.0, 3),
        InternalNetWeight = ROUND(InternalNetWeight * 1000.0, 3),
        ExternalLoadedWeight = CASE WHEN ExternalLoadedWeight IS NOT NULL THEN ROUND(ExternalLoadedWeight * 1000.0, 3) ELSE NULL END,
        ExternalEmptyWeight = CASE WHEN ExternalEmptyWeight IS NOT NULL THEN ROUND(ExternalEmptyWeight * 1000.0, 3) ELSE NULL END,
        ExternalNetWeight = CASE WHEN ExternalNetWeight IS NOT NULL THEN ROUND(ExternalNetWeight * 1000.0, 3) ELSE NULL END;
END

IF OBJECT_ID('StorageItemTransactions') IS NOT NULL
BEGIN
    UPDATE StorageItemTransactions
    SET Quantity = ROUND(Quantity * 1000.0, 3),
        UnitPrice = ROUND(UnitPrice / 1000.0, 4),
        RunningQuantityBalance = ROUND(RunningQuantityBalance * 1000.0, 3);
END

IF OBJECT_ID('Transportation') IS NOT NULL
BEGIN
    UPDATE Transportation
    SET WeightBeforeLoading = ROUND(WeightBeforeLoading * 1000.0, 3),
        WeightWhenEnteringFactory = ROUND(WeightWhenEnteringFactory * 1000.0, 3),
        WeightWhenExitingFactory = ROUND(WeightWhenExitingFactory * 1000.0, 3),
        InternalWeight = ROUND(InternalWeight * 1000.0, 3),
        ExternalLoadedWeight = ROUND(ExternalLoadedWeight * 1000.0, 3),
        ExternalEmptyWeight = ROUND(ExternalEmptyWeight * 1000.0, 3),
        ExternalNetWeight = ROUND(ExternalNetWeight * 1000.0, 3),
        NetWeight = ROUND(NetWeight * 1000.0, 3),
        ExpectedWeight = ROUND(ExpectedWeight * 1000.0, 3),
        WasteQuantity = ROUND(WasteQuantity * 1000.0, 3);
END

IF OBJECT_ID('FinanceTransactions') IS NOT NULL
BEGIN
    UPDATE FinanceTransactions
    SET WeightBeforeLoading = ROUND(WeightBeforeLoading * 1000.0, 3),
        FactoryExitWeight = ROUND(FactoryExitWeight * 1000.0, 3),
        EntryWeight = ROUND(EntryWeight * 1000.0, 3),
        ExpectedWeight = ROUND(ExpectedWeight * 1000.0, 3),
        ActualWeight = ROUND(ActualWeight * 1000.0, 3);
END

IF OBJECT_ID('Management') IS NOT NULL
BEGIN
    UPDATE Management
    SET TotalReceivedAmount = ROUND(TotalReceivedAmount * 1000.0, 3),
        AcceptedQuantity = ROUND(AcceptedQuantity * 1000.0, 3),
        UnacceptedPendingQuantity = ROUND(UnacceptedPendingQuantity * 1000.0, 3);
END

INSERT INTO SystemMigrationMarkers (MarkerKey, Notes)
VALUES (N'STANDARDIZE_UNITS_TON_TO_KG_V1', N'Converted existing ton quantities and per-ton prices to Kilograms (كجم) and EGP/KG across all tables.');

COMMIT TRANSACTION;
";
            await db.Database.ExecuteSqlRawAsync(sql, ct);
            logger.LogInformation("[DB] Kilogram (KG / كجم) unit standardization verified/applied cleanly.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[DB] Error during EnsureKgUnitStandardizationAsync.");
            throw;
        }
    }

    /// <summary>
    /// Reconciles and auto-approves all pending requests across all departments on system startup.
    /// Deducts remaining quantities on purchase orders for transportation requests,
    /// posts storage inventory ledgers, activates warehouse batches, and records audit history.
    /// </summary>
    public static async Task AutoAcceptExistingPendingRequestsAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct = default)
    {
        try
        {
            logger.LogInformation("[AutoAccept] Checking for existing PENDING records to auto-approve...");
            var now = DateTime.UtcNow;
            const string reviewer = "System (Auto-Approved)";

            // 1. Transportation
            var pendingTrans = await db.Transportations.Where(t => t.ApprovalStatus == "PENDING").ToListAsync(ct);
            if (pendingTrans.Any())
            {
                logger.LogInformation("[AutoAccept] Auto-approving {Count} pending Transportation records.", pendingTrans.Count);
                foreach (var t in pendingTrans)
                {
                    t.ApprovalStatus = "APPROVED";
                    t.TransactionStatus = "Completed";
                    t.ReviewedBy = reviewer;
                    t.ReviewedAt = now;
                    t.RejectionReason = null;

                    if (!string.IsNullOrWhiteSpace(t.PONumber))
                    {
                        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.PONumber == t.PONumber, ct);
                        if (po != null && po.RemainingQuantity > 0)
                        {
                            po.RemainingQuantity = Math.Max(0m, po.RemainingQuantity - t.NetWeight);
                            po.UpdatedAt = now;
                        }
                    }

                    await db.FormApprovalHistories.AddAsync(new FormApprovalHistory
                    {
                        FormType = "Transportation",
                        FormId = t.Id,
                        PONumber = t.PONumber,
                        TransactionOrMovementNumber = $"#{t.TransactionNumber}",
                        PreviousStatus = "PENDING",
                        NewStatus = "APPROVED",
                        Action = "APPROVED",
                        ActorName = reviewer,
                        ActorRole = "System",
                        Comment = "تم اعتماد حركة النقل تلقائياً بواسطة النظام ومطابقة الرصيد المتبقي لأمر الشراء.",
                        Timestamp = now
                    }, ct);
                }
                await db.SaveChangesAsync(ct);
            }

            // 2. Storage Operations
            var pendingOps = await db.StorageOperations.Include(o => o.Items).Where(o => o.ApprovalStatus == "PENDING").ToListAsync(ct);
            if (pendingOps.Any())
            {
                logger.LogInformation("[AutoAccept] Auto-approving {Count} pending Storage Operations.", pendingOps.Count);
                foreach (var op in pendingOps)
                {
                    op.ApprovalStatus = "APPROVED";
                    op.ReviewedBy = reviewer;
                    op.ReviewedAt = now;
                    op.RejectionReason = null;

                    if (op.OperationType.ToUpperInvariant() == "IMPORT")
                    {
                        var batches = await db.WarehouseBatches.Where(b => b.StorageOperationId == op.Id).ToListAsync(ct);
                        foreach (var b in batches)
                        {
                            b.Status = "APPROVED";
                            b.CurrentQuantity = b.InitialQuantity;
                            b.IsActive = true;
                        }

                        if (!op.IsInventoryPosted)
                        {
                            foreach (var item in op.Items)
                            {
                                var currentStock = await db.StorageInventoryLedger
                                    .Where(l => l.StorageLocationId == op.StorageLocationId && l.RawMaterialId == item.RawMaterialId)
                                    .SumAsync(l => (decimal?)l.Quantity, ct) ?? 0m;

                                var newStock = currentStock + item.Quantity;
                                await db.StorageInventoryLedger.AddAsync(new StorageInventoryLedger
                                {
                                    StorageLocationId = op.StorageLocationId,
                                    RawMaterialId = item.RawMaterialId,
                                    StorageOperationId = op.Id,
                                    StorageOperationItemId = item.Id,
                                    WarehouseBatchId = item.WarehouseBatchId,
                                    BatchNumber = item.BatchNumber,
                                    MovementType = "IMPORT",
                                    Quantity = item.Quantity,
                                    RunningBalance = newStock,
                                    MovementDate = op.TransactionDate,
                                    CreatedAt = now,
                                    CreatedBy = reviewer
                                }, ct);
                            }
                            op.IsInventoryPosted = true;
                            op.InventoryPostedAt = now;
                        }
                    }

                    await db.FormApprovalHistories.AddAsync(new FormApprovalHistory
                    {
                        FormType = "Storage",
                        FormId = op.Id,
                        PONumber = null,
                        TransactionOrMovementNumber = $"#{op.TransactionNumber}",
                        PreviousStatus = "PENDING",
                        NewStatus = "APPROVED",
                        Action = "APPROVED",
                        ActorName = reviewer,
                        ActorRole = "System",
                        Comment = "تم اعتماد إذن المستودع تلقائياً بواسطة النظام وترحيل حركة المخزون.",
                        Timestamp = now
                    }, ct);
                }
                await db.SaveChangesAsync(ct);
            }

            // 3. Storage Transactions (legacy)
            var pendingLegacyTx = await db.StorageTransactions.Where(s => s.ApprovalStatus == "PENDING").ToListAsync(ct);
            if (pendingLegacyTx.Any())
            {
                logger.LogInformation("[AutoAccept] Auto-approving {Count} legacy StorageTransactions.", pendingLegacyTx.Count);
                foreach (var tx in pendingLegacyTx)
                {
                    tx.ApprovalStatus = "APPROVED";
                    tx.ReviewedBy = reviewer;
                    tx.ReviewedAt = now;
                    tx.RejectionReason = null;
                }
                await db.SaveChangesAsync(ct);
            }

            // 4. Attendance Submissions
            var pendingAttSubs = await db.AttendanceSubmissions.Include(s => s.Records).Where(s => s.ApprovalStatus == "PENDING").ToListAsync(ct);
            if (pendingAttSubs.Any())
            {
                logger.LogInformation("[AutoAccept] Auto-approving {Count} pending AttendanceSubmissions.", pendingAttSubs.Count);
                foreach (var sub in pendingAttSubs)
                {
                    sub.ApprovalStatus = "APPROVED";
                    sub.ReviewedBy = reviewer;
                    sub.ReviewedAt = now;
                    sub.RejectionReason = null;

                    foreach (var rec in sub.Records)
                    {
                        rec.ApprovalStatus = "APPROVED";
                        rec.ReviewedBy = reviewer;
                        rec.ReviewedAt = now;
                    }

                    await db.FormApprovalHistories.AddAsync(new FormApprovalHistory
                    {
                        FormType = "Attendance",
                        FormId = sub.Id,
                        TransactionOrMovementNumber = $"ATT-{sub.Id:D4}",
                        PreviousStatus = "PENDING",
                        NewStatus = "APPROVED",
                        Action = "APPROVED",
                        ActorName = reviewer,
                        ActorRole = "System",
                        Comment = "تم اعتماد كشف الحضور والانصراف تلقائياً بواسطة النظام.",
                        Timestamp = now
                    }, ct);
                }
                await db.SaveChangesAsync(ct);
            }

            // 4.1 Standalone Attendance Records
            var standalonePendingRecs = await db.AttendanceRecords.Where(r => r.ApprovalStatus == "PENDING").ToListAsync(ct);
            if (standalonePendingRecs.Any())
            {
                logger.LogInformation("[AutoAccept] Auto-approving {Count} standalone Attendance Records.", standalonePendingRecs.Count);
                foreach (var rec in standalonePendingRecs)
                {
                    rec.ApprovalStatus = "APPROVED";
                    rec.ReviewedBy = reviewer;
                    rec.ReviewedAt = now;
                }
                await db.SaveChangesAsync(ct);
            }

            // 5. Laboratory Raw Material Reports
            var pendingLabReports = await db.LaboratoryRawMaterialReports.Where(r => r.ApprovalStatus == "PENDING").ToListAsync(ct);
            if (pendingLabReports.Any())
            {
                logger.LogInformation("[AutoAccept] Auto-approving {Count} pending Laboratory Raw Material Reports.", pendingLabReports.Count);
                foreach (var r in pendingLabReports)
                {
                    r.ApprovalStatus = "APPROVED";
                    r.ReviewedBy = reviewer;
                    r.ReviewedAt = now;

                    await db.FormApprovalHistories.AddAsync(new FormApprovalHistory
                    {
                        FormType = "LaboratoryRawMaterial",
                        FormId = r.Id,
                        PONumber = r.PONumber ?? string.Empty,
                        TransactionOrMovementNumber = $"SAMPLE-#{r.SampleCode}",
                        PreviousStatus = "PENDING",
                        NewStatus = "APPROVED",
                        Action = "APPROVED",
                        ActorName = reviewer,
                        ActorRole = "System",
                        Comment = "تم اعتماد تقرير فحص العينة تلقائياً بواسطة النظام وإتاحتها للاستلام المخزني.",
                        Timestamp = now
                    }, ct);
                }
                await db.SaveChangesAsync(ct);
            }

            // 6. Laboratory Final Conformity Certificates
            var pendingLabCerts = await db.LaboratoryFinalConformityCertificates.Where(c => c.ApprovalStatus == "PENDING").ToListAsync(ct);
            if (pendingLabCerts.Any())
            {
                logger.LogInformation("[AutoAccept] Auto-approving {Count} pending Laboratory Final Conformity Certificates.", pendingLabCerts.Count);
                foreach (var c in pendingLabCerts)
                {
                    c.ApprovalStatus = "APPROVED";
                    c.ReviewedBy = reviewer;
                    c.ReviewedAt = now;

                    await db.FormApprovalHistories.AddAsync(new FormApprovalHistory
                    {
                        FormType = "LaboratoryFinalProduct",
                        FormId = c.Id,
                        PONumber = string.Empty,
                        TransactionOrMovementNumber = $"CERT-#{c.CertificateNumber}",
                        PreviousStatus = "PENDING",
                        NewStatus = "APPROVED",
                        Action = "APPROVED",
                        ActorName = reviewer,
                        ActorRole = "System",
                        Comment = "تم اعتماد شهادة المطابقة النهائية تلقائياً بواسطة النظام.",
                        Timestamp = now
                    }, ct);
                }
                await db.SaveChangesAsync(ct);
            }

            logger.LogInformation("[AutoAccept] Auto-approval of existing pending requests completed successfully.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[AutoAccept] Error during automatic approval reconciliation.");
        }
    }

    /// <summary>
    /// Idempotently seeds the initial Cash Custody (العهدة) sheets once.
    /// Does NOT insert any sample or fake financial transactions.
    /// </summary>
    private static async Task SeedCustodyAccountsAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct = default)
    {
        var initialAccounts = new (string SectionType, string OwnerName)[]
        {
            // Factory Cash Custody (عهدة المصنع)
            ("FACTORY", "أشرف"),
            ("FACTORY", "معاذ"),
            ("FACTORY", "محمد نجاح"),

            // Company & Personal Expenses (عهدة الشركة والمصروفات الشخصية)
            ("COMPANY_PERSONAL", "معاذ"),
            ("COMPANY_PERSONAL", "رنا"),
            ("COMPANY_PERSONAL", "م/ محمد دهـا")
        };

        var existingKeys = await db.CustodyAccounts
            .Select(a => a.SectionType + "|" + a.NormalizedOwnerName)
            .ToListAsync(ct);
        var existingSet = new HashSet<string>(existingKeys, StringComparer.OrdinalIgnoreCase);

        var added = 0;
        foreach (var (sectionType, ownerName) in initialAccounts)
        {
            var normalized = ownerName.Trim().ToLowerInvariant();
            var key = $"{sectionType}|{normalized}";
            if (existingSet.Contains(key))
                continue;

            db.CustodyAccounts.Add(new CustodyAccount
            {
                SectionType = sectionType,
                OwnerName = ownerName,
                NormalizedOwnerName = normalized,
                IsSystemDefault = true,
                CreatedBy = "SYSTEM",
                CreatedAt = DateTime.UtcNow
            });
            existingSet.Add(key);
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("[Custody] Seeded {Count} initial Cash Custody accounts.", added);
        }
    }

    /// <summary>
    /// Idempotently seeds the initial Mechanical Store (المخزن الميكانيكي - 84 items)
    /// and Electrical Store (المخزن الكهربائي - 54 items) once without overwriting modified quantities.
    /// </summary>
    private static async Task SeedWarehouseStoresAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct = default)
    {
        var initialItems = new (string StoreType, string ImportKey, string ItemName, decimal Qty, string Unit)[]
        {
            // ====================================================================
            // A. MECHANICAL STORE — المخزن الميكانيكي (Part 1: 26 items)
            // ====================================================================
            ("MECHANICAL", "MECH-P1-01", "مفتاح (٧)", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-02", "مفتاح (١٠)", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P1-03", "مفتاح (١٣)", 4m, "قطعة"),
            ("MECHANICAL", "MECH-P1-04", "مفتاح (١٥)", 3m, "قطعة"),
            ("MECHANICAL", "MECH-P1-05", "مفتاح (١٦)", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-06", "مفتاح (١٧)", 4m, "قطعة"),
            ("MECHANICAL", "MECH-P1-07", "مفتاح (١٨)", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-08", "مفتاح (١٩)", 6m, "قطعة"),
            ("MECHANICAL", "MECH-P1-09", "مفتاح (٢٠-٢٢)", 11m, "قطعة"),
            ("MECHANICAL", "MECH-P1-10", "مفتاح(٢١)", 3m, "قطعة"),
            ("MECHANICAL", "MECH-P1-11", "مفتاح(٢٣)", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P1-12", "مفتاح (٢٤-٢٧)", 5m, "قطعة"),
            ("MECHANICAL", "MECH-P1-13", "مفتاح (٢٥-٢٨)", 7m, "قطعة"),
            ("MECHANICAL", "MECH-P1-14", "مفتاح (٣٠-٣٢)", 12m, "قطعة"),
            ("MECHANICAL", "MECH-P1-15", "مفتاح (٤٦)", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-16", "كلابة", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-17", "مقص سلك", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-18", "مفتاح بلدي صاروخ", 5m, "قطعة"),
            ("MECHANICAL", "MECH-P1-19", "ذرجينة (٢٠)", 6m, "قطعة"),
            ("MECHANICAL", "MECH-P1-20", "مفتاح صليبة (١٧/١٤)", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-21", "مفتاح الانكا كوكتيل", 18m, "قطعة"),
            ("MECHANICAL", "MECH-P1-22", "ماكينة لحام كبيرة ترانس (شغالة)", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-23", "ماكينة كارت لحام هاند", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-24", "ماكينة لحام ( صيانة) لا يعملوا", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P1-25", "ديسك تزكا", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P1-26", "ماكينة كهرباء صنفرة", 1m, "قطعة"),

            // ====================================================================
            // A. MECHANICAL STORE — تكملة جرد مخزن الميكانيكا (Part 2: 58 items)
            // ====================================================================
            ("MECHANICAL", "MECH-P2-01", "طقم لقم توتال", 1m, "طقم"),
            ("MECHANICAL", "MECH-P2-02", "مقياس متر", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P2-03", "علبة غرا", 2m, "علبة"),
            ("MECHANICAL", "MECH-P2-04", "مسدس سيلكون", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-05", "ماكينة برشام", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-06", "منشار خشبي", 3m, "قطعة"),
            ("MECHANICAL", "MECH-P2-07", "مكبس ترامل", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-08", "فديا", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-09", "ذرجينة خشب", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P2-10", "كوبلن مسمط", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-11", "زاوية قائمة", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-12", "طقم لقم عادي", 1m, "طقم"),
            ("MECHANICAL", "MECH-P2-13", "فديا حوائط", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-14", "مهزة", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P2-15", "يد هيلتي abt", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-16", "مبرد", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-17", "مفتاح الانكا", 21m, "قطعة"),
            ("MECHANICAL", "MECH-P2-18", "مسطرين", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P2-19", "جاويط افيز", 4m, "قطعة"),
            ("MECHANICAL", "MECH-P2-20", "منظم هواء", 7m, "قطعة"),
            ("MECHANICAL", "MECH-P2-21", "اجنة", 3m, "قطعة"),
            ("MECHANICAL", "MECH-P2-22", "شاكوش", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P2-23", "لاكور تجميع", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-24", "فرشة سلك", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-25", "فلتر زيت راجع", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-26", "فلتر زيت سحب t3", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-27", "بونتة حدادي", 19m, "قطعة"),
            ("MECHANICAL", "MECH-P2-28", "بك نحاس", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P2-29", "مفتاح زيت", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-30", "عوامة ماتور", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-31", "فلتر زيت", 3m, "قطعة"),
            ("MECHANICAL", "MECH-P2-32", "فرشة صاروخ سلك abt", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-33", "صاروخ (لا يعملوا)", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P2-34", "كومبروسر هواء صغير", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-35", "قطعة ارتيلون لمفصلة الطاحونة حرف الO", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-36", "ونش", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-37", "دراع سستيم", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-38", "لقمة٥٤", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-39", "لقمة٤٦", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-40", "لقمة٣٠", 3m, "قطعة"),
            ("MECHANICAL", "MECH-P2-41", "لقمة٢٧", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-42", "لقمة٢٢", 2m, "قطعة"),
            ("MECHANICAL", "MECH-P2-43", "لقمة١٨", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-44", "قبضة تزويدabt", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-45", "لقمة١٩", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-46", "بوكليز", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-47", "طقم دكورة الاووز", 3m, "طقم"),
            ("MECHANICAL", "MECH-P2-48", "دراع دكورة الاووز", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-49", "كوريك رفع عربية", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-50", "ماكينة تسليب", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-51", "ذرضية", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-52", "كلارك جر", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-53", "كوريك", 6m, "قطعة"),
            ("MECHANICAL", "MECH-P2-54", "فأس", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-55", "ازمة", 1m, "قطعة"),
            ("MECHANICAL", "MECH-P2-56", "دستة بكر شريط لحام كهرباء", 2m, "دستة"),
            ("MECHANICAL", "MECH-P2-57", "سلك دبرياج", 4m, "قطعة"),
            ("MECHANICAL", "MECH-P2-58", "مشحمة", 3m, "قطعة"),

            // ====================================================================
            // B. ELECTRICAL STORE — المخزن الكهربائي (54 items)
            // ====================================================================
            ("ELECTRICAL", "ELEC-01", "بنسة أمبير", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-02", "دباسة هواء abt", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-03", "طقم سستيم توتال", 1m, "طقم"),
            ("ELECTRICAL", "ELEC-04", "كونتكتور جينرون", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-05", "نضارة قطعية", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-06", "جوانتي", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-07", "بنسة تيال توتال", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-08", "بوشبوتين", 3m, "قطعة"),
            ("ELECTRICAL", "ELEC-09", "اويل سيل", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-10", "رشاش دوكو", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-11", "مفتاح كمثري فتح و قفل", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-12", "مقياس متر بالليزر توتال", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-13", "بلية 6208", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-14", "شبريون", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-15", "مثبت سن", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-16", "مفكات", 4m, "قطعة"),
            ("ELECTRICAL", "ELEC-17", "سيلكون حراري", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-18", "دبل فيس", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-19", "فرشة سلك صاروخ", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-20", "علبة مسامير", 2m, "علبة"),
            ("ELECTRICAL", "ELEC-21", "بليةuc208q", 4m, "قطعة"),
            ("ELECTRICAL", "ELEC-22", "كرسي uc207", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-23", "كرسي 206", 3m, "قطعة"),
            ("ELECTRICAL", "ELEC-24", "سبراي دوكو", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-25", "سبراي فوم", 3m, "قطعة"),
            ("ELECTRICAL", "ELEC-26", "قطعة نحاس مسمطة نص متر", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-27", "كلابة", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-28", "سستيم لقم", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-29", "روزتة ماتور", 3m, "قطعة"),
            ("ELECTRICAL", "ELEC-30", "ارت لون مسمط", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-31", "سيلكتور", 3m, "قطعة"),
            ("ELECTRICAL", "ELEC-32", "مسدس خرسانة", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-33", "شنيور بطارية ربط مسامير", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-34", "شنيور لقم", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-35", "بلية طاحونة قلاب", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-36", "استشوار توتال", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-37", "اسطوانة abt شق رخام", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-38", "عربية نقل عدة", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-39", "طقم بونت", 1m, "طقم"),
            ("ELECTRICAL", "ELEC-40", "بونتة مسلوبة هيلتي", 9m, "قطعة"),
            ("ELECTRICAL", "ELEC-41", "كشاف٣٠*٤٠", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-42", "مكوة لحام", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-43", "وش مفتاح بني اللون", 3m, "قطعة"),
            ("ELECTRICAL", "ELEC-44", "شاشة طبلية ميزان ديجيتال", 2m, "قطعة"),
            ("ELECTRICAL", "ELEC-45", "سدة", 23m, "قطعة"),
            ("ELECTRICAL", "ELEC-46", "وش المفتاح", 10m, "قطعة"),
            ("ELECTRICAL", "ELEC-47", "مفتاح ستوب", 4m, "قطعة"),
            ("ELECTRICAL", "ELEC-48", "صاروخ صغير", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-49", "صاروخ كبير", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-50", "هيلتي", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-51", "لفة مواسير سوستة ١٢ميل احمر اللون", 1m, "لفة"),
            ("ELECTRICAL", "ELEC-52", "لفة مواسير ١٢ميل ابيض اللون", 1m, "لفة"),
            ("ELECTRICAL", "ELEC-53", "ميتاب", 1m, "قطعة"),
            ("ELECTRICAL", "ELEC-54", "تونجر شحن بطاريات عربيات", 1m, "قطعة")
        };

        var existingKeys = await db.WarehouseStoreItems
            .AsNoTracking()
            .Where(i => i.ImportKey != null)
            .Select(i => i.StoreType + "|" + i.ImportKey)
            .ToListAsync(ct);

        var existingSet = new HashSet<string>(existingKeys, StringComparer.OrdinalIgnoreCase);
        var added = 0;

        foreach (var entry in initialItems)
        {
            var key = $"{entry.StoreType}|{entry.ImportKey}";
            if (existingSet.Contains(key))
                continue;

            db.WarehouseStoreItems.Add(new WarehouseStoreItem
            {
                StoreType = entry.StoreType,
                ImportKey = entry.ImportKey,
                ItemName = entry.ItemName,
                NormalizedItemName = entry.ItemName.Trim().ToLowerInvariant(),
                Description = null,
                TotalQuantity = entry.Qty,
                IssuedQuantity = 0m,
                Unit = entry.Unit,
                Notes = null,
                IsInitialSeed = true,
                CreatedBy = "SYSTEM",
                CreatedAt = DateTime.UtcNow
            });
            existingSet.Add(key);
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("[WarehouseStores] Seeded {Count} initial Mechanical/Electrical store items.", added);
        }

        // Sync confirmed quantities for Mechanical items #53 (#5 -> 6) and #58 (#1 -> 3) idempotently without duplicating records.
        var confirmedMechanicalOverrides = new (string ImportKey, string ItemName, decimal OldSeedQty, decimal TargetQty)[]
        {
            ("MECH-P2-53", "كوريك", 5m, 6m),
            ("MECH-P2-58", "مشحمة", 1m, 3m)
        };

        var synced = 0;
        foreach (var ov in confirmedMechanicalOverrides)
        {
            var existing = await db.WarehouseStoreItems
                .FirstOrDefaultAsync(i => i.StoreType == "MECHANICAL" && (i.ImportKey == ov.ImportKey || i.ItemName == ov.ItemName), ct);
            if (existing != null && existing.IsInitialSeed && existing.TotalQuantity == ov.OldSeedQty)
            {
                var hasAdjustments = await db.WarehouseStoreAdjustmentRecords.AnyAsync(a => a.StoreItemId == existing.Id, ct);
                if (!hasAdjustments)
                {
                    existing.TotalQuantity = ov.TargetQty;
                    existing.UpdatedAt = DateTime.UtcNow;
                    existing.UpdatedBy = "SYSTEM";
                    synced++;
                }
            }
        }
        if (synced > 0)
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("[WarehouseStores] Synchronized {Count} Mechanical store item quantities.", synced);
        }
    }

    /// <summary>
    /// Idempotently seeds the initial Motors Store (مخزن المواتير):
    /// 12 Working Motors (13 units) + 12 Broken/Maintenance Motors (13 units).
    /// Safe to run on every startup: uses unique (StoreType, ImportKey) index.
    /// </summary>
    private static async Task SeedMotorsStoreAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct)
    {
        var initialMotors = new (string ImportKey, string ItemName, string? Description, decimal Qty, string Unit, string ConditionStatus, string? ConditionDetails, string? Notes)[]
        {
            // A. Working Motors – المواتير السليمة (12 entries)
            ("MOT_W_01", "ماتور (20) حصان 1400 لفة في الدقيقة", "ماتور (20) حصان 1400 لفة فالدقيقة", 1m, "ماتور", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_02", "ماتور (15) حصان 1400 لفة في الدقيقة", "ماتور (15) حصان 1400 لفة فالدقيقة", 1m, "ماتور", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_03", "ماتور هزاز (3) حصان 3000 لفة في الدقيقة", "ماتور هزاز (3) حصان 3000 لفة فالدقيقة", 1m, "ماتور", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_04", "ترومبة مياه سرعته 3000 لفة في الدقيقة", "ترومبة ماية سرعته 3000 لفة فالدقيقة", 1m, "ترومبة", "WORKING", "سليمة وجاهزة للتشغيل", null),
            ("MOT_W_05", "ماتور هزاز (3) حصان 1400 لفة في الدقيقة", "ماتور هزاز (3) حصان 1400 لفة فالدقيقة", 1m, "ماتور", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_06", "ماتور سير (3) حصان 1400 لفة في الدقيقة", "ماتور سير (3) حصان 1400 لفة فالدقيقة", 1m, "ماتور", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_07", "ماتور سير (1) حصان 1400 لفة في الدقيقة", "ماتور سير (1) حصان 1400 لفة فالدقيقة", 1m, "ماتور", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_08", "ماتور ديروبوكس سير (2) حصان 1400 لفة في الدقيقة", "ماتور ديروبوكس سير (2) حصان 1400 لفة فالدقيقة", 1m, "ماتور", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_09", "ونش (3) فاز / (3) حصان 1400 لفة في الدقيقة", "ونش (3) فاز / (3) حصان 1400 لفة فالدقيقة", 1m, "ونش", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_10", "ونش (220) فولت / (3) حصان 1400 لفة في الدقيقة", "ونش (220) فولت / (3) حصان 1400 لفة فالدقيقة", 1m, "ونش", "WORKING", "سليم وجاهز للتشغيل", null),
            ("MOT_W_11", "شفاط أتربة", "عدد (2) شفاط أتربة", 2m, "قطعة", "WORKING", "سليم وجاهز للتشغيل", "إجمالي عدد (2) شفاط أتربة"),
            ("MOT_W_12", "ماتور طاحونة 15 حصان 1475 لفة", "عدد (1) ماتور طاحونة 15 حصان 1475 لفة", 1m, "ماتور", "WORKING", "سليم وجاهز للتشغيل", null),

            // B. Broken & Maintenance Motors – المواتير العطلانة والصيانة (12 entries)
            ("MOT_B_01", "ماتور بلور (10) حصان 1400 لفة", "ماتور بلور (10) حصان 1400 لفة / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_02", "ماتور مياه (2) حصان / (220) فولت", "ماتور ماية (2) حصان / (220) فولت / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_03", "ماتور هزاز (3) فاز / (380) فولت / (4) حصان", "ماتور هزاز (3) فاز / (380) فولت / (4) حصان / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_04", "ماتور دروبوكس سير (3) فاز / (2) حصان 1400 لفة", "ماتور دروبوكس سير (3) فاز / (2) حصان 1400 لفة / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_05", "ماتور مياه (220) فولت / (1) حصان 3000 لفة", "ماتور ماية (220) فولت / (1) حصان 3000 لفة / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_06", "ماتور معمل نص حصان 1400 لفة", "ماتور معمل نص حصان 1400 لفة / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_07", "ماتور مياه نص حصان 1400 لفة", "ماتور ماية نص حصان 1400 لفة / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_08", "ماتور مياه (1) حصان 1400 لفة", "ماتور ماية (1) حصان 1400 لفة / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_09", "ماتور شوروك (5) حصان", "ماتور شوروك (5) حصان / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_10", "ماتور شوروك (4) حصان دوروبوكس", "ماتور شوروك (4) حصان دوروبوكس / محروق", 1m, "ماتور", "BROKEN", "محروق", "خارج الخدمة - غير متاح للاستعارة"),
            ("MOT_B_11", "ترومبة مياه غاطس", "عدد (2) ترومبة ماية غاطس / محروق", 2m, "ترومبة", "BROKEN", "محروق", "إجمالي عدد (2) ترومبة - خارج الخدمة"),
            ("MOT_B_12", "ماتور (50) حصان / (380) فولت 1400 لفة", "ماتور (50) حصان / (380) فولت 1400 لفة / صيانة", 1m, "ماتور", "MAINTENANCE", "صيانة", "تحت الصيانة - غير متاح للاستعارة")
        };

        var existingKeys = (await db.WarehouseStoreItems
            .AsNoTracking()
            .Where(i => i.StoreType == "MOTORS" && i.ImportKey != null)
            .Select(i => i.ImportKey!)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var now = DateTime.UtcNow;
        var addedItems = new List<WarehouseStoreItem>();
        foreach (var entry in initialMotors)
        {
            if (existingKeys.Contains(entry.ImportKey)) continue;
            var item = new WarehouseStoreItem
            {
                StoreType = "MOTORS",
                ImportKey = entry.ImportKey,
                ItemName = entry.ItemName,
                NormalizedItemName = entry.ItemName.Trim().ToLowerInvariant(),
                Description = entry.Description,
                TotalQuantity = entry.Qty,
                BorrowedQuantity = 0m,
                IssuedQuantity = 0m,
                Unit = entry.Unit,
                Notes = entry.Notes,
                ConditionStatus = entry.ConditionStatus,
                ConditionDetails = entry.ConditionDetails,
                ConditionUpdatedAt = now,
                ConditionUpdatedBy = "SYSTEM",
                IsInitialSeed = true,
                CreatedBy = "SYSTEM",
                CreatedAt = now
            };
            db.WarehouseStoreItems.Add(item);
            addedItems.Add(item);
        }

        if (addedItems.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            foreach (var it in addedItems)
            {
                db.WarehouseStoreConditionHistory.Add(new WarehouseStoreConditionHistoryRecord
                {
                    StoreItemId = it.Id,
                    StoreType = "MOTORS",
                    ItemNameSnapshot = it.ItemName,
                    PreviousCondition = it.ConditionStatus,
                    NewCondition = it.ConditionStatus,
                    ConditionDetails = it.ConditionDetails,
                    Notes = "تسجيل أولي ضمن جرد مخزن المواتير",
                    ChangedBy = "SYSTEM",
                    ChangedAt = now
                });
            }
            await db.SaveChangesAsync(ct);
            logger.LogInformation("[WarehouseStores] Seeded {Count} initial Motors store items.", addedItems.Count);
        }
    }

    public static string NormalizeStoreEmployeeName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var collapsed = string.Join(" ", raw.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed
            .Replace('أ', 'ا')
            .Replace('إ', 'ا')
            .Replace('آ', 'ا')
            .Replace('ة', 'ه')
            .Replace('ى', 'ي')
            .ToLowerInvariant();
    }

    /// <summary>
    /// Idempotently seeds the 28 approved employee names for Warehouse Mechanical & Electrical Store
    /// equipment lending transactions. NEVER creates login accounts, passwords, roles, or permissions.
    /// Reuses existing Users.Id via LinkedUserId when a matching employee account already exists.
    /// </summary>
    private static async Task SeedWarehouseStoreEmployeesAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct)
    {
        var seedEmployees = new (int Order, string FullName, string? MatchUsername)[]
        {
            (1,  "أشرف إبراهيم", null),
            (2,  "محمد ناجح", "m.nagah"),
            (3,  "حمدي هاشم", null),
            (4,  "أحمد فتحي", "a.fathy"),
            (5,  "حاتم عثمان", null),
            (6,  "يوسف", null),
            (7,  "محمود محمد", null),
            (8,  "آية", "aya.lab"),
            (9,  "أسماء", null),
            (10, "سيف فتحي", null),
            (11, "حسام سوكر", null),
            (12, "محمد إبراهيم", null),
            (13, "محمد الحداد", null),
            (14, "محمد حسن", null),
            (15, "وليد عبدالمنعم", null),
            (16, "محمود طويلة", null),
            (17, "عبدو سعيد", null),
            (18, "محمد طوح", null),
            (19, "محمود الألماني", null),
            (20, "محمد عزت", null),
            (21, "أشرف عبده", null),
            (22, "خالد", null),
            (23, "صبري خلف", null),
            (24, "سلامة عبدالرازق", null),
            (25, "محمد عبدالشافي", null),
            (26, "علي عبدالراضي", null),
            (27, "ربيع حمدي", null),
            (28, "وائل حسانين", null)
        };

        var existingRows = await db.WarehouseStoreEmployees.ToListAsync(ct);
        var existingByNorm = existingRows
            .GroupBy(e => e.NormalizedFullName)
            .ToDictionary(g => g.Key, g => g.First());

        var usernamesToMatch = seedEmployees
            .Where(s => !string.IsNullOrWhiteSpace(s.MatchUsername))
            .Select(s => s.MatchUsername!.ToLowerInvariant())
            .ToList();

        var existingUsers = await db.Users
            .AsNoTracking()
            .Where(u => usernamesToMatch.Contains(u.Username.ToLower()))
            .ToListAsync(ct);
        var usersByUsername = existingUsers
            .ToDictionary(u => u.Username.ToLowerInvariant(), u => u);

        var added = 0;
        var linked = 0;

        foreach (var entry in seedEmployees)
        {
            var norm = NormalizeStoreEmployeeName(entry.FullName);
            UserAccount? matchedUser = null;
            if (!string.IsNullOrWhiteSpace(entry.MatchUsername) &&
                usersByUsername.TryGetValue(entry.MatchUsername.ToLowerInvariant(), out var found))
            {
                matchedUser = found;
            }

            if (existingByNorm.TryGetValue(norm, out var existing))
            {
                // Keep exact display name/order & link existing User account if not yet linked
                var changed = false;
                if (existing.LinkedUserId == null && matchedUser != null)
                {
                    existing.LinkedUserId = matchedUser.Id;
                    if (string.IsNullOrWhiteSpace(existing.Department))
                    {
                        existing.Department = string.IsNullOrWhiteSpace(matchedUser.Department)
                            ? AppRoles.GetDefaultDepartmentForRole(matchedUser.Role)
                            : matchedUser.Department;
                    }
                    changed = true;
                    linked++;
                }
                if (existing.DisplayOrder != entry.Order)
                {
                    existing.DisplayOrder = entry.Order;
                    changed = true;
                }
                if (!existing.IsActive)
                {
                    existing.IsActive = true;
                    changed = true;
                }
                if (changed)
                {
                    db.WarehouseStoreEmployees.Update(existing);
                }
                continue;
            }

            var dept = matchedUser == null
                ? null
                : (string.IsNullOrWhiteSpace(matchedUser.Department)
                    ? AppRoles.GetDefaultDepartmentForRole(matchedUser.Role)
                    : matchedUser.Department);

            var emp = new WarehouseStoreEmployee
            {
                FullName = entry.FullName,
                NormalizedFullName = norm,
                DisplayOrder = entry.Order,
                LinkedUserId = matchedUser?.Id,
                Department = dept,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.WarehouseStoreEmployees.Add(emp);
            existingByNorm[norm] = emp;
            added++;
        }

        if (added > 0 || linked > 0 || db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("[WarehouseStores] Employee directory synchronized (added={Added}, linkedToExistingUsers={Linked}).", added, linked);
        }
    }

    private static async Task SeedQocSuppliersAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct = default)
    {
        try
        {
            var existingSuppliers = await db.QocSuppliers.ToListAsync(ct);
            var existingByCode = existingSuppliers.ToDictionary(s => s.Code.ToUpperInvariant(), s => s);
            var legacySuppliers = await db.Suppliers.AsNoTracking().ToListAsync(ct);

            int added = 0;
            int updated = 0;

            foreach (var def in QocConstants.Suppliers)
            {
                int? linkedId = null;
                if (!string.IsNullOrWhiteSpace(def.MatchLegacyName))
                {
                    var match = legacySuppliers.FirstOrDefault(s =>
                        !string.IsNullOrWhiteSpace(s.Name) &&
                        s.Name.Contains(def.MatchLegacyName, StringComparison.OrdinalIgnoreCase));
                    linkedId = match?.Id;
                }

                if (existingByCode.TryGetValue(def.Code.ToUpperInvariant(), out var existing))
                {
                    var changed = false;
                    if (existing.NameAr != def.NameAr) { existing.NameAr = def.NameAr; changed = true; }
                    if (existing.DisplayOrder != def.DisplayOrder) { existing.DisplayOrder = def.DisplayOrder; changed = true; }
                    if (!existing.LinkedSupplierId.HasValue && linkedId.HasValue) { existing.LinkedSupplierId = linkedId; changed = true; }
                    if (!existing.IsActive) { existing.IsActive = true; changed = true; }
                    if (changed) updated++;
                    continue;
                }

                await db.QocSuppliers.AddAsync(new QocSupplier
                {
                    Code = def.Code,
                    NameAr = def.NameAr,
                    LinkedSupplierId = linkedId,
                    IsActive = true,
                    DisplayOrder = def.DisplayOrder,
                    CreatedAt = DateTime.UtcNow
                }, ct);
                added++;
            }

            if (added > 0 || updated > 0)
            {
                await db.SaveChangesAsync(ct);
                logger.LogInformation("[QOC] Master-data suppliers synchronized (added={Added}, updated={Updated}).", added, updated);
            }

            // Ensure global QOC shipment reference sequence row exists (starts at 1, never decremented)
            if (!await db.QocSequences.AnyAsync(q => q.SequenceName == "SHIPMENT_REF", ct))
            {
                await db.QocSequences.AddAsync(new QocSequence
                {
                    SequenceName = "SHIPMENT_REF",
                    NextValue = 1,
                    UpdatedAt = DateTime.UtcNow
                }, ct);
                await db.SaveChangesAsync(ct);
                logger.LogInformation("[QOC] Initialized global SHIPMENT_REF sequence starting at 1.");
            }

            // Ensure independent sequence row exists for every QOC supplier (each starts at 1 -> S-01, A-01, M-01, AL-01)
            var allQocSuppliers = await db.QocSuppliers.AsNoTracking().ToListAsync(ct);
            var existingSeqIds = (await db.QocSupplierSequences.AsNoTracking().Select(s => s.QocSupplierId).ToListAsync(ct)).ToHashSet();
            int seqAdded = 0;
            foreach (var sup in allQocSuppliers)
            {
                if (!existingSeqIds.Contains(sup.Id))
                {
                    await db.QocSupplierSequences.AddAsync(new QocSupplierSequence
                    {
                        QocSupplierId = sup.Id,
                        NextSequenceNumber = 1,
                        UpdatedAt = DateTime.UtcNow
                    }, ct);
                    seqAdded++;
                }
            }
            if (seqAdded > 0)
            {
                await db.SaveChangesAsync(ct);
                logger.LogInformation("[QOC] Initialized independent supplier shipment sequences (added={Count}).", seqAdded);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[QOC] Supplier seeding notice (table may be awaiting migration).");
        }
    }

    private static async Task SeedCoordinatorHubAsync(FaceStoneDbContext db, ILogger logger, CancellationToken ct)
    {
        try
        {
            var users = await db.Users.AsNoTracking()
                .Select(u => new { u.Id, u.Username, u.FullName })
                .ToListAsync(ct);

            Guid? FindUserId(string username) =>
                users.FirstOrDefault(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase))?.Id;

            var existingEntities = await db.CoordinatorEntities.ToListAsync(ct);
            int added = 0;
            int updated = 0;

            void EnsureEmployee(string category, string nameAr, string nameEn, string roleLabel, string username, int sortOrder)
            {
                var linkedId = FindUserId(username);
                var existing = existingEntities.FirstOrDefault(e =>
                    e.Category == category &&
                    e.IsActive &&
                    (string.Equals(e.NameAr, nameAr, StringComparison.OrdinalIgnoreCase) ||
                     (linkedId.HasValue && e.LinkedUserId == linkedId.Value)));

                if (existing == null)
                {
                    var entity = new CoordinatorEntity
                    {
                        Category = category,
                        NameAr = nameAr,
                        NameEn = nameEn,
                        TitleOrRole = roleLabel,
                        LinkedUserId = linkedId,
                        IsSystemSeeded = true,
                        IsActive = true,
                        SortOrder = sortOrder,
                        CreatedByName = "System",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    db.CoordinatorEntities.Add(entity);
                    existingEntities.Add(entity);
                    added++;
                }
                else if (linkedId.HasValue && existing.LinkedUserId == null)
                {
                    existing.LinkedUserId = linkedId;
                    existing.UpdatedAt = DateTime.UtcNow;
                    updated++;
                }
            }

            // 1. Company employees (الشركة)
            EnsureEmployee(CoordinatorHubCategories.Company, "محمد رشاد", "Mohammed Rashad", "موظف الشركة — تقنية المعلومات", "rashad", 1);
            EnsureEmployee(CoordinatorHubCategories.Company, "هناء", "Hanaa", "موظفة الشركة — الإدارة", "hanaa.mgmt", 2);
            EnsureEmployee(CoordinatorHubCategories.Company, "رنا", "Rana", "موظفة الشركة — الإدارة", "rana", 3);

            // 2. Factory employees (المصنع)
            EnsureEmployee(CoordinatorHubCategories.Factory, "أحمد فتحي", "Ahmed Fathy", "موظف المصنع — الإنتاج", "a.fathy", 1);
            EnsureEmployee(CoordinatorHubCategories.Factory, "محمد عبد القادر", "Mohammed Abdel Kader", "موظف المصنع — المخازن", "m.abdelkader", 2);
            EnsureEmployee(CoordinatorHubCategories.Factory, "آية", "Aya", "موظفة المصنع — المعمل", "aya.lab", 3);
            EnsureEmployee(CoordinatorHubCategories.Factory, "محمد ناجح", "Mohammed Nagah", "موظف المصنع — النقل واللوجستيات", "m.nagah", 4);

            // 3. Suppliers imported from real database records (no duplicates!)
            // Requested order: علاء صديق (AL), محمود جمال (M), أحمد مصطفى (A), إسلام مكاوي (S)
            var qocSuppliers = await db.QocSuppliers.AsNoTracking().ToListAsync(ct);
            var masterSuppliers = await db.Suppliers.AsNoTracking()
                .OrderBy(s => s.Id)
                .ToListAsync(ct);

            var orderedSpecs = new[]
            {
                (Code: "AL", FallbackName: "علاء صديق", MatchTokens: new[] { "علاء صديق", "علاء" }, Sort: 1),
                (Code: "M",  FallbackName: "محمود جمال", MatchTokens: new[] { "محمود جمال" }, Sort: 2),
                (Code: "A",  FallbackName: "أحمد مصطفى", MatchTokens: new[] { "أحمد مصطفى", "احمد مصطفى" }, Sort: 3),
                (Code: "S",  FallbackName: "إسلام مكاوي", MatchTokens: new[] { "إسلام مكاوي", "اسلام مكاوي" }, Sort: 4)
            };

            foreach (var spec in orderedSpecs)
            {
                var qocSup = qocSuppliers.FirstOrDefault(q =>
                    string.Equals(q.Code, spec.Code, StringComparison.OrdinalIgnoreCase));

                if (qocSup == null) continue;

                // Prefer QocSupplier.LinkedSupplierId if already linked, otherwise match primary non-test dbo.Suppliers row
                var masterSup = (qocSup.LinkedSupplierId.HasValue
                        ? masterSuppliers.FirstOrDefault(s => s.Id == qocSup.LinkedSupplierId.Value)
                        : null)
                    ?? masterSuppliers.FirstOrDefault(s =>
                        s.IsActive &&
                        !s.Name.Contains("TEST", StringComparison.OrdinalIgnoreCase) &&
                        spec.MatchTokens.Any(tok => s.Name.Contains(tok, StringComparison.OrdinalIgnoreCase)));

                var existing = existingEntities.FirstOrDefault(e =>
                    e.Category == CoordinatorHubCategories.Suppliers &&
                    (e.QocSupplierId == qocSup.Id ||
                     string.Equals(e.NameAr, qocSup.NameAr, StringComparison.OrdinalIgnoreCase)));

                if (existing == null)
                {
                    var entity = new CoordinatorEntity
                    {
                        Category = CoordinatorHubCategories.Suppliers,
                        NameAr = qocSup.NameAr,
                        NameEn = null,
                        TitleOrRole = "مورد معتمد",
                        Phone = masterSup?.PhoneNumber,
                        Email = masterSup?.Email,
                        Notes = masterSup?.Notes,
                        QocSupplierId = qocSup.Id,
                        SupplierId = masterSup?.Id,
                        SupplierCode = qocSup.Code,
                        IsSystemSeeded = true,
                        IsActive = true,
                        SortOrder = spec.Sort,
                        CreatedByName = "System",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    db.CoordinatorEntities.Add(entity);
                    existingEntities.Add(entity);
                    added++;
                }
                else
                {
                    bool changed = false;
                    if (existing.QocSupplierId == null) { existing.QocSupplierId = qocSup.Id; changed = true; }
                    if (existing.SupplierId == null && masterSup != null) { existing.SupplierId = masterSup.Id; changed = true; }
                    if (string.IsNullOrWhiteSpace(existing.SupplierCode)) { existing.SupplierCode = qocSup.Code; changed = true; }
                    if (string.IsNullOrWhiteSpace(existing.Phone) && !string.IsNullOrWhiteSpace(masterSup?.PhoneNumber)) { existing.Phone = masterSup.PhoneNumber; changed = true; }
                    if (string.IsNullOrWhiteSpace(existing.Email) && !string.IsNullOrWhiteSpace(masterSup?.Email)) { existing.Email = masterSup.Email; changed = true; }
                    if (changed) { existing.UpdatedAt = DateTime.UtcNow; updated++; }
                }
            }

            if (added > 0 || updated > 0)
            {
                await db.SaveChangesAsync(ct);
                logger.LogInformation("[CoordinatorHub] Seeded entities (added={Added}, updated={Updated}). Clients and tasks remain untouched/empty.", added, updated);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[CoordinatorHub] Entity seeding notice (tables may be awaiting migration).");
        }
    }
}