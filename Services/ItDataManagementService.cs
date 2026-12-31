using System.Data;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Services;

public class ItDataManagementService : IItDataManagementService
{
    public const string RequiredClearPhrase = "DELETE ALL DATA";
    private const string AppLockResource = "FaceStone_ItDataMgmt_Lock";
    private static readonly SemaphoreSlim _inProcessLock = new(1, 1);

    private readonly FaceStoneDbContext _db;
    private readonly IItTransactionHistoryService _txHistory;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ItDataManagementService> _logger;

    private sealed record CategorySpec(string Key, string LabelAr, string LabelEn, string[] Tables);

    // Every cleared table is ordered strictly CHILD -> PARENT so topological deletes succeed without disabling FKs.
    private static readonly CategorySpec[] ClearCategories =
    {
        new("QOC", "فحص ضبط الجودة والشحنات والدفعات (QOC)", "QOC Inspections, Shipments & Batches",
            new[] { "QocBatchTestResults", "QocBatches", "QocShipments" }),
        new("LABORATORY", "المعمل واختبارات المنتج النهائي", "Laboratory Certificates & Reports",
            new[] { "LaboratoryFinalConformityCertificates", "LaboratoryInProcessReports", "LaboratoryRawMaterialReports" }),
        new("WAREHOUSE", "حركات المستودعات والدفعات المخزنية", "Warehouse Operations, Ledger & Batches",
            new[] { "StorageInventoryLedger", "StorageItemTransactions", "StorageTransactionMovements", "StorageOperationItems", "WarehouseBatches", "StorageOperations", "StorageTransactions" }),
        new("EQUIPMENT_STORES", "حركات استعارة وصرف المعدات والأدوات والمواتير", "Tools, Equipment & Motors Transactions",
            new[] { "WarehouseStoreReturnRecords", "WarehouseStoreIssueRecords", "WarehouseStoreAdjustmentRecords", "WarehouseStoreConditionHistory", "WarehouseEquipmentLendingRecords" }),
        new("PRODUCTION", "أوامر الإنتاج والعمليات والمنتجات النهائية", "Production Orders, Processes & Outputs",
            new[] { "ProductionAttachments", "ProductionWasteRecords", "ProductionReworks", "ProductionOrderTransfers", "ProductionProcessMaterials", "ProductionOutputs", "ProductionFinishedProducts", "ProductionBatches", "ProductionProcesses", "ProductionOrderFormulaVersions", "ProductionOrderItems", "ProductionOrders", "ProductionWorkInProcess", "DailyProductionDetails", "DailyProductionSubmissions" }),
        new("TRANSPORTATION", "النقل واللوجستيات والشحنات", "Transportation Records & Shipments",
            new[] { "Transportation" }),
        new("FINANCE", "المالية والفواتير وأوامر الشراء والعُهد", "Finance, Invoices, POs & Custody Transactions",
            new[] { "InvoiceItems", "SupplierFinancialTransactions", "Invoices", "PurchaseOrderPaymentAudits", "FinancePayments", "FinanceTransactions", "PurchaseOrders", "Expenses", "BankTransactions", "CustodyTransactions" }),
        new("EMPLOYEE_OPS", "المعاملات المالية التشغيلية للموظفين", "Employee Financial & Lending Transactions",
            new[] { "EmployeeFinancialRecords", "EmployeeLendings" }),
        new("ATTENDANCE", "كشوف الحضور والانصراف ومرفقاتها", "Attendance Submissions, Records & Attachments",
            new[] { "AttendanceAttachments", "AttendanceRecords", "AttendanceSubmissions" }),
        new("COORDINATION_CHAT", "التنسيق والمهام والمحادثات والمواقع المباشرة", "Coordination Tasks, Notifications & Chat",
            new[] { "CoordinationTaskHistories", "CoordinationNotifications", "CoordinationTasks", "ChatAttachments", "LiveLocationSessions", "ChatMessages" }),
        new("APPROVALS_MGMT", "سجلات الاعتمادات والإدارة", "Approvals History & Management Records",
            new[] { "FormApprovalHistories", "Management" })
    };

    // Exact global child -> parent deletion order across ALL 57 operational tables.
    private static readonly string[] GlobalDeleteOrder =
    {
        "AttendanceAttachments", "AttendanceRecords", "AttendanceSubmissions",
        "CoordinationTaskHistories", "CoordinationNotifications", "CoordinationTasks",
        "ChatAttachments", "LiveLocationSessions", "ChatMessages",
        "DailyProductionDetails", "DailyProductionSubmissions",
        "FormApprovalHistories", "Management",
        "InvoiceItems", "SupplierFinancialTransactions", "Invoices",
        "PurchaseOrderPaymentAudits", "FinancePayments", "FinanceTransactions",
        "Expenses", "BankTransactions", "CustodyTransactions",
        "EmployeeFinancialRecords", "EmployeeLendings",
        "WarehouseStoreReturnRecords", "WarehouseStoreIssueRecords", "WarehouseStoreAdjustmentRecords",
        "WarehouseStoreConditionHistory", "WarehouseEquipmentLendingRecords",
        "ProductionAttachments", "ProductionWasteRecords", "ProductionReworks",
        "ProductionOrderTransfers", "ProductionProcessMaterials", "ProductionOutputs",
        "ProductionFinishedProducts", "ProductionBatches", "ProductionProcesses",
        "ProductionOrderFormulaVersions", "ProductionOrderItems", "ProductionOrders",
        "ProductionWorkInProcess",
        "StorageInventoryLedger", "StorageItemTransactions", "StorageTransactionMovements",
        "WarehouseBatches", "StorageOperationItems",
        "LaboratoryFinalConformityCertificates", "LaboratoryInProcessReports",
        "QocBatchTestResults", "QocBatches",
        "StorageOperations", "StorageTransactions", "QocShipments",
        "LaboratoryRawMaterialReports", "Transportation", "PurchaseOrders"
    };

    private static readonly string[] PreservedDescriptions =
    {
        "حسابات المستخدمين وبيانات تسجيل الدخول وكلمات المرور (Users)",
        "الأدوار والصلاحيات وإعدادات المصادقة (AppRoles / JWT / RevokedTokens)",
        "سجل التدقيق الأمني لإدارة الحسابات والعمليات (AccountAuditLogs)",
        "هيكل قاعدة البيانات وسجل الترحيلات (__EFMigrationsHistory / SystemMigrationMarkers)",
        "دليل الموظفين المرتبط بالمخازن (WarehouseStoreEmployees)",
        "البيانات الأساسية: الموردون، المواد الخام، المواقع المخزنية، العملاء، أكواد المشاريع، حسابات العُهد، أصناف المخازن والمعدات (تُصفَّر فقط أرصدة الاستعارة)"
    };

    private static readonly Regex SafeBackupNameRegex =
        new(@"^facestone-preclear-\d{8}_\d{6}(?:-[a-f0-9]{6})?\.json\.gz$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public ItDataManagementService(
        FaceStoneDbContext db,
        IItTransactionHistoryService txHistory,
        IWebHostEnvironment env,
        ILogger<ItDataManagementService> logger)
    {
        _db = db;
        _txHistory = txHistory;
        _env = env;
        _logger = logger;
    }

    private string GetBackupDirectory()
    {
        var contentRoot = _env.ContentRootPath ?? Directory.GetCurrentDirectory();
        var dir = Path.Combine(contentRoot, "App_Data", "backups");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        return dir;
    }

    public List<ItClearDataBackupFileDto> ListBackups()
    {
        var dir = GetBackupDirectory();
        if (!Directory.Exists(dir)) return new List<ItClearDataBackupFileDto>();

        return Directory.EnumerateFiles(dir, "facestone-preclear-*.json.gz")
            .Select(p => new FileInfo(p))
            .Where(fi => SafeBackupNameRegex.IsMatch(fi.Name))
            .OrderByDescending(fi => fi.CreationTimeUtc)
            .Select(fi => new ItClearDataBackupFileDto
            {
                FileName = fi.Name,
                FileSizeBytes = fi.Length,
                CreatedAtUtc = fi.CreationTimeUtc,
                DownloadUrl = $"/api/it-admin/data/backups/{Uri.EscapeDataString(fi.Name)}/download"
            })
            .ToList();
    }

    public (string DiskPath, string FileName)? ResolveBackupFile(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var clean = Path.GetFileName(fileName.Trim());
        if (!SafeBackupNameRegex.IsMatch(clean)) return null;

        var dir = Path.GetFullPath(GetBackupDirectory());
        var candidate = Path.GetFullPath(Path.Combine(dir, clean));
        if (!candidate.StartsWith(dir, StringComparison.OrdinalIgnoreCase) || !File.Exists(candidate))
            return null;

        return (candidate, clean);
    }

    // =========================================================================
    // CLEAR ALL PREVIEW & EXECUTION
    // =========================================================================

    public async Task<ItClearDataPreviewDto> GetClearAllPreviewAsync(CancellationToken ct = default)
    {
        var counts = await GetOperationalTableCountsAsync(ct);
        var categories = new List<ItClearDataCategoryCountDto>();
        long total = 0;

        foreach (var spec in ClearCategories)
        {
            long catSum = 0;
            foreach (var tbl in spec.Tables)
            {
                if (counts.TryGetValue(tbl, out var c)) catSum += c;
            }
            total += catSum;
            categories.Add(new ItClearDataCategoryCountDto
            {
                CategoryKey = spec.Key,
                CategoryAr = spec.LabelAr,
                CategoryEn = spec.LabelEn,
                RecordCount = catSum,
                TableNames = spec.Tables.ToList()
            });
        }

        var attPaths = await CollectAllAttachmentStoredPathsAsync(ct);
        var distinctDiskFiles = attPaths
            .Select(x => ResolveSafeUploadDiskPath(x.Path, x.Folder))
            .Where(p => p != null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        return new ItClearDataPreviewDto
        {
            TotalRecordsToDelete = total,
            AttachmentsFilesCount = distinctDiskFiles,
            Categories = categories,
            PreservedItems = PreservedDescriptions.ToList(),
            BackupSupported = true,
            BackupMethod = "JSON_GZIP_SNAPSHOT",
            BackupNoteAr = "سيتم إنشاء نسخة احتياطية مضغوطة (.json.gz) لكافة البيانات التشغيلية داخل مجلد آمن على الخادم (App_Data/backups) وتأكيد نجاحها قبل تنفيذ أي حذف. لا تحتوي النسخة الاحتياطية على كلمات المرور أو حسابات المستخدمين."
        };
    }

    public async Task<(bool Success, string? ErrorMessage, ItClearDataResultDto? Result)> ClearAllOperationalDataAsync(
        ItClearDataRequestDto request,
        UserAccount actor,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (request == null || !string.Equals(request.ConfirmationPhrase?.Trim(), RequiredClearPhrase, StringComparison.Ordinal))
        {
            return (false, $"يجب كتابة عبارة التأكيد المطلوبة حرفياً: {RequiredClearPhrase}", null);
        }

        if (!request.FinalConfirmed)
        {
            return (false, "يجب تأكيد الموافقة النهائية قبل تنفيذ مسح البيانات.", null);
        }

        if (!await _inProcessLock.WaitAsync(TimeSpan.FromSeconds(5), ct))
        {
            return (false, "توجد عملية حذف بيانات أخرى جارية حالياً. يرجى الانتظار حتى تنتهي.", null);
        }

        try
        {
            var conn = _db.Database.GetDbConnection();
            var shouldClose = conn.State != ConnectionState.Open;
            if (shouldClose) await conn.OpenAsync(ct);

            try
            {
                if (!await TryAcquireAppLockAsync(conn, ct))
                {
                    return (false, "توجد عملية حذف بيانات أخرى جارية حالياً على الخادم. يرجى المحاولة بعد قليل.", null);
                }

                try
                {
                    // 1. Collect pre-clear counts & all stored attachment paths
                    var countsBefore = await GetOperationalTableCountsAsync(ct);
                    var categorySummary = ClearCategories.Select(spec => new ItClearDataCategoryCountDto
                    {
                        CategoryKey = spec.Key,
                        CategoryAr = spec.LabelAr,
                        CategoryEn = spec.LabelEn,
                        RecordCount = spec.Tables.Sum(t => countsBefore.TryGetValue(t, out var v) ? v : 0),
                        TableNames = spec.Tables.ToList()
                    }).ToList();

                    var totalBefore = categorySummary.Sum(c => c.RecordCount);
                    var attEntries = await CollectAllAttachmentStoredPathsAsync(ct);

                    // 2. MANDATORY Backup before executing clear-all (aborts cleanly if backup fails)
                    string? backupFileName = null;
                    string? backupDownloadUrl = null;
                    bool backupCreated = false;
                    if (request.CreateBackup)
                    {
                        try
                        {
                            backupFileName = await CreateLogicalGzipBackupAsync(conn, ct);
                            backupCreated = !string.IsNullOrWhiteSpace(backupFileName);
                            backupDownloadUrl = $"/api/it-admin/data/backups/{Uri.EscapeDataString(backupFileName!)}/download";
                        }
                        catch (Exception exBak)
                        {
                            _logger.LogError(exBak, "[IT DATA MGMT] Mandatory pre-clear backup failed. Aborting clear-all safely.");
                            return (false, $"تم إيقاف المسح تلقائياً لأن إنشاء النسخة الاحتياطية فشل: {exBak.Message}", null);
                        }
                    }

                    // 3. Execute atomic clear-all inside a single database transaction
                    long totalDeleted = 0;
                    await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                    var dbTx = tx.GetDbTransaction();

                    try
                    {
                        // Break circular FK pointers safely before child-to-parent deletion
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.WarehouseEquipment','U') IS NOT NULL UPDATE dbo.WarehouseEquipment SET ActiveLendingRecordId = NULL, CurrentHolderUserId = NULL, CurrentHolderName = NULL, LentAt = NULL, Status = N'Available';", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.QocBatches','U') IS NOT NULL UPDATE dbo.QocBatches SET WarehouseBatchId = NULL;", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.ProductionFinishedProducts','U') IS NOT NULL UPDATE dbo.ProductionFinishedProducts SET LaboratoryCertificateId = NULL, WarehouseImportOperationId = NULL;", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.ProductionOutputs','U') IS NOT NULL UPDATE dbo.ProductionOutputs SET LaboratoryCertificateId = NULL, StorageOperationId = NULL;", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.WarehouseBatches','U') IS NOT NULL UPDATE dbo.WarehouseBatches SET LaboratoryReportId = NULL, LaboratoryCertificateId = NULL, ProductionFinishedProductId = NULL, QocBatchId = NULL, QocShipmentId = NULL;", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.ChatMessages','U') IS NOT NULL UPDATE dbo.ChatMessages SET CoordinationTaskId = NULL, LiveSessionId = NULL;", ct);

                        foreach (var tbl in GlobalDeleteOrder)
                        {
                            var safeTbl = QuoteSqlIdent(tbl);
                            using var existsCmd = conn.CreateCommand();
                            existsCmd.Transaction = dbTx;
                            existsCmd.CommandText = "SELECT CASE WHEN OBJECT_ID(@obj, 'U') IS NOT NULL THEN 1 ELSE 0 END;";
                            existsCmd.Parameters.Add(new SqlParameter("@obj", $"dbo.{tbl}"));
                            if (Convert.ToInt32(await existsCmd.ExecuteScalarAsync(ct)) != 1)
                                continue;

                            using var delCmd = conn.CreateCommand();
                            delCmd.Transaction = dbTx;
                            delCmd.CommandTimeout = 120;
                            delCmd.CommandText = $"DELETE FROM {safeTbl};";
                            var affected = await delCmd.ExecuteNonQueryAsync(ct);
                            if (affected > 0) totalDeleted += affected;

                            // Reseed identity counter cleanly to 0 (next row starts at 1)
                            await ExecNonQueryAsync(conn, dbTx,
                                $"IF EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id = OBJECT_ID(N'dbo.{tbl}')) DBCC CHECKIDENT (N'dbo.{tbl}', RESEED, 0);", ct);
                        }

                        // Reset borrowed/issued quantities on preserved WarehouseStoreItems catalog
                        await ExecNonQueryAsync(conn, dbTx,
                            "IF OBJECT_ID('dbo.WarehouseStoreItems','U') IS NOT NULL UPDATE dbo.WarehouseStoreItems SET BorrowedQuantity = 0, IssuedQuantity = 0;", ct);

                        // Reset operational sequence counters cleanly to 1
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.QocSequences','U') IS NOT NULL UPDATE dbo.QocSequences SET NextValue = 1, UpdatedAt = GETUTCDATE();", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.QocSupplierSequences','U') IS NOT NULL UPDATE dbo.QocSupplierSequences SET NextSequenceNumber = 1, UpdatedAt = GETUTCDATE();", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.ProductionSequences','U') IS NOT NULL UPDATE dbo.ProductionSequences SET NextValue = 1;", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.StorageSequences','U') IS NOT NULL UPDATE dbo.StorageSequences SET NextValue = 1;", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.LaboratoryProductionSequences','U') IS NOT NULL UPDATE dbo.LaboratoryProductionSequences SET NextValue = 1;", ct);
                        await ExecNonQueryAsync(conn, dbTx, "IF OBJECT_ID('dbo.LaboratoryUserSampleSequences','U') IS NOT NULL UPDATE dbo.LaboratoryUserSampleSequences SET NextSampleNumber = 1, UpdatedAt = GETUTCDATE();", ct);

                        // Preserve permanent audit entry documenting the clear-all event
                        _db.AccountAuditLogs.Add(new AccountAuditLog
                        {
                            ActorUserId = actor.Id,
                            ActorUsername = actor.Username,
                            ActorName = actor.FullName,
                            TargetUsername = "ALL_OPERATIONAL_DATA",
                            TargetName = "مسح جميع البيانات التشغيلية",
                            Action = "CLEAR_ALL_OPERATIONAL_DATA",
                            Details = $"Deleted {totalDeleted} operational rows (preview={totalBefore}). Backup={(backupCreated ? backupFileName : "SKIPPED")}. Reason={(string.IsNullOrWhiteSpace(request.Reason) ? "—" : request.Reason.Trim())}",
                            IpAddress = ipAddress,
                            Timestamp = DateTime.UtcNow
                        });
                        await _db.SaveChangesAsync(ct);

                        await tx.CommitAsync(ct);
                    }
                    catch (Exception exTx)
                    {
                        await tx.RollbackAsync(ct);
                        _logger.LogError(exTx, "[IT DATA MGMT] Clear-all transaction rolled back due to error.");
                        return (false, $"فشلت عملية مسح البيانات وتم التراجع الكامل دون حذف أي سجل: {exTx.Message}", null);
                    }

                    // 4. Delete physical uploaded attachment files strictly inside uploads/ after DB commit
                    var (filesDeleted, filesMissing) = DeletePhysicalFilesIfUnreferenced(attEntries, Array.Empty<string>(), skipDbCheck: true);

                    _logger.LogWarning("[IT DATA MGMT] IT Admin {Username} cleared all operational data: rows={Rows}, filesDeleted={Files}, backup={Backup}.",
                        actor.Username, totalDeleted, filesDeleted, backupFileName ?? "none");

                    return (true, null, new ItClearDataResultDto
                    {
                        BackupCreated = backupCreated,
                        BackupFileName = backupFileName,
                        BackupDownloadUrl = backupDownloadUrl,
                        BackupFormat = "JSON_GZIP_SNAPSHOT",
                        TotalRecordsDeleted = totalDeleted,
                        FilesDeletedCount = filesDeleted,
                        FilesMissingCount = filesMissing,
                        CategorySummary = categorySummary,
                        CompletedAtUtc = DateTime.UtcNow,
                        Message = $"تم مسح جميع البيانات التشغيلية بنجاح ({totalDeleted:N0} سجل، و{filesDeleted} ملف مرفق) مع الحفاظ الكامل على حسابات المستخدمين والأدوار والصلاحيات والإعدادات الأساسية."
                    });
                }
                finally
                {
                    await ReleaseAppLockAsync(conn);
                }
            }
            finally
            {
                if (shouldClose && conn.State == ConnectionState.Open)
                    await conn.CloseAsync();
            }
        }
        finally
        {
            _inProcessLock.Release();
        }
    }

    private async Task<string> CreateLogicalGzipBackupAsync(System.Data.Common.DbConnection conn, CancellationToken ct)
    {
        var dir = GetBackupDirectory();
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var fileName = $"facestone-preclear-{DateTime.UtcNow:yyyyMMdd_HHmmss}-{suffix}.json.gz";
        var fullPath = Path.Combine(dir, fileName);

        await using var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await using var gz = new GZipStream(fs, CompressionLevel.Optimal);
        await using var writer = new Utf8JsonWriter(gz, new JsonWriterOptions { Indented = false });

        writer.WriteStartObject();
        writer.WriteString("createdAtUtc", DateTime.UtcNow.ToString("O"));
        writer.WriteString("format", "FaceStone-Operational-Backup-v1");
        writer.WriteBoolean("containsUsersOrCredentials", false);
        writer.WriteStartObject("tables");

        foreach (var tbl in GlobalDeleteOrder)
        {
            using var existsCmd = conn.CreateCommand();
            existsCmd.CommandText = "SELECT CASE WHEN OBJECT_ID(@obj, 'U') IS NOT NULL THEN 1 ELSE 0 END;";
            existsCmd.Parameters.Add(new SqlParameter("@obj", $"dbo.{tbl}"));
            if (Convert.ToInt32(await existsCmd.ExecuteScalarAsync(ct)) != 1)
                continue;

            writer.WriteStartArray(tbl);
            using var selCmd = conn.CreateCommand();
            selCmd.CommandTimeout = 120;
            selCmd.CommandText = $"SELECT * FROM {QuoteSqlIdent(tbl)};";
            using var r = await selCmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                writer.WriteStartObject();
                for (int i = 0; i < r.FieldCount; i++)
                {
                    var name = r.GetName(i);
                    if (r.IsDBNull(i))
                    {
                        writer.WriteNull(name);
                    }
                    else
                    {
                        var val = r.GetValue(i);
                        switch (val)
                        {
                            case bool b: writer.WriteBoolean(name, b); break;
                            case byte by: writer.WriteNumber(name, by); break;
                            case short s: writer.WriteNumber(name, s); break;
                            case int iv: writer.WriteNumber(name, iv); break;
                            case long lv: writer.WriteNumber(name, lv); break;
                            case decimal dec: writer.WriteNumber(name, dec); break;
                            case double dbl: writer.WriteNumber(name, dbl); break;
                            case float flt: writer.WriteNumber(name, flt); break;
                            case DateTime dt: writer.WriteString(name, dt.ToString("O")); break;
                            case Guid g: writer.WriteString(name, g.ToString()); break;
                            case byte[] bytes: writer.WriteBase64String(name, bytes); break;
                            default: writer.WriteString(name, val.ToString()); break;
                        }
                    }
                }
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
        await writer.FlushAsync(ct);

        var fi = new FileInfo(fullPath);
        if (!fi.Exists || fi.Length == 0)
            throw new IOException("Backup file was empty after writing.");

        return fileName;
    }

    // =========================================================================
    // INDIVIDUAL TRANSACTION DELETE PREVIEW & EXECUTION
    // =========================================================================

    public async Task<ItDeleteTransactionPreviewDto?> PreviewDeleteTransactionAsync(string key, CancellationToken ct = default)
    {
        if (!TryParseKey(key, out var prefix, out var rawId)) return null;

        var detail = await _txHistory.GetTransactionDetailAsync(key, ct);
        if (detail == null) return null;

        var preview = new ItDeleteTransactionPreviewDto
        {
            Key = detail.Key,
            TransactionId = detail.TransactionId,
            TransactionTypeAr = detail.TransactionTypeAr,
            DepartmentAr = detail.DepartmentAr,
            Employee = detail.Employee,
            ReferenceNumber = detail.ReferenceNumber,
            CreatedAt = detail.CreatedAt,
            AttachmentsCount = detail.Attachments.Count,
            CanDelete = true
        };

        await EvaluateDeletePlanAsync(prefix, rawId, preview, execute: false, ct);
        return preview;
    }

    public async Task<(bool Success, int StatusCode, string? ErrorMessage, ItDeleteTransactionResultDto? Result)> DeleteTransactionAsync(
        string key,
        ItDeleteTransactionRequestDto request,
        UserAccount actor,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (request == null || !request.Confirmed)
            return (false, StatusCodes.Status400BadRequest, "يجب تأكيد عملية الحذف قبل التنفيذ.", null);

        if (!TryParseKey(key, out var prefix, out var rawId))
            return (false, StatusCodes.Status404NotFound, "معرف العملية غير صالح.", null);

        if (!await _inProcessLock.WaitAsync(TimeSpan.FromSeconds(5), ct))
            return (false, StatusCodes.Status409Conflict, "توجد عملية حذف أخرى جارية حالياً. يرجى المحاولة بعد لحظات.", null);

        try
        {
            var detail = await _txHistory.GetTransactionDetailAsync(key, ct);
            if (detail == null)
                return (false, StatusCodes.Status404NotFound, "العملية المطلوبة غير موجودة أو تم حذفها مسبقاً.", null);

            var preview = new ItDeleteTransactionPreviewDto
            {
                Key = detail.Key,
                TransactionId = detail.TransactionId,
                TransactionTypeAr = detail.TransactionTypeAr,
                DepartmentAr = detail.DepartmentAr,
                Employee = detail.Employee,
                ReferenceNumber = detail.ReferenceNumber,
                CreatedAt = detail.CreatedAt,
                AttachmentsCount = detail.Attachments.Count,
                CanDelete = true
            };

            var attachmentEntries = detail.Attachments
                .Select(a => (a.FileName, a.Department))
                .ToList();

            var conn = _db.Database.GetDbConnection();
            var shouldClose = conn.State != ConnectionState.Open;
            if (shouldClose) await conn.OpenAsync(ct);

            List<(string Path, string Folder)> collectedPaths = new();
            int deletedCount = 0;

            try
            {
                if (!await TryAcquireAppLockAsync(conn, ct))
                    return (false, StatusCodes.Status409Conflict, "توجد عملية حذف أخرى جارية حالياً على الخادم.", null);

                try
                {
                    await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                    try
                    {
                        collectedPaths = await CollectEntityAttachmentPathsAsync(prefix, rawId, ct);
                        deletedCount = await EvaluateDeletePlanAsync(prefix, rawId, preview, execute: true, ct);

                        if (!preview.CanDelete)
                        {
                            await tx.RollbackAsync(ct);
                            return (false, StatusCodes.Status409Conflict,
                                preview.BlockingReason ?? "لا يمكن حذف هذه العملية لوجود سجلات أخرى معتمدة عليها.", null);
                        }

                        _db.AccountAuditLogs.Add(new AccountAuditLog
                        {
                            ActorUserId = actor.Id,
                            ActorUsername = actor.Username,
                            ActorName = actor.FullName,
                            TargetUsername = detail.TransactionId,
                            TargetName = $"{detail.TransactionTypeAr} ({detail.DepartmentAr})",
                            Action = "DELETE_TRANSACTION",
                            Details = $"Key={detail.Key}; DeletedRecords={deletedCount}; Attachments={collectedPaths.Count}; Reason={(string.IsNullOrWhiteSpace(request.Reason) ? "—" : request.Reason.Trim())}",
                            IpAddress = ipAddress,
                            Timestamp = DateTime.UtcNow
                        });

                        await _db.SaveChangesAsync(ct);
                        await tx.CommitAsync(ct);
                    }
                    catch (Exception exTx)
                    {
                        await tx.RollbackAsync(ct);
                        _logger.LogError(exTx, "[IT DATA MGMT] Delete transaction failed & rolled back for key={Key}.", key);
                        return (false, StatusCodes.Status500InternalServerError,
                            $"تعذر حذف العملية وتم التراجع عن التغييرات لحماية سلامة البيانات: {exTx.Message}", null);
                    }
                }
                finally
                {
                    await ReleaseAppLockAsync(conn);
                }
            }
            finally
            {
                if (shouldClose && conn.State == ConnectionState.Open)
                    await conn.CloseAsync();
            }

            // Safely delete unreferenced physical files strictly inside uploads/
            var (filesDeleted, _) = DeletePhysicalFilesIfUnreferenced(collectedPaths, Array.Empty<string>(), skipDbCheck: false);

            _logger.LogWarning("[IT DATA MGMT] IT Admin {Username} deleted transaction {Key} ({TxId}): records={Records}, filesDeleted={Files}.",
                actor.Username, detail.Key, detail.TransactionId, deletedCount, filesDeleted);

            return (true, StatusCodes.Status200OK, null, new ItDeleteTransactionResultDto
            {
                Key = detail.Key,
                TransactionId = detail.TransactionId,
                DeletedRecordsCount = deletedCount,
                DeletedAttachmentsCount = filesDeleted,
                Warnings = preview.Warnings,
                Message = $"تم حذف العملية {detail.TransactionId} بنجاح ({deletedCount} سجل)."
            });
        }
        finally
        {
            _inProcessLock.Release();
        }
    }

    private async Task<int> EvaluateDeletePlanAsync(
        string prefix, string rawId, ItDeleteTransactionPreviewDto preview, bool execute, CancellationToken ct)
    {
        int deleted = 0;
        bool hasInt = int.TryParse(rawId, out var intId);

        void Block(string reason)
        {
            preview.CanDelete = false;
            preview.BlockingReason = reason;
        }
        void AddAffected(string label, int count)
        {
            if (count > 0) preview.AffectedRecords.Add(new ItDeleteAffectedRecordDto { Label = label, Count = count });
        }

        switch (prefix)
        {
            case "qoc_shp" when hasInt:
            {
                var shp = await _db.QocShipments.Include(s => s.Batches).ThenInclude(b => b.TestResults).FirstOrDefaultAsync(s => s.Id == intId, ct);
                if (shp == null) { Block("الشحنة غير موجودة."); return 0; }
                var whBatches = await _db.WarehouseBatches.CountAsync(b => b.QocShipmentId == intId, ct);
                var stgOps = await _db.StorageOperations.CountAsync(o => o.QocShipmentId == intId, ct);
                if (whBatches > 0 || stgOps > 0)
                {
                    Block($"لا يمكن حذف شحنة QOC لأنها مستوردة بالفعل في المستودع ({stgOps} إذن استلام، {whBatches} دفعة مخزنية). يرجى حذف إذن الاستلام من المستودع أولاً.");
                    return 0;
                }
                var testCount = shp.Batches.Sum(b => b.TestResults.Count);
                AddAffected("شحنة QOC", 1);
                AddAffected("دفعات QOC", shp.Batches.Count);
                AddAffected("نتائج اختبارات الجودة (النعومة/الرطوبة/اللون)", testCount);
                if (execute)
                {
                    _db.QocBatchTestResults.RemoveRange(shp.Batches.SelectMany(b => b.TestResults));
                    _db.QocBatches.RemoveRange(shp.Batches);
                    _db.QocShipments.Remove(shp);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + shp.Batches.Count + testCount;
                }
                return deleted;
            }

            case "lab_cert" when hasInt:
            {
                var cert = await _db.LaboratoryFinalConformityCertificates.FirstOrDefaultAsync(c => c.Id == intId, ct);
                if (cert == null) { Block("شهادة المطابقة غير موجودة."); return 0; }
                var linkedFps = await _db.ProductionFinishedProducts.Where(f => f.LaboratoryCertificateId == intId).ToListAsync(ct);
                var linkedOuts = await _db.ProductionOutputs.Where(o => o.LaboratoryCertificateId == intId).ToListAsync(ct);
                var linkedBatches = await _db.WarehouseBatches.CountAsync(b => b.LaboratoryCertificateId == intId, ct);
                if (linkedBatches > 0)
                {
                    Block($"لا يمكن حذف شهادة المطابقة لارتباطها بعدد {linkedBatches} دفعة مخزنية نشطة.");
                    return 0;
                }
                var approvals = await _db.FormApprovalHistories.Where(h => h.FormType == "LaboratoryFinalCert" && h.FormId == intId).ToListAsync(ct);
                AddAffected("شهادة مطابقة نهائية", 1);
                AddAffected("سجلات اعتماد", approvals.Count);
                if (linkedFps.Count > 0) preview.Warnings.Add($"سيتم فك ارتباط {linkedFps.Count} منتج نهائي بهذه الشهادة وإعادته إلى حالة قيد الفحص.");
                if (linkedOuts.Count > 0) preview.Warnings.Add($"سيتم فك ارتباط {linkedOuts.Count} مخرج إنتاج بهذه الشهادة.");
                if (execute)
                {
                    foreach (var fp in linkedFps)
                    {
                        fp.LaboratoryCertificateId = null;
                        fp.LaboratoryCertificateNumber = null;
                        fp.LaboratoryConformityStatus = "PENDING_TESTING";
                    }
                    foreach (var o in linkedOuts) o.LaboratoryCertificateId = null;
                    _db.FormApprovalHistories.RemoveRange(approvals);
                    _db.LaboratoryFinalConformityCertificates.Remove(cert);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + approvals.Count;
                }
                return deleted;
            }

            case "lab_inproc" when hasInt:
            {
                var rep = await _db.LaboratoryInProcessReports.FirstOrDefaultAsync(r => r.Id == intId, ct);
                if (rep == null) { Block("تقرير الفحص غير موجود."); return 0; }
                AddAffected("تقرير فحص أثناء التشغيل", 1);
                if (execute)
                {
                    _db.LaboratoryInProcessReports.Remove(rep);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1;
                }
                return deleted;
            }

            case "lab_raw" when hasInt:
            {
                var rep = await _db.LaboratoryRawMaterialReports.FirstOrDefaultAsync(r => r.Id == intId, ct);
                if (rep == null) { Block("تقرير المعمل غير موجود."); return 0; }
                var wbCount = await _db.WarehouseBatches.CountAsync(b => b.LaboratoryReportId == intId, ct);
                if (wbCount > 0)
                {
                    Block($"لا يمكن حذف تقرير المعمل التاريخي لارتباطه بعدد {wbCount} دفعة مخزنية.");
                    return 0;
                }
                var linkedCerts = await _db.LaboratoryFinalConformityCertificates.Where(c => c.RawMaterialReportId == intId).ToListAsync(ct);
                var linkedInProc = await _db.LaboratoryInProcessReports.Where(c => c.RawMaterialReportId == intId).ToListAsync(ct);
                var approvals = await _db.FormApprovalHistories.Where(h => h.FormType == "Laboratory" && h.FormId == intId).ToListAsync(ct);
                AddAffected("تقرير خامات تاريخي", 1);
                AddAffected("سجلات اعتماد", approvals.Count);
                if (linkedCerts.Count > 0 || linkedInProc.Count > 0)
                    preview.Warnings.Add("سيتم فك ارتباط الشهادات أو التقارير المرتبطة بهذا السجل التاريخي دون حذفها.");
                if (execute)
                {
                    foreach (var c in linkedCerts) c.RawMaterialReportId = null;
                    foreach (var r in linkedInProc) r.RawMaterialReportId = null;
                    _db.FormApprovalHistories.RemoveRange(approvals);
                    _db.LaboratoryRawMaterialReports.Remove(rep);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + approvals.Count;
                }
                return deleted;
            }

            case "stg_op" when hasInt:
            {
                var op = await _db.StorageOperations.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == intId, ct);
                if (op == null) { Block("إذن المستودع غير موجود."); return 0; }
                var batches = await _db.WarehouseBatches.Where(b => b.StorageOperationId == intId).ToListAsync(ct);
                var batchIds = batches.Select(b => b.Id).ToList();
                var itemIds = op.Items.Select(i => i.Id).ToList();

                var usedInProdOrders = await _db.ProductionOrders.CountAsync(p => p.StorageOperationId == intId, ct);
                var usedInProdOutputs = await _db.ProductionOutputs.CountAsync(p => p.StorageOperationId == intId, ct);
                var usedInWip = await _db.ProductionWorkInProcess.CountAsync(w => w.StorageOperationId == intId || (w.WarehouseBatchId.HasValue && batchIds.Contains(w.WarehouseBatchId.Value)), ct);
                var usedInTransfers = batchIds.Count > 0 ? await _db.ProductionOrderTransfers.CountAsync(t => batchIds.Contains(t.WarehouseBatchId), ct) : 0;
                var usedInProcMats = batchIds.Count > 0 ? await _db.ProductionProcessMaterials.CountAsync(m => batchIds.Contains(m.WarehouseBatchId), ct) : 0;
                var usedInExportItems = batchIds.Count > 0 ? await _db.StorageOperationItems.CountAsync(i => i.StorageOperationId != intId && i.WarehouseBatchId.HasValue && batchIds.Contains(i.WarehouseBatchId.Value), ct) : 0;
                if (usedInProdOrders + usedInProdOutputs + usedInWip + usedInTransfers + usedInProcMats + usedInExportItems > 0)
                {
                    Block($"لا يمكن حذف إذن المستودع لارتباطه بعمليات لاحقة (أوامر إنتاج: {usedInProdOrders}، مخرجات إنتاج: {usedInProdOutputs}، تحويلات إنتاج: {usedInTransfers}، مواد عمليات إنتاج: {usedInProcMats}، أذونات أخرى: {usedInExportItems}). يرجى حذف العمليات التابعة أولاً.");
                    return 0;
                }

                var ledgerRows = await _db.StorageInventoryLedger.Where(l => l.StorageOperationId == intId || (l.WarehouseBatchId.HasValue && batchIds.Contains(l.WarehouseBatchId.Value)) || (l.StorageOperationItemId.HasValue && itemIds.Contains(l.StorageOperationItemId.Value))).ToListAsync(ct);
                var qocLinkedBatches = await _db.QocBatches.Where(q => q.StorageOperationId == intId || (q.WarehouseBatchId.HasValue && batchIds.Contains(q.WarehouseBatchId.Value))).ToListAsync(ct);
                var approvals = await _db.FormApprovalHistories.Where(h => h.FormType == "Storage" && h.FormId == intId).ToListAsync(ct);

                AddAffected("إذن مستودع", 1);
                AddAffected("بنود الإذن", op.Items.Count);
                AddAffected("دفعات مخزنية", batches.Count);
                AddAffected("حركات دفتر المخزون (Ledger)", ledgerRows.Count);
                AddAffected("سجلات اعتماد", approvals.Count);
                if (qocLinkedBatches.Count > 0)
                    preview.Warnings.Add($"سيتم إعادة حالة {qocLinkedBatches.Count} دفعة QOC إلى «غير مستوردة» لتحديث ربط المستودع بدقة.");
                if (execute)
                {
                    foreach (var qb in qocLinkedBatches)
                    {
                        qb.WarehouseBatchId = null;
                        qb.StorageOperationId = null;
                        qb.IsImportedToWarehouse = false;
                        qb.ImportedAt = null;
                    }
                    _db.StorageInventoryLedger.RemoveRange(ledgerRows);
                    _db.WarehouseBatches.RemoveRange(batches);
                    _db.StorageOperationItems.RemoveRange(op.Items);
                    _db.FormApprovalHistories.RemoveRange(approvals);
                    _db.StorageOperations.Remove(op);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + op.Items.Count + batches.Count + ledgerRows.Count + approvals.Count;
                }
                return deleted;
            }

            case "stg_tx" when hasInt:
            {
                var txRow = await _db.StorageTransactions.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (txRow == null) { Block("الحركة المخزنية غير موجودة."); return 0; }
                var moves = await _db.StorageTransactionMovements.Where(m => m.StorageTransactionId == intId).ToListAsync(ct);
                AddAffected("حركة مخزنية تاريخية", 1);
                AddAffected("تفاصيل التحركات", moves.Count);
                if (execute)
                {
                    _db.StorageTransactionMovements.RemoveRange(moves);
                    _db.StorageTransactions.Remove(txRow);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + moves.Count;
                }
                return deleted;
            }

            case "wh_issue" when hasInt:
            {
                var issue = await _db.WarehouseStoreIssueRecords.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (issue == null) { Block("سجل الصرف / الاستعارة غير موجود."); return 0; }
                var returns = await _db.WarehouseStoreReturnRecords.Where(r => r.IssueRecordId == intId).ToListAsync(ct);
                AddAffected("حركة صرف / استعارة", 1);
                AddAffected("سجلات إرجاع مرتبطة", returns.Count);
                preview.Warnings.Add("سيتم إعادة احتساب الكميات المستعارة والمصروفة نهائياً والمتاحة تلقائياً على الصنف / الماتور.");
                if (execute)
                {
                    var itemId = issue.StoreItemId;
                    _db.WarehouseStoreReturnRecords.RemoveRange(returns);
                    _db.WarehouseStoreIssueRecords.Remove(issue);
                    await _db.SaveChangesAsync(ct);
                    await RecomputeStoreItemQuantitiesAsync(itemId, ct);
                    deleted = 1 + returns.Count;
                }
                return deleted;
            }

            case "wh_ret" when hasInt:
            {
                var ret = await _db.WarehouseStoreReturnRecords.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (ret == null) { Block("سجل الإرجاع غير موجود."); return 0; }
                AddAffected("حركة إرجاع", 1);
                preview.Warnings.Add("سيتم إعادة احتساب الكمية المرتجعة على سجل الاستعارة وأرصدة الصنف تلقائياً.");
                if (execute)
                {
                    var issueId = ret.IssueRecordId;
                    var itemId = ret.StoreItemId;
                    _db.WarehouseStoreReturnRecords.Remove(ret);
                    await _db.SaveChangesAsync(ct);
                    var parentIssue = await _db.WarehouseStoreIssueRecords.FirstOrDefaultAsync(i => i.Id == issueId, ct);
                    if (parentIssue != null)
                    {
                        var remainingReturned = await _db.WarehouseStoreReturnRecords.Where(r => r.IssueRecordId == issueId).SumAsync(r => r.ReturnedQuantity, ct);
                        parentIssue.ReturnedQuantity = remainingReturned;
                        parentIssue.Status = remainingReturned <= 0m ? "BORROWED"
                            : (remainingReturned >= parentIssue.QuantityIssued ? "RETURNED" : "PARTIALLY_RETURNED");
                        if (parentIssue.Status != "RETURNED") parentIssue.ActualReturnAt = null;
                        await _db.SaveChangesAsync(ct);
                    }
                    await RecomputeStoreItemQuantitiesAsync(itemId, ct);
                    deleted = 1;
                }
                return deleted;
            }

            case "wh_adj" when hasInt:
            {
                var adj = await _db.WarehouseStoreAdjustmentRecords.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (adj == null) { Block("سجل التسوية غير موجود."); return 0; }
                var item = await _db.WarehouseStoreItems.FirstOrDefaultAsync(i => i.Id == adj.StoreItemId, ct);
                if (item != null && item.TotalQuantity - adj.QuantityDelta < item.BorrowedQuantity + item.IssuedQuantity)
                {
                    Block("لا يمكن حذف هذه التسوية لأن عكس تأثيرها سيجعل إجمالي الكمية أقل من الكمية المستعارة والمصروفة حالياً.");
                    return 0;
                }
                AddAffected("حركة تسوية جردية", 1);
                if (item != null) preview.Warnings.Add($"سيتم عكس أثر التسوية ({adj.QuantityDelta:+#,##0.##;-#,##0.##;0}) على إجمالي كمية \"{item.ItemName}\".");
                if (execute)
                {
                    if (item != null) item.TotalQuantity = Math.Max(0m, item.TotalQuantity - adj.QuantityDelta);
                    _db.WarehouseStoreAdjustmentRecords.Remove(adj);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1;
                }
                return deleted;
            }

            case "wh_lend" when hasInt:
            {
                var lend = await _db.WarehouseEquipmentLendingRecords.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (lend == null) { Block("سجل إعارة المعدة غير موجود."); return 0; }
                AddAffected("سجل إعارة معدة", 1);
                if (execute)
                {
                    var eq = await _db.WarehouseEquipments.FirstOrDefaultAsync(e => e.ActiveLendingRecordId == intId, ct);
                    if (eq != null)
                    {
                        eq.ActiveLendingRecordId = null;
                        eq.CurrentHolderUserId = null;
                        eq.CurrentHolderName = null;
                        eq.LentAt = null;
                        eq.Status = "Available";
                    }
                    _db.WarehouseEquipmentLendingRecords.Remove(lend);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1;
                }
                return deleted;
            }

            case "prod_order" when hasInt:
            {
                var ord = await _db.ProductionOrders
                    .Include(o => o.Items)
                    .Include(o => o.FormulaVersions)
                    .Include(o => o.Transfers)
                    .FirstOrDefaultAsync(o => o.Id == intId, ct);
                if (ord == null) { Block("أمر الإنتاج غير موجود."); return 0; }
                var procCnt = await _db.ProductionProcesses.CountAsync(p => p.ProductionOrderId == intId, ct);
                var fpCnt = await _db.ProductionFinishedProducts.CountAsync(f => f.ProductionOrderId == intId, ct);
                var outCnt = await _db.ProductionOutputs.CountAsync(o => o.ProductionOrderId == intId, ct);
                var batCnt = await _db.ProductionBatches.CountAsync(b => b.ProductionOrderId == intId, ct);
                if (procCnt + fpCnt + outCnt + batCnt > 0)
                {
                    Block($"لا يمكن حذف أمر الإنتاج لارتباطه بعمليات لاحقة (عمليات إنتاج: {procCnt}، منتجات نهائية: {fpCnt}، مخرجات: {outCnt}، دفعات: {batCnt}). يرجى حذف العمليات التابعة أولاً.");
                    return 0;
                }
                AddAffected("أمر إنتاج", 1);
                AddAffected("بنود أمر الإنتاج", ord.Items.Count);
                AddAffected("إصدارات التركيبة", ord.FormulaVersions.Count);
                AddAffected("تحويلات المواد للأمر", ord.Transfers.Count);
                if (execute)
                {
                    _db.ProductionOrderTransfers.RemoveRange(ord.Transfers);
                    _db.ProductionOrderFormulaVersions.RemoveRange(ord.FormulaVersions);
                    _db.ProductionOrderItems.RemoveRange(ord.Items);
                    _db.ProductionOrders.Remove(ord);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + ord.Items.Count + ord.FormulaVersions.Count + ord.Transfers.Count;
                }
                return deleted;
            }

            case "prod_proc" when hasInt:
            {
                var proc = await _db.ProductionProcesses
                    .Include(p => p.Materials)
                    .Include(p => p.FinishedProducts)
                    .Include(p => p.WasteRecords)
                    .Include(p => p.Attachments)
                    .FirstOrDefaultAsync(p => p.Id == intId, ct);
                if (proc == null) { Block("عملية الإنتاج غير موجودة."); return 0; }
                var certifiedCount = proc.FinishedProducts.Count(f => f.LaboratoryCertificateId.HasValue);
                if (certifiedCount > 0)
                {
                    Block($"لا يمكن حذف عملية الإنتاج لأن {certifiedCount} منتج نهائي مرتبط بشهادة مطابقة معملية. يرجى حذف شهادة المطابقة أولاً.");
                    return 0;
                }
                AddAffected("عملية إنتاج", 1);
                AddAffected("المواد الخام المستهلكة بالعملية", proc.Materials.Count);
                AddAffected("المنتجات النهائية للعملية", proc.FinishedProducts.Count);
                AddAffected("سجلات الهالك", proc.WasteRecords.Count);
                AddAffected("مرفقات العملية", proc.Attachments.Count);
                if (execute)
                {
                    _db.ProductionAttachments.RemoveRange(proc.Attachments);
                    _db.ProductionWasteRecords.RemoveRange(proc.WasteRecords);
                    _db.ProductionFinishedProducts.RemoveRange(proc.FinishedProducts);
                    _db.ProductionProcessMaterials.RemoveRange(proc.Materials);
                    _db.ProductionProcesses.Remove(proc);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + proc.Attachments.Count + proc.WasteRecords.Count + proc.FinishedProducts.Count + proc.Materials.Count;
                }
                return deleted;
            }

            case "prod_fin" when hasInt:
            {
                var fp = await _db.ProductionFinishedProducts.FirstOrDefaultAsync(f => f.Id == intId, ct);
                if (fp == null) { Block("المنتج النهائي غير موجود."); return 0; }
                if (fp.LaboratoryCertificateId.HasValue)
                {
                    Block("لا يمكن حذف المنتج النهائي لارتباطه بشهادة مطابقة معملية. يرجى حذف شهادة المطابقة أولاً.");
                    return 0;
                }
                var wbCnt = await _db.WarehouseBatches.CountAsync(b => b.ProductionFinishedProductId == intId, ct);
                if (wbCnt > 0)
                {
                    Block($"لا يمكن حذف المنتج النهائي لارتباطه بعدد {wbCnt} دفعة مخزنية.");
                    return 0;
                }
                var atts = await _db.ProductionAttachments.Where(a => a.FinishedProductId == intId).ToListAsync(ct);
                AddAffected("سجل منتج نهائي", 1);
                AddAffected("مرفقات المنتج", atts.Count);
                if (execute)
                {
                    _db.ProductionAttachments.RemoveRange(atts);
                    _db.ProductionFinishedProducts.Remove(fp);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + atts.Count;
                }
                return deleted;
            }

            case "prod_out" when hasInt:
            {
                var o = await _db.ProductionOutputs.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (o == null) { Block("مخرج الإنتاج غير موجود."); return 0; }
                AddAffected("مخرج إنتاج", 1);
                if (execute) { _db.ProductionOutputs.Remove(o); await _db.SaveChangesAsync(ct); deleted = 1; }
                return deleted;
            }

            case "prod_daily" when hasInt:
            {
                var d = await _db.DailyProductionSubmissions.Include(x => x.Details).FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (d == null) { Block("تقرير الإنتاج اليومي غير موجود."); return 0; }
                AddAffected("تقرير إنتاج يومي", 1);
                AddAffected("تفاصيل الإنتاج", d.Details.Count);
                if (execute)
                {
                    _db.DailyProductionDetails.RemoveRange(d.Details);
                    _db.DailyProductionSubmissions.Remove(d);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + d.Details.Count;
                }
                return deleted;
            }

            case "trans" when hasInt:
            {
                var t = await _db.Transportations.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (t == null) { Block("عملية النقل غير موجودة."); return 0; }
                var invItems = await _db.InvoiceItems.CountAsync(i => i.TransportationId == intId, ct);
                var stgOps = await _db.StorageOperations.CountAsync(o => o.TransportationId == intId, ct);
                var stgMoves = await _db.StorageTransactionMovements.CountAsync(m => m.TransportationId == intId, ct);
                if (invItems + stgOps + stgMoves > 0)
                {
                    Block($"لا يمكن حذف عملية النقل لارتباطها بسجلات أخرى (بنود فواتير: {invItems}، أذونات مستودع: {stgOps}، تحركات مخزنية: {stgMoves}). يرجى حذف السجلات التابعة أولاً.");
                    return 0;
                }
                var labReports = await _db.LaboratoryRawMaterialReports.Where(r => r.SourceTransportationId == intId).ToListAsync(ct);
                var stgItemTxs = await _db.StorageItemTransactions.Where(r => r.SourceTransportationId == intId).ToListAsync(ct);
                var approvals = await _db.FormApprovalHistories.Where(h => h.FormType == "Transportation" && h.FormId == intId).ToListAsync(ct);
                AddAffected("عملية نقل وشحن", 1);
                AddAffected("سجلات اعتماد", approvals.Count);
                if (execute)
                {
                    foreach (var r in labReports) r.SourceTransportationId = null;
                    foreach (var s in stgItemTxs) s.SourceTransportationId = null;
                    _db.FormApprovalHistories.RemoveRange(approvals);
                    _db.Transportations.Remove(t);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + approvals.Count;
                }
                return deleted;
            }

            case "po" when hasInt:
            {
                var po = await _db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (po == null) { Block("أمر الشراء غير موجود."); return 0; }
                var invCnt = await _db.Invoices.CountAsync(x => x.PurchaseOrderId == intId, ct);
                var payCnt = await _db.FinancePayments.CountAsync(x => x.PurchaseOrderId == intId, ct);
                var ftxCnt = await CountTableFkAsync("FinanceTransactions", "PurchaseOrderId", intId, ct);
                var trCnt = await _db.Transportations.CountAsync(x => x.PurchaseOrderId == intId, ct);
                var stCnt = await _db.StorageTransactions.CountAsync(x => x.PurchaseOrderId == intId, ct);
                var lrCnt = await _db.LaboratoryRawMaterialReports.CountAsync(x => x.PurchaseOrderId == intId, ct);
                if (invCnt + payCnt + ftxCnt + trCnt + stCnt + lrCnt > 0)
                {
                    Block($"لا يمكن حذف أمر الشراء لارتباطه بسجلات تابعة (فواتير: {invCnt}، مدفوعات: {payCnt}، نقل: {trCnt}، مستودع: {stCnt}، معمل: {lrCnt}، مالية: {ftxCnt}). يرجى حذف السجلات التابعة أولاً.");
                    return 0;
                }
                AddAffected("أمر شراء", 1);
                if (execute) { _db.PurchaseOrders.Remove(po); await _db.SaveChangesAsync(ct); deleted = 1; }
                return deleted;
            }

            case "exp" when hasInt:
            {
                var row = await _db.Expenses.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (row == null) { Block("المصروف غير موجود."); return 0; }
                AddAffected("مصروف مالي", 1);
                if (execute) { _db.Expenses.Remove(row); await _db.SaveChangesAsync(ct); deleted = 1; }
                return deleted;
            }

            case "bank" when hasInt:
            {
                var row = await _db.BankTransactions.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (row == null) { Block("المعاملة البنكية غير موجودة."); return 0; }
                AddAffected("معاملة بنكية", 1);
                if (execute) { _db.BankTransactions.Remove(row); await _db.SaveChangesAsync(ct); deleted = 1; }
                return deleted;
            }

            case "pay" when hasInt:
            {
                var row = await _db.FinancePayments.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (row == null) { Block("الدفعة المالية غير موجودة."); return 0; }
                AddAffected("دفعة مالية", 1);
                if (execute) { _db.FinancePayments.Remove(row); await _db.SaveChangesAsync(ct); deleted = 1; }
                return deleted;
            }

            case "custody" when hasInt:
            {
                var row = await _db.CustodyTransactions.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (row == null) { Block("حركة العهدة غير موجودة."); return 0; }
                AddAffected("حركة عهدة", 1);
                if (execute) { _db.CustodyTransactions.Remove(row); await _db.SaveChangesAsync(ct); deleted = 1; }
                return deleted;
            }

            case "inv" when hasInt:
            {
                var inv = await _db.Invoices.Include(i => i.Items).FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (inv == null) { Block("الفاتورة غير موجودة."); return 0; }
                var supTxs = await _db.SupplierFinancialTransactions.Where(s => s.InvoiceId == intId).ToListAsync(ct);
                AddAffected("فاتورة", 1);
                AddAffected("بنود الفاتورة", inv.Items.Count);
                if (supTxs.Count > 0) preview.Warnings.Add($"سيتم فك ارتباط {supTxs.Count} حركة مالية للمورد بهذه الفاتورة.");
                if (execute)
                {
                    foreach (var s in supTxs) s.InvoiceId = null;
                    _db.InvoiceItems.RemoveRange(inv.Items);
                    _db.Invoices.Remove(inv);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + inv.Items.Count;
                }
                return deleted;
            }

            case "coord" when hasInt:
            {
                var task = await _db.CoordinationTasks.FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (task == null) { Block("مهمة التنسيق غير موجودة."); return 0; }
                var histories = await _db.CoordinationTaskHistories.Where(h => h.TaskId == intId).ToListAsync(ct);
                var notifs = await _db.CoordinationNotifications.Where(n => n.TaskId == intId).ToListAsync(ct);
                var msgs = await _db.ChatMessages.Where(m => m.CoordinationTaskId == intId).ToListAsync(ct);
                AddAffected("مهمة تنسيق", 1);
                AddAffected("سجل تغييرات المهمة", histories.Count);
                AddAffected("إشعارات مرتبطة", notifs.Count);
                if (execute)
                {
                    foreach (var m in msgs) m.CoordinationTaskId = null;
                    _db.CoordinationNotifications.RemoveRange(notifs);
                    _db.CoordinationTaskHistories.RemoveRange(histories);
                    _db.CoordinationTasks.Remove(task);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + histories.Count + notifs.Count;
                }
                return deleted;
            }

            case "att" when hasInt:
            {
                var sub = await _db.AttendanceSubmissions.Include(s => s.Records).Include(s => s.Attachments).FirstOrDefaultAsync(x => x.Id == intId, ct);
                if (sub == null) { Block("كشف الحضور غير موجود."); return 0; }
                var approvals = await _db.FormApprovalHistories.Where(h => h.FormType == "Attendance" && h.FormId == intId).ToListAsync(ct);
                AddAffected("كشف حضور وانصراف", 1);
                AddAffected("سجلات الموظفين بالكشف", sub.Records.Count);
                AddAffected("مرفقات الكشف", sub.Attachments.Count);
                AddAffected("سجلات اعتماد", approvals.Count);
                if (execute)
                {
                    _db.AttendanceAttachments.RemoveRange(sub.Attachments);
                    _db.AttendanceRecords.RemoveRange(sub.Records);
                    _db.FormApprovalHistories.RemoveRange(approvals);
                    _db.AttendanceSubmissions.Remove(sub);
                    await _db.SaveChangesAsync(ct);
                    deleted = 1 + sub.Records.Count + sub.Attachments.Count + approvals.Count;
                }
                return deleted;
            }

            case "mgmt":
            {
                var m = await _db.Management.FirstOrDefaultAsync(x => x.TransactionNumber == rawId, ct);
                if (m == null) { Block("سجل الإدارة غير موجود."); return 0; }
                AddAffected("سجل إدارة", 1);
                if (execute) { _db.Management.Remove(m); await _db.SaveChangesAsync(ct); deleted = 1; }
                return deleted;
            }

            default:
                Block("نوع العملية غير مدعوم للحذف.");
                return 0;
        }
    }

    private async Task RecomputeStoreItemQuantitiesAsync(int storeItemId, CancellationToken ct)
    {
        var item = await _db.WarehouseStoreItems.FirstOrDefaultAsync(i => i.Id == storeItemId, ct);
        if (item == null) return;

        var issues = await _db.WarehouseStoreIssueRecords.AsNoTracking()
            .Where(r => r.StoreItemId == storeItemId)
            .ToListAsync(ct);

        decimal borrowed = 0m;
        decimal permanent = 0m;
        foreach (var r in issues)
        {
            if (string.Equals(r.IssueType, "BORROW", StringComparison.OrdinalIgnoreCase))
                borrowed += Math.Max(0m, r.QuantityIssued - r.ReturnedQuantity);
            else
                permanent += Math.Max(0m, r.QuantityIssued);
        }

        item.BorrowedQuantity = decimal.Round(borrowed, 2, MidpointRounding.AwayFromZero);
        item.IssuedQuantity = decimal.Round(permanent, 2, MidpointRounding.AwayFromZero);
        await _db.SaveChangesAsync(ct);
    }

    // =========================================================================
    // ATTACHMENT COLLECTION & SAFE CLEANUP
    // =========================================================================

    private async Task<List<(string Path, string Folder)>> CollectAllAttachmentStoredPathsAsync(CancellationToken ct)
    {
        var entries = new List<(string Path, string Folder)>();
        void AddRange(IEnumerable<string?> paths, string folder)
        {
            foreach (var p in paths)
            {
                if (!string.IsNullOrWhiteSpace(p)) entries.Add((p.Trim(), folder));
            }
        }

        AddRange(await _db.LaboratoryFinalConformityCertificates.AsNoTracking().Select(c => c.AttachmentPath).ToListAsync(ct), "laboratory");
        AddRange(await _db.LaboratoryFinalConformityCertificates.AsNoTracking().Select(c => c.QuantityConfirmationPath).ToListAsync(ct), "laboratory");
        AddRange(await _db.LaboratoryInProcessReports.AsNoTracking().Select(r => r.AttachmentPath).ToListAsync(ct), "laboratory");
        AddRange(await _db.LaboratoryRawMaterialReports.AsNoTracking().Select(r => r.AttachmentPath).ToListAsync(ct), "laboratory");
        AddRange(await _db.LaboratoryRawMaterialReports.AsNoTracking().Select(r => r.QuantityConfirmationPath).ToListAsync(ct), "laboratory");

        AddRange(await _db.StorageOperations.AsNoTracking().Select(o => o.WeighbridgeAttachmentPath).ToListAsync(ct), "storage");
        AddRange(await _db.StorageOperations.AsNoTracking().Select(o => o.QocAttachmentPath).ToListAsync(ct), "storage");
        AddRange(await _db.StorageOperations.AsNoTracking().Select(o => o.DocumentAttachmentPath).ToListAsync(ct), "storage");
        AddRange(await _db.StorageTransactions.AsNoTracking().Select(t => t.WeighbridgeAttachmentPath).ToListAsync(ct), "storage");

        AddRange(await _db.ProductionOrders.AsNoTracking().Select(o => o.AttachmentPath).ToListAsync(ct), "production");
        AddRange(await _db.ProductionProcesses.AsNoTracking().Select(p => p.IncomingWeighbridgePath).ToListAsync(ct), "production");
        AddRange(await _db.ProductionFinishedProducts.AsNoTracking().Select(f => f.WeighbridgeAttachmentPath).ToListAsync(ct), "production");
        AddRange(await _db.ProductionOutputs.AsNoTracking().Select(o => o.AttachmentPath).ToListAsync(ct), "production");
        AddRange(await _db.ProductionAttachments.AsNoTracking().Select(a => a.FilePath).ToListAsync(ct), "production");

        AddRange(await _db.Transportations.AsNoTracking().Select(t => t.InvoiceAttachmentPath).ToListAsync(ct), "transportation");
        AddRange(await _db.Transportations.AsNoTracking().Select(t => t.WeighbridgeAttachmentPath).ToListAsync(ct), "transportation");
        AddRange(await _db.Transportations.AsNoTracking().Select(t => t.DailySupplyAttachmentPath).ToListAsync(ct), "transportation");
        AddRange(await _db.Transportations.AsNoTracking().Select(t => t.BillOfLadingAttachmentPath).ToListAsync(ct), "transportation");

        AddRange(await _db.AttendanceAttachments.AsNoTracking().Select(a => a.FilePath).ToListAsync(ct), "attendance");
        AddRange(await _db.ChatAttachments.AsNoTracking().Select(a => a.FilePath).ToListAsync(ct), "chat");

        return entries;
    }

    private async Task<List<(string Path, string Folder)>> CollectEntityAttachmentPathsAsync(string prefix, string rawId, CancellationToken ct)
    {
        var list = new List<(string Path, string Folder)>();
        void Add(string? p, string folder) { if (!string.IsNullOrWhiteSpace(p)) list.Add((p.Trim(), folder)); }
        if (!int.TryParse(rawId, out var id)) return list;

        switch (prefix)
        {
            case "lab_cert":
                var c = await _db.LaboratoryFinalConformityCertificates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (c != null) { Add(c.AttachmentPath, "laboratory"); Add(c.QuantityConfirmationPath, "laboratory"); }
                break;
            case "lab_inproc":
                var ip = await _db.LaboratoryInProcessReports.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (ip != null) Add(ip.AttachmentPath, "laboratory");
                break;
            case "lab_raw":
                var lr = await _db.LaboratoryRawMaterialReports.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (lr != null) { Add(lr.AttachmentPath, "laboratory"); Add(lr.QuantityConfirmationPath, "laboratory"); }
                break;
            case "stg_op":
                var op = await _db.StorageOperations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (op != null) { Add(op.WeighbridgeAttachmentPath, "storage"); Add(op.QocAttachmentPath, "storage"); Add(op.DocumentAttachmentPath, "storage"); }
                break;
            case "stg_tx":
                var tx = await _db.StorageTransactions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (tx != null) Add(tx.WeighbridgeAttachmentPath, "storage");
                break;
            case "prod_order":
                var po = await _db.ProductionOrders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (po != null) Add(po.AttachmentPath, "production");
                break;
            case "prod_proc":
                var pp = await _db.ProductionProcesses.AsNoTracking().Include(p => p.Attachments).Include(p => p.FinishedProducts).FirstOrDefaultAsync(x => x.Id == id, ct);
                if (pp != null)
                {
                    Add(pp.IncomingWeighbridgePath, "production");
                    foreach (var a in pp.Attachments) Add(a.FilePath, "production");
                    foreach (var fp in pp.FinishedProducts) Add(fp.WeighbridgeAttachmentPath, "production");
                }
                break;
            case "prod_fin":
                var pf = await _db.ProductionFinishedProducts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (pf != null) Add(pf.WeighbridgeAttachmentPath, "production");
                foreach (var a in await _db.ProductionAttachments.AsNoTracking().Where(x => x.FinishedProductId == id).ToListAsync(ct))
                    Add(a.FilePath, "production");
                break;
            case "prod_out":
                var pout = await _db.ProductionOutputs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (pout != null) Add(pout.AttachmentPath, "production");
                break;
            case "trans":
                var tr = await _db.Transportations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (tr != null)
                {
                    Add(tr.InvoiceAttachmentPath, "transportation");
                    Add(tr.WeighbridgeAttachmentPath, "transportation");
                    Add(tr.DailySupplyAttachmentPath, "transportation");
                    Add(tr.BillOfLadingAttachmentPath, "transportation");
                }
                break;
            case "att":
                foreach (var a in await _db.AttendanceAttachments.AsNoTracking().Where(x => x.AttendanceSubmissionId == id).ToListAsync(ct))
                    Add(a.FilePath, "attendance");
                break;
        }
        return list;
    }

    private (int Deleted, int Missing) DeletePhysicalFilesIfUnreferenced(
        List<(string Path, string Folder)> candidates,
        string[] exclude,
        bool skipDbCheck)
    {
        if (candidates.Count == 0) return (0, 0);

        HashSet<string>? stillReferenced = null;
        if (!skipDbCheck)
        {
            var remaining = CollectAllAttachmentStoredPathsAsync(CancellationToken.None).GetAwaiter().GetResult();
            stillReferenced = remaining.Select(x => Path.GetFileName(x.Path)).Where(n => !string.IsNullOrEmpty(n)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        int deleted = 0, missing = 0;
        var seenDisk = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (storedPath, folder) in candidates)
        {
            var fn = Path.GetFileName(storedPath);
            if (stillReferenced != null && !string.IsNullOrEmpty(fn) && stillReferenced.Contains(fn))
                continue;

            var disk = ResolveSafeUploadDiskPath(storedPath, folder);
            if (disk == null)
            {
                missing++;
                continue;
            }
            if (!seenDisk.Add(disk)) continue;

            try
            {
                if (File.Exists(disk))
                {
                    File.Delete(disk);
                    deleted++;
                }
                else
                {
                    missing++;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[IT DATA MGMT] Could not delete attachment file {DiskPath}.", disk);
            }
        }
        return (deleted, missing);
    }

    private string? ResolveSafeUploadDiskPath(string? storedPath, string defaultSubfolder)
    {
        if (string.IsNullOrWhiteSpace(storedPath)) return null;
        var trimmed = storedPath.Trim();
        var fileName = Path.GetFileName(trimmed);
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Contains("..")) return null;

        var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        var contentRoot = _env.ContentRootPath ?? Directory.GetCurrentDirectory();
        var currentDir = Directory.GetCurrentDirectory();

        var roots = new[] { webRoot, contentRoot, currentDir, Path.Combine(contentRoot, "wwwroot"), Path.Combine(currentDir, "wwwroot") }
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var relPath = trimmed.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        if (!string.IsNullOrWhiteSpace(relPath) && !Path.IsPathRooted(relPath) && !relPath.Contains(".."))
        {
            foreach (var r in roots)
            {
                var uploadsRoot = Path.GetFullPath(Path.Combine(r, "uploads"));
                var candidate = Path.GetFullPath(Path.Combine(r, relPath));
                if (candidate.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                    return candidate;
            }
        }

        if (!string.IsNullOrWhiteSpace(defaultSubfolder))
        {
            var subs = defaultSubfolder == "production"
                ? new[] { Path.Combine("uploads", "production", "weighbridges"), Path.Combine("uploads", "production") }
                : new[] { Path.Combine("uploads", defaultSubfolder) };
            foreach (var r in roots)
            {
                var uploadsRoot = Path.GetFullPath(Path.Combine(r, "uploads"));
                foreach (var sub in subs)
                {
                    var candidate = Path.GetFullPath(Path.Combine(r, sub, fileName));
                    if (candidate.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                        return candidate;
                }
            }
        }
        return null;
    }

    // =========================================================================
    // SQL HELPERS & LOCKING
    // =========================================================================

    private async Task<Dictionary<string, long>> GetOperationalTableCountsAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var conn = _db.Database.GetDbConnection();
        var shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync(ct);
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT t.name, SUM(p.rows) AS RowCnt
FROM sys.tables t
JOIN sys.partitions p ON t.object_id = p.object_id AND p.index_id IN (0,1)
GROUP BY t.name;";
            using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                result[r.GetString(0)] = Convert.ToInt64(r.GetValue(1));
            }
        }
        finally
        {
            if (shouldClose && conn.State == ConnectionState.Open)
                await conn.CloseAsync();
        }
        return result;
    }

    private static async Task<bool> TryAcquireAppLockAsync(System.Data.Common.DbConnection conn, CancellationToken ct)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
DECLARE @res INT;
EXEC @res = sp_getapplock @Resource = @lockName, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 3000;
SELECT @res;";
        cmd.Parameters.Add(new SqlParameter("@lockName", AppLockResource));
        var res = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        return res >= 0;
    }

    private static async Task ReleaseAppLockAsync(System.Data.Common.DbConnection conn)
    {
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "EXEC sp_releaseapplock @Resource = @lockName, @LockOwner = 'Session';";
            cmd.Parameters.Add(new SqlParameter("@lockName", AppLockResource));
            await cmd.ExecuteNonQueryAsync(CancellationToken.None);
        }
        catch { }
    }

    private static async Task ExecNonQueryAsync(System.Data.Common.DbConnection conn, System.Data.Common.DbTransaction tx, string sql, CancellationToken ct)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandTimeout = 120;
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static string QuoteSqlIdent(string name) => $"[dbo].[{name.Replace("]", "]]")}]";

    private async Task<int> CountTableFkAsync(string tableName, string colName, int fkId, CancellationToken ct)
    {
        var conn = _db.Database.GetDbConnection();
        var shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync(ct);
        try
        {
            using var existsCmd = conn.CreateCommand();
            existsCmd.Transaction = _db.Database.CurrentTransaction?.GetDbTransaction();
            existsCmd.CommandText = "SELECT CASE WHEN OBJECT_ID(@obj, 'U') IS NOT NULL THEN 1 ELSE 0 END;";
            existsCmd.Parameters.Add(new SqlParameter("@obj", $"dbo.{tableName}"));
            if (Convert.ToInt32(await existsCmd.ExecuteScalarAsync(ct)) != 1) return 0;

            using var cmd = conn.CreateCommand();
            cmd.Transaction = _db.Database.CurrentTransaction?.GetDbTransaction();
            cmd.CommandText = $"SELECT COUNT(1) FROM {QuoteSqlIdent(tableName)} WHERE [{colName.Replace("]", "]]")}] = @id;";
            cmd.Parameters.Add(new SqlParameter("@id", fkId));
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        finally
        {
            if (shouldClose && conn.State == ConnectionState.Open)
                await conn.CloseAsync();
        }
    }

    private static bool TryParseKey(string key, out string prefix, out string rawId)
    {
        prefix = string.Empty;
        rawId = string.Empty;
        if (string.IsNullOrWhiteSpace(key)) return false;
        var decoded = Uri.UnescapeDataString(key.Trim());
        var idx = decoded.IndexOf(':');
        if (idx <= 0 || idx >= decoded.Length - 1) return false;
        prefix = decoded[..idx].Trim().ToLowerInvariant();
        rawId = decoded[(idx + 1)..].Trim();
        return !string.IsNullOrEmpty(prefix) && !string.IsNullOrEmpty(rawId);
    }
}
