using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Services;

/// <summary>
/// Centralized Read-Only Global Transaction History & Transaction-Scoped Attachment Service
/// for Admin / IT Department. Uses real database relationships only, never modifies records,
/// never copies files, and never exposes physical disk paths.
/// </summary>
public class ItTransactionHistoryService : IItTransactionHistoryService
{
    private readonly FaceStoneDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ItTransactionHistoryService> _logger;

    private static readonly Dictionary<string, string> DeptAr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["QOC"] = "ضبط الجودة (QOC)",
        ["Laboratory"] = "المعمل ومراقبة الجودة",
        ["Warehouse"] = "المستودعات والمخازن",
        ["Production"] = "الإنتاج والتشغيل",
        ["Transportation"] = "النقل واللوجستيات",
        ["Finance"] = "المالية والمحاسبة",
        ["Coordination"] = "التنسيق والمتابعة",
        ["Attendance"] = "الحضور والانصراف",
        ["Management"] = "الإدارة العامة"
    };

    private static readonly Dictionary<string, string> TypeAr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["QOC_SHIPMENT"] = "فحص شحنة واردة (QOC)",
        ["LAB_FINAL_CERT"] = "اختبار وشهادة منتج نهائي",
        ["LAB_IN_PROCESS"] = "فحص أثناء التشغيل (المعمل)",
        ["LAB_RAW_LEGACY"] = "تقرير خامة سابق (تاريخي)",
        ["WH_IMPORT"] = "إذن وارد مستودع",
        ["WH_EXPORT"] = "إذن صرف مستودع",
        ["WH_TRANSFER"] = "إذن تحويل مستودع",
        ["WH_LEGACY_TX"] = "حركة مستودع (تاريخية)",
        ["WH_STORE_ISSUE"] = "صرف مخزن عهد/مهمات",
        ["WH_STORE_RETURN"] = "إرجاع لمخزن عهد/مهمات",
        ["WH_STORE_ADJUST"] = "تسوية مخزن عهد/مهمات",
        ["WH_EQUIP_LEND"] = "إعارة معدة",
        ["PROD_ORDER"] = "أمر إنتاج",
        ["PROD_PROCESS"] = "عملية إنتاج",
        ["PROD_FINISHED"] = "منتج نهائي مُصنّع",
        ["PROD_OUTPUT"] = "تقرير مخرجات إنتاج",
        ["PROD_DAILY"] = "تقرير إنتاج يومي",
        ["TRANSPORTATION"] = "عملية نقل وشحن",
        ["PURCHASE_ORDER"] = "أمر شراء",
        ["EXPENSE"] = "مصروف مالي",
        ["BANK_TX"] = "حركة بنكية",
        ["FIN_PAYMENT"] = "دفعة مالية",
        ["CUSTODY_TX"] = "حركة عهدة مالية",
        ["INVOICE"] = "فاتورة",
        ["COORD_TASK"] = "مهمة تنسيق ومتابعة",
        ["ATTENDANCE"] = "كشف حضور وانصراف",
        ["MGMT_RECORD"] = "سجل إداري"
    };

    public ItTransactionHistoryService(
        FaceStoneDbContext db,
        IWebHostEnvironment env,
        ILogger<ItTransactionHistoryService> logger)
    {
        _db = db;
        _env = env;
        _logger = logger;
    }

    // =========================================================================
    // 1. GLOBAL TRANSACTION LIST (SERVER-SIDE FILTERING + PAGINATION)
    // =========================================================================

    public async Task<ItTransactionListResponseDto> GetTransactionsAsync(
        ItTransactionFilterDto filter,
        CancellationToken ct = default)
    {
        var all = await CollectAllTransactionSummariesAsync(ct);

        var overallTotal = all.Count;
        var withAtt = all.Count(x => x.AttachmentsCount > 0);
        var withoutAtt = overallTotal - withAtt;

        var deptOptions = all
            .GroupBy(x => x.Department)
            .Select(g => new ItTransactionFilterOptionDto
            {
                Value = g.Key,
                LabelAr = g.First().DepartmentAr,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.LabelAr)
            .ToList();

        var typeOptions = all
            .GroupBy(x => x.TransactionType)
            .Select(g => new ItTransactionFilterOptionDto
            {
                Value = g.Key,
                LabelAr = g.First().TransactionTypeAr,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.LabelAr)
            .ToList();

        var statusOptions = all
            .Where(x => !string.IsNullOrWhiteSpace(x.Status))
            .GroupBy(x => x.Status, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ItTransactionFilterOptionDto
            {
                Value = g.First().Status,
                LabelAr = g.First().StatusAr,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ToList();

        var employees = all
            .Where(x => !string.IsNullOrWhiteSpace(x.Employee) && x.Employee != "—")
            .Select(x => x.Employee.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();

        IEnumerable<ItTransactionSummaryDto> query = all;

        if (!IsAll(filter.Department))
        {
            var v = filter.Department!.Trim();
            query = query.Where(x => x.Department.Equals(v, StringComparison.OrdinalIgnoreCase));
        }

        if (!IsAll(filter.Employee))
        {
            var v = filter.Employee!.Trim();
            query = query.Where(x => !string.IsNullOrEmpty(x.Employee) && x.Employee.Contains(v, StringComparison.OrdinalIgnoreCase));
        }

        if (!IsAll(filter.TransactionType))
        {
            var v = filter.TransactionType!.Trim();
            query = query.Where(x => x.TransactionType.Equals(v, StringComparison.OrdinalIgnoreCase));
        }

        if (!IsAll(filter.Status))
        {
            var v = filter.Status!.Trim();
            query = query.Where(x => x.Status.Equals(v, StringComparison.OrdinalIgnoreCase) ||
                                     x.StatusAr.Equals(v, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.Date;
            query = query.Where(x => x.CreatedAt.Date >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var toExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.CreatedAt < toExclusive);
        }

        if (!string.IsNullOrWhiteSpace(filter.ReferenceNumber))
        {
            var v = filter.ReferenceNumber.Trim();
            query = query.Where(x => ContainsCI(x.ReferenceNumber, v) || ContainsCI(x.TransactionId, v));
        }

        if (!string.IsNullOrWhiteSpace(filter.ShipmentNumber))
        {
            var v = filter.ShipmentNumber.Trim();
            query = query.Where(x => ContainsCI(x.ShipmentNumber, v));
        }

        if (!string.IsNullOrWhiteSpace(filter.BatchNumber))
        {
            var v = filter.BatchNumber.Trim();
            query = query.Where(x => ContainsCI(x.BatchNumber, v));
        }

        if (!string.IsNullOrWhiteSpace(filter.Material))
        {
            var v = filter.Material.Trim();
            query = query.Where(x => ContainsCI(x.MaterialOrProduct, v));
        }

        if (!IsAll(filter.HasAttachments))
        {
            var v = filter.HasAttachments!.Trim().ToUpperInvariant();
            if (v == "YES" || v == "TRUE" || v == "1")
                query = query.Where(x => x.AttachmentsCount > 0);
            else if (v == "NO" || v == "FALSE" || v == "0")
                query = query.Where(x => x.AttachmentsCount == 0);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            query = query.Where(x =>
                ContainsCI(x.TransactionId, s) ||
                ContainsCI(x.ReferenceNumber, s) ||
                ContainsCI(x.ShipmentNumber, s) ||
                ContainsCI(x.BatchNumber, s) ||
                ContainsCI(x.Employee, s) ||
                ContainsCI(x.MaterialOrProduct, s) ||
                ContainsCI(x.TransactionTypeAr, s) ||
                ContainsCI(x.DepartmentAr, s) ||
                ContainsCI(x.StatusAr, s));
        }

        var filtered = query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Key)
            .ToList();

        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 25 : filter.PageSize, 1, 100);
        var totalCount = filtered.Count;
        var totalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize);
        var page = Math.Clamp(filter.Page <= 0 ? 1 : filter.Page, 1, totalPages);

        var items = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new ItTransactionListResponseDto
        {
            TotalCount = totalCount,
            OverallTotalCount = overallTotal,
            WithAttachmentsCount = withAtt,
            WithoutAttachmentsCount = withoutAtt,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            AvailableDepartments = deptOptions,
            AvailableTransactionTypes = typeOptions,
            AvailableStatuses = statusOptions,
            AvailableEmployees = employees,
            Items = items
        };
    }

    // =========================================================================
    // 2. SINGLE TRANSACTION DETAIL + RELATED RECORDS + SCOPED ATTACHMENTS
    // =========================================================================

    public async Task<ItTransactionDetailDto?> GetTransactionDetailAsync(string key, CancellationToken ct = default)
    {
        if (!TryParseTxKey(key, out var kind, out var idStr))
            return null;

        var users = await _db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        string UserName(Guid? uid, params string?[] fallbacks)
        {
            foreach (var f in fallbacks)
                if (!string.IsNullOrWhiteSpace(f)) return f.Trim();
            if (uid.HasValue && users.TryGetValue(uid.Value, out var n) && !string.IsNullOrWhiteSpace(n)) return n;
            return "—";
        }

        switch (kind)
        {
            case "qoc_shp":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var s = await _db.QocShipments.AsNoTracking()
                    .Include(x => x.Batches).ThenInclude(b => b.TestResults)
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (s == null) return null;

                var linkedOps = await _db.StorageOperations.AsNoTracking()
                    .Where(o => o.QocShipmentId == s.Id)
                    .ToListAsync(ct);

                var batches = s.Batches.OrderBy(b => b.Id).ToList();
                var batchLabel = FormatBatchList(batches.Select(b => b.BatchNumber));
                var dto = CreateDetail(
                    key, s.ShipmentReference ?? s.ShipmentNumber, "QOC_SHIPMENT", "QOC",
                    UserName(s.CreatedByUserId, s.CreatedBy, s.CompletedBy),
                    s.ShipmentReference ?? s.ShipmentNumber,
                    s.SupplierShipmentSequence, batchLabel, s.MaterialName,
                    null, null, s.InspectionStatus, s.CreatedAt, s.CompletedAt, s.Notes, "/qoc");

                AddField(dto, "الرقم المرجعي للشحنة (QOC)", s.ShipmentReference ?? s.ShipmentNumber, true);
                AddField(dto, "تسلسل شحنة المورد", s.SupplierShipmentSequence, true);
                AddField(dto, "المورد", $"{s.SupplierName} ({s.SupplierCode})");
                AddField(dto, "نوع المادة", s.MaterialName);
                AddField(dto, "تصنيف المادة", TranslateMaterialType(s.MaterialClassification));
                AddField(dto, "تاريخ تسجيل الشحنة", FormatDt(s.RegistrationDate));
                AddField(dto, "حالة الفحص", TranslateStatus(s.InspectionStatus));
                AddField(dto, "حالة الاستيراد للمستودع", TranslateStatus(s.WarehouseImportStatus));
                AddField(dto, "إجمالي الدفعات", s.TotalBatchesCount.ToString());
                AddField(dto, "الدفعات المقبولة", s.AcceptedBatchesCount.ToString());
                AddField(dto, "الدفعات المرفوضة", s.RejectedBatchesCount.ToString());
                AddField(dto, "الدفعات المعلقة", s.PendingBatchesCount.ToString());
                AddField(dto, "تم إنهاء الفحص بواسطة", s.CompletedBy);
                AddField(dto, "تاريخ إنهاء الفحص", s.CompletedAt.HasValue ? FormatDt(s.CompletedAt.Value) : null);

                for (int i = 0; i < batches.Count; i++)
                {
                    var b = batches[i];
                    var tests = string.Join(" | ", b.TestResults.OrderBy(t => t.TestType).Select(t => $"{t.TestNameAr}: {TranslateStatus(t.Result)}"));
                    dto.RelatedRecords.Add(new ItRelatedRecordDto
                    {
                        GroupTitle = "دفعات الشحنة ونتائج الاختبارات",
                        PrimaryLabel = batches.Count > 1 ? $"{b.BatchNumber} (دفعة #{i + 1})" : b.BatchNumber,
                        SecondaryLabel = tests,
                        Status = TranslateStatus(b.InspectionStatus),
                        Quantity = b.IsImportedToWarehouse ? "مستوردة للمستودع" : "غير مستوردة"
                    });
                }

                var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var op in linkedOps)
                {
                    dto.RelatedRecords.Add(new ItRelatedRecordDto
                    {
                        GroupTitle = "أذونات استيراد المستودع المرتبطة",
                        PrimaryLabel = $"إذن وارد #{op.TransactionNumber}",
                        SecondaryLabel = op.StorageLocationName,
                        Status = TranslateStatus(op.ApprovalStatus),
                        TransactionKey = $"stg_op:{op.Id}"
                    });

                    // Include only QOC report attachments explicitly linked to this shipment
                    TryAddAtt(dto.Attachments, seenPaths, "stg_op", op.Id.ToString(), "qoc",
                        "QOC", $"تقرير QOC (مرتبط بإذن وارد #{op.TransactionNumber})",
                        op.QocAttachmentPath, op.QocFileName, op.QocFileType, op.QocFileSize,
                        UserName(op.CreatedByUserId, op.CreatedBy, op.ResponsibleEmployee), op.CreatedAt, "storage");
                }

                FinalizeAttachments(dto);
                return dto;
            }

            case "lab_cert":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var c = await _db.LaboratoryFinalConformityCertificates.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (c == null) return null;

                var dto = CreateDetail(
                    key, c.CertificateNumber, "LAB_FINAL_CERT", "Laboratory",
                    UserName(c.ResponsibleUserId, c.CreatedBy, c.ResponsibleEmployee, c.LabManagerName),
                    c.CertificateNumber, c.ManufactureNumber ?? c.ProductionOrderNumber, c.ProductionBatchNumber,
                    c.FinalProductName, c.ActualFinalProductQuantity, c.QuantityUnit,
                    c.OverallStatus, c.CreatedAt, c.ReviewedAt ?? c.PhysicalApprovedAt ?? c.ChemicalApprovedAt, c.Observations, "/laboratory");

                AddField(dto, "رقم الشهادة", c.CertificateNumber, true);
                AddField(dto, "المرجع الإنتاجي", c.ProductionReferenceNumber > 0 ? c.ProductionReferenceNumber.ToString() : null, true);
                AddField(dto, "رقم أمر الإنتاج", c.ProductionOrderNumber, true);
                AddField(dto, "رقم عملية الإنتاج", c.ProductionProcessNumber, true);
                AddField(dto, "رقم التصنيع", c.ManufactureNumber, true);
                AddField(dto, "رقم التشغيلة / الدفعة", c.ProductionBatchNumber, true);
                AddField(dto, "المنتج النهائي", c.FinalProductName);
                AddField(dto, "الكمية الفعلية", $"{c.ActualFinalProductQuantity:N3} {c.QuantityUnit}");
                AddField(dto, "الكمية المستهدفة", c.TargetQuantity > 0 ? $"{c.TargetQuantity:N3} {c.QuantityUnit}" : null);
                AddField(dto, "قرار المطابقة", TranslateStatus(c.ConformityDecision));
                AddField(dto, "اعتماد المعمل الفيزيائي", $"{TranslateStatus(c.PhysicalApprovalStatus)}{(string.IsNullOrWhiteSpace(c.PhysicalApprovedBy) ? "" : " — " + c.PhysicalApprovedBy)}");
                AddField(dto, "اعتماد المعمل الكيميائي", $"{TranslateStatus(c.ChemicalApprovalStatus)}{(string.IsNullOrWhiteSpace(c.ChemicalApprovedBy) ? "" : " — " + c.ChemicalApprovedBy)}");
                AddField(dto, "مدير المعمل", c.LabManagerName);
                AddField(dto, "الإجراء التصحيحي", c.CorrectiveAction);

                if (c.ProductionOrderId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"أمر إنتاج {c.ProductionOrderNumber ?? ("#" + c.ProductionOrderId)}", TransactionKey = $"prod_order:{c.ProductionOrderId}" });
                if (c.ProductionProcessId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"عملية إنتاج {c.ProductionProcessNumber ?? ("#" + c.ProductionProcessId)}", TransactionKey = $"prod_proc:{c.ProductionProcessId}" });
                if (c.ProductionFinishedProductId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"منتج نهائي {c.ManufactureNumber ?? ("#" + c.ProductionFinishedProductId)}", TransactionKey = $"prod_fin:{c.ProductionFinishedProductId}" });

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var uploader = UserName(c.ResponsibleUserId, c.CreatedBy, c.ResponsibleEmployee);
                TryAddAtt(dto.Attachments, seen, "lab_cert", c.Id.ToString(), "main",
                    "Laboratory", "مرفق شهادة المطابقة النهائية",
                    c.AttachmentPath, c.AttachmentFileName, c.AttachmentFileType, c.AttachmentFileSize,
                    uploader, c.CreatedAt, "laboratory");
                TryAddAtt(dto.Attachments, seen, "lab_cert", c.Id.ToString(), "qty",
                    "Laboratory", "مرفق تأكيد الكمية",
                    c.QuantityConfirmationPath, c.QuantityConfirmationFileName, c.QuantityConfirmationFileType, c.QuantityConfirmationFileSize,
                    uploader, c.CreatedAt, "laboratory");

                FinalizeAttachments(dto);
                return dto;
            }

            case "lab_inproc":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.LaboratoryInProcessReports.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (r == null) return null;

                var dto = CreateDetail(
                    key, r.SampleCode ?? $"LAB-IP-{r.Id:D4}", "LAB_IN_PROCESS", "Laboratory",
                    UserName(r.ResponsibleUserId, r.CreatedBy, r.ResponsibleEmployee),
                    r.SampleCode ?? r.ProductionReferenceNumber.ToString(), null, r.ProductionBatchNumber,
                    r.ProductName, null, null, r.InspectionDecision, r.CreatedAt, r.TestDateTime, r.Notes, "/laboratory");

                AddField(dto, "المرجع الإنتاجي", r.ProductionReferenceNumber > 0 ? r.ProductionReferenceNumber.ToString() : null, true);
                AddField(dto, "كود العينة", r.SampleCode, true);
                AddField(dto, "المنتج", r.ProductName);
                AddField(dto, "مرحلة الإنتاج", r.ProductionStage);
                AddField(dto, "رقم التشغيلة / الدفعة", r.ProductionBatchNumber, true);
                AddField(dto, "قرار الفحص", TranslateStatus(r.InspectionDecision));
                AddField(dto, "معيار المواصفة", r.SpecificationCriteria);
                AddField(dto, "تاريخ الاختبار", FormatDt(r.TestDateTime));

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                TryAddAtt(dto.Attachments, seen, "lab_inproc", r.Id.ToString(), "main",
                    "Laboratory", "مرفق فحص أثناء التشغيل",
                    r.AttachmentPath, r.AttachmentFileName, r.AttachmentFileType, r.AttachmentFileSize,
                    UserName(r.ResponsibleUserId, r.CreatedBy, r.ResponsibleEmployee), r.CreatedAt, "laboratory");

                FinalizeAttachments(dto);
                return dto;
            }

            case "lab_raw":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.LaboratoryRawMaterialReports.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (r == null) return null;

                var refNo = r.SampleCode ?? (r.ProductionReferenceNumber > 0 ? r.ProductionReferenceNumber.ToString() : $"#{r.Id}");
                var dto = CreateDetail(
                    key, $"LAB-RAW-{r.Id:D4}", "LAB_RAW_LEGACY", "Laboratory",
                    UserName(r.ResponsibleUserId, r.CreatedBy, r.ResponsibleEmployee, r.LabManagerName),
                    refNo, r.PONumber, r.BatchNumber,
                    !string.IsNullOrWhiteSpace(r.SampleName) ? r.SampleName : r.RawMaterialDescription,
                    r.ReceivedQuantity > 0 ? r.ReceivedQuantity : null, r.Unit,
                    r.ComplyStatus, r.CreatedAt, r.ReportIssueDate, r.SampleDescription, "/laboratory");

                AddField(dto, "نوع السجل", "تقرير فحص خامة تاريخي (قبل نقل الفحص إلى قسم ضبط الجودة QOC)");
                AddField(dto, "كود العينة", r.SampleCode, true);
                AddField(dto, "المرجع الإنتاجي", r.ProductionReferenceNumber > 0 ? r.ProductionReferenceNumber.ToString() : null, true);
                AddField(dto, "رقم أمر الشراء", r.PONumber, true);
                AddField(dto, "المورد", r.SupplierName);
                AddField(dto, "رقم الدفعة", r.BatchNumber, true);
                AddField(dto, "الكمية المستلمة", r.ReceivedQuantity > 0 ? $"{r.ReceivedQuantity:N3} {r.Unit}" : null);
                AddField(dto, "الكمية المقبولة", r.AcceptedQuantity > 0 ? $"{r.AcceptedQuantity:N3} {r.Unit}" : null);
                AddField(dto, "الكمية المرفوضة", r.RejectedQuantity > 0 ? $"{r.RejectedQuantity:N3} {r.Unit}" : null);
                AddField(dto, "القسم المعملي", r.LaboratorySection);
                AddField(dto, "حالة المطابقة", TranslateStatus(r.ComplyStatus));
                AddField(dto, "مدير المعمل", r.LabManagerName);

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var uploader = UserName(r.ResponsibleUserId, r.CreatedBy, r.ResponsibleEmployee);
                TryAddAtt(dto.Attachments, seen, "lab_raw", r.Id.ToString(), "main",
                    "Laboratory", "مرفق تقرير فحص خامة (تاريخي)",
                    r.AttachmentPath, r.AttachmentFileName, r.AttachmentFileType, r.AttachmentFileSize,
                    uploader, r.CreatedAt, "laboratory");
                TryAddAtt(dto.Attachments, seen, "lab_raw", r.Id.ToString(), "qty",
                    "Laboratory", "مرفق تأكيد الكمية (تاريخي)",
                    r.QuantityConfirmationPath, r.QuantityConfirmationFileName, r.QuantityConfirmationFileType, r.QuantityConfirmationFileSize,
                    uploader, r.CreatedAt, "laboratory");

                FinalizeAttachments(dto);
                return dto;
            }

            case "stg_op":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var op = await _db.StorageOperations.AsNoTracking()
                    .Include(x => x.Items)
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (op == null) return null;

                var batches = await _db.WarehouseBatches.AsNoTracking()
                    .Where(b => b.StorageOperationId == op.Id)
                    .OrderBy(b => b.Id)
                    .ToListAsync(ct);

                var opType = (op.OperationType ?? "IMPORT").ToUpperInvariant() switch
                {
                    "EXPORT" => "WH_EXPORT",
                    "TRANSFER" => "WH_TRANSFER",
                    _ => "WH_IMPORT"
                };
                var route = opType switch
                {
                    "WH_EXPORT" => "/storage/export",
                    "WH_TRANSFER" => "/storage/transfer",
                    _ => "/storage/import"
                };
                var totalQty = op.Items.Sum(i => i.Quantity);
                if (totalQty <= 0 && op.InternalNetWeight.HasValue) totalQty = op.InternalNetWeight.Value;
                var matNames = string.Join("، ", op.Items.Select(i => i.MaterialName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());
                var batchNumbers = FormatBatchList(batches.Select(b => b.BatchNumber));
                var refNum = op.QocShipmentReference ?? op.QocShipmentNumber ?? op.SampleCode ?? op.ManufactureNumber;
                var shipNum = op.SupplierShipmentSequence ?? op.QocShipmentReference;

                var dto = CreateDetail(
                    key, $"WH-{op.OperationType?.ToUpperInvariant()}-{op.TransactionNumber:D4}", opType, "Warehouse",
                    UserName(op.CreatedByUserId, op.CreatedBy, op.ResponsibleEmployee),
                    refNum, shipNum, batchNumbers, matNames,
                    totalQty > 0 ? totalQty : null, "كجم",
                    op.ApprovalStatus, op.CreatedAt != default ? op.CreatedAt : op.TransactionDate,
                    op.ReviewedAt ?? op.InventoryPostedAt, op.Notes, route);

                AddField(dto, "رقم إذن المستودع", $"#{op.TransactionNumber}", true);
                AddField(dto, "نوع العملية", TypeAr[opType]);
                AddField(dto, "المستودع", op.StorageLocationName);
                AddField(dto, "المرجع (QOC Ref)", op.QocShipmentReference ?? op.QocShipmentNumber, true);
                AddField(dto, "تسلسل شحنة المورد", op.SupplierShipmentSequence, true);
                AddField(dto, "المورد / المصدر", op.Source);
                AddField(dto, "العميل", op.ClientName);
                AddField(dto, "الوجهة", op.DestinationName ?? op.DestinationDepartment);
                AddField(dto, "رقم أمر التصنيع", op.ManufactureNumber, true);
                AddField(dto, "الوزن الخارجي المبلّغ", op.ExternalReportedWeight.HasValue ? $"{op.ExternalReportedWeight:N3} كجم" : null);
                AddField(dto, "الوزن القائم (الداخلي)", op.InternalLoadedWeight.HasValue ? $"{op.InternalLoadedWeight:N3} كجم" : null);
                AddField(dto, "الوزن الفارغ (الداخلي)", op.InternalEmptyWeight.HasValue ? $"{op.InternalEmptyWeight:N3} كجم" : null);
                AddField(dto, "الوزن الصافي (الداخلي)", op.InternalNetWeight.HasValue ? $"{op.InternalNetWeight:N3} كجم" : null);
                AddField(dto, "فرق الوزن", op.WeightDifference.HasValue ? $"{op.WeightDifference:N3} كجم" : null);
                AddField(dto, "مرجع الميزان", op.WeighbridgeReference, true);
                AddField(dto, "موظف الوزن", op.WeighingResponsibleEmployee);
                AddField(dto, "المراجع / المعتمد", op.ReviewedBy);
                AddField(dto, "سبب الرفض", op.RejectionReason);

                if (op.QocShipmentId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"شحنة QOC: {op.QocShipmentReference ?? op.QocShipmentNumber ?? ("#" + op.QocShipmentId)}", SecondaryLabel = op.SupplierShipmentSequence, TransactionKey = $"qoc_shp:{op.QocShipmentId}" });
                if (op.TransportationId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"عملية نقل #{op.TransportationId}", TransactionKey = $"trans:{op.TransportationId}" });
                if (op.ProductionOrderId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"أمر إنتاج #{op.ProductionOrderId}", TransactionKey = $"prod_order:{op.ProductionOrderId}" });

                foreach (var it in op.Items)
                {
                    dto.RelatedRecords.Add(new ItRelatedRecordDto
                    {
                        GroupTitle = "الأصناف المسجلة بالإذن",
                        PrimaryLabel = it.MaterialName,
                        Quantity = $"{it.Quantity:N3} كجم",
                        SecondaryLabel = it.Notes
                    });
                }

                for (int i = 0; i < batches.Count; i++)
                {
                    var b = batches[i];
                    dto.RelatedRecords.Add(new ItRelatedRecordDto
                    {
                        GroupTitle = "الدفعات المخزنية والأوزان الفردية",
                        PrimaryLabel = batches.Count > 1 ? $"{b.BatchNumber} (دفعة #{i + 1})" : b.BatchNumber,
                        SecondaryLabel = b.MaterialName,
                        Quantity = $"{b.InitialQuantity:N3} كجم (متاح: {b.CurrentQuantity:N3} كجم)",
                        Status = TranslateStatus(b.Status)
                    });
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var uploader = UserName(op.CreatedByUserId, op.CreatedBy, op.ResponsibleEmployee);
                var dt = op.CreatedAt != default ? op.CreatedAt : op.TransactionDate;
                TryAddAtt(dto.Attachments, seen, "stg_op", op.Id.ToString(), "wb",
                    "Warehouse", "إيصال الميزان",
                    op.WeighbridgeAttachmentPath, op.WeighbridgeFileName, op.WeighbridgeFileType, op.WeighbridgeFileSize,
                    uploader, dt, "storage");
                TryAddAtt(dto.Attachments, seen, "stg_op", op.Id.ToString(), "qoc",
                    "Warehouse", "تقرير ضبط الجودة (QOC)",
                    op.QocAttachmentPath, op.QocFileName, op.QocFileType, op.QocFileSize,
                    uploader, dt, "storage");
                TryAddAtt(dto.Attachments, seen, "stg_op", op.Id.ToString(), "doc",
                    "Warehouse", "مستند تشغيلي",
                    op.DocumentAttachmentPath, op.DocumentFileName, op.DocumentFileType, op.DocumentFileSize,
                    uploader, dt, "storage");

                FinalizeAttachments(dto);
                return dto;
            }

            case "stg_tx":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var tx = await _db.StorageTransactions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (tx == null) return null;
                var qty = tx.IncomingQuantity > 0 ? tx.IncomingQuantity : tx.OutgoingQuantity;
                var dto = CreateDetail(
                    key, $"WH-LEG-{tx.MovementNumber:D4}", "WH_LEGACY_TX", "Warehouse",
                    UserName(tx.CreatedByUserId, tx.CreatedBy, tx.ReceivingEmployee),
                    tx.PONumber ?? tx.ReferenceNumber.ToString(), null, null, tx.Material,
                    qty > 0 ? qty : null, "كجم",
                    tx.ApprovalStatus, tx.CreatedAt != default ? tx.CreatedAt : tx.TransactionDate, tx.ReviewedAt, tx.Notes, "/storage");

                AddField(dto, "نوع الحركة", $"{tx.Action} — {tx.ServiceType}");
                AddField(dto, "المستودع", tx.StorageLocation);
                AddField(dto, "الوجهة", tx.DestinationStorageLocation);
                AddField(dto, "الرصيد الافتتاحي", $"{tx.OpeningBalance:N3} كجم");
                AddField(dto, "الوارد", tx.IncomingQuantity > 0 ? $"{tx.IncomingQuantity:N3} كجم" : null);
                AddField(dto, "المنصرف", tx.OutgoingQuantity > 0 ? $"{tx.OutgoingQuantity:N3} كجم" : null);
                AddField(dto, "الرصيد الختامي", $"{tx.ClosingBalance:N3} كجم");
                AddField(dto, "مرجع الميزان الداخلي", tx.InternalWeighbridgeReference, true);
                AddField(dto, "الصافي الداخلي", tx.InternalNetWeight > 0 ? $"{tx.InternalNetWeight:N3} كجم" : null);
                AddField(dto, "مرجع الميزان الخارجي", tx.ExternalWeighbridgeReference, true);

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                TryAddAtt(dto.Attachments, seen, "stg_tx", tx.Id.ToString(), "wb",
                    "Warehouse", "إيصال الميزان (سجل تاريخي)",
                    tx.WeighbridgeAttachmentPath, tx.WeighbridgeFileName, tx.WeighbridgeFileType, tx.WeighbridgeFileSize,
                    UserName(tx.CreatedByUserId, tx.CreatedBy, tx.ReceivingEmployee), tx.CreatedAt, "storage");

                FinalizeAttachments(dto);
                return dto;
            }

            case "wh_issue":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.WarehouseStoreIssueRecords.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (r == null) return null;
                var dto = CreateDetail(key, $"WH-ISS-{r.Id:D4}", "WH_STORE_ISSUE", "Warehouse",
                    UserName(r.IssuedByUserId, r.IssuedBy), $"STORE-{r.StoreType}", null, null, r.ItemNameSnapshot,
                    r.QuantityIssued, r.UnitSnapshot, r.Status, r.IssuedAt != default ? r.IssuedAt : r.CreatedAt, r.ActualReturnAt, r.Notes, "/storage");
                AddField(dto, "نوع المخزن", r.StoreType);
                AddField(dto, "نوع الصرف", r.IssueType);
                AddField(dto, "المستلم", r.EmployeeName);
                AddField(dto, "الغرض", r.Purpose);
                AddField(dto, "الكمية المرتجعة", r.ReturnedQuantity > 0 ? $"{r.ReturnedQuantity:N2} {r.UnitSnapshot}" : null);
                FinalizeAttachments(dto);
                return dto;
            }

            case "wh_ret":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.WarehouseStoreReturnRecords.AsNoTracking().Include(x => x.StoreItem).FirstOrDefaultAsync(x => x.Id == id, ct);
                if (r == null) return null;
                var dto = CreateDetail(key, $"WH-RET-{r.Id:D4}", "WH_STORE_RETURN", "Warehouse",
                    UserName(r.RecordedByUserId, r.RecordedBy), $"ISS-{r.IssueRecordId}", null, null, r.StoreItem?.ItemName,
                    r.ReturnedQuantity, r.StoreItem?.Unit ?? "قطعة", "RETURNED", r.ReturnedAt != default ? r.ReturnedAt : r.CreatedAt, null, r.Notes, "/storage");
                AddField(dto, "نوع المخزن", r.StoreType);
                AddField(dto, "رقم إذن الصرف الأصلي", $"#{r.IssueRecordId}", true);
                FinalizeAttachments(dto);
                return dto;
            }

            case "wh_adj":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.WarehouseStoreAdjustmentRecords.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (r == null) return null;
                var dto = CreateDetail(key, $"WH-ADJ-{r.Id:D4}", "WH_STORE_ADJUST", "Warehouse",
                    UserName(r.RecordedByUserId, r.RecordedBy), $"STORE-{r.StoreType}", null, null, r.ItemNameSnapshot,
                    r.QuantityDelta, r.UnitSnapshot, "COMPLETED", r.AdjustmentAt != default ? r.AdjustmentAt : r.CreatedAt, null, r.Reason, "/storage");
                AddField(dto, "نوع المخزن", r.StoreType);
                AddField(dto, "نوع التسوية", r.AdjustmentType);
                AddField(dto, "الرصيد قبل", $"{r.PreviousTotalQuantity:N2} {r.UnitSnapshot}");
                AddField(dto, "الرصيد بعد", $"{r.NewTotalQuantity:N2} {r.UnitSnapshot}");
                AddField(dto, "الموظف المسؤول", r.ResponsibleEmployeeName);
                FinalizeAttachments(dto);
                return dto;
            }

            case "wh_lend":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.WarehouseEquipmentLendingRecords.AsNoTracking().Include(x => x.Equipment).FirstOrDefaultAsync(x => x.Id == id, ct);
                if (r == null) return null;
                var dto = CreateDetail(key, $"WH-LND-{r.Id:D4}", "WH_EQUIP_LEND", "Warehouse",
                    UserName(null, r.LentBy), null, null, null, r.Equipment?.EquipmentName,
                    1, "معدة", r.ReturnedAt.HasValue ? "RETURNED" : "LENT", r.LentAt, r.ReturnedAt, r.LendingNotes, "/storage");
                AddField(dto, "المستلم", r.EmployeeName);
                AddField(dto, "القسم", r.EmployeeDepartment);
                AddField(dto, "تاريخ الإرجاع", r.ReturnedAt.HasValue ? FormatDt(r.ReturnedAt.Value) : null);
                AddField(dto, "تم الإرجاع بواسطة", r.ReturnedBy);
                AddField(dto, "ملاحظات الإرجاع", r.ReturnNotes);
                FinalizeAttachments(dto);
                return dto;
            }

            case "prod_order":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var o = await _db.ProductionOrders.AsNoTracking()
                    .Include(x => x.Items)
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (o == null) return null;

                var batchLabel = FormatBatchList(o.Items.Select(i => i.BatchNumber));
                var dto = CreateDetail(key, o.OrderNumber, "PROD_ORDER", "Production",
                    UserName(o.ResponsibleUserId, o.CreatedBy, o.LaboratoryManagerName, o.ResponsibleEmployee),
                    o.ProductionReferenceNumber?.ToString() ?? o.OrderNumber, o.LinkedProductionProcessNumber, batchLabel,
                    o.ProductName, o.RequestedQuantity, o.Unit, o.Status, o.CreatedAt, o.CompletedDate, o.Notes, "/production/orders");

                AddField(dto, "رقم أمر الإنتاج", o.OrderNumber, true);
                AddField(dto, "المرجع الإنتاجي", o.ProductionReferenceNumber?.ToString(), true);
                AddField(dto, "المنتج", o.ProductName);
                AddField(dto, "الوصف", o.ProductDescription);
                AddField(dto, "الكمية المطلوبة", $"{o.RequestedQuantity:N3} {o.Unit}");
                AddField(dto, "إجمالي الخامات المخططة", o.TotalPlannedRawMaterialQuantity > 0 ? $"{o.TotalPlannedRawMaterialQuantity:N3} {o.Unit}" : null);
                AddField(dto, "إجمالي المحول من المستودع", o.TotalTransferredQuantity > 0 ? $"{o.TotalTransferredQuantity:N3} {o.Unit}" : null);
                AddField(dto, "المرحلة الحالية", o.CurrentStage);
                AddField(dto, "المستودع المصدر", o.StorageLocationName);
                AddField(dto, "مدير المعمل المصدر", o.LaboratoryManagerName);
                AddField(dto, "تعليمات الإنتاج", o.ProductionInstructions);

                foreach (var it in o.Items)
                {
                    dto.RelatedRecords.Add(new ItRelatedRecordDto
                    {
                        GroupTitle = "دفعات المواد الخام المطلوبة",
                        PrimaryLabel = it.MaterialName,
                        SecondaryLabel = !string.IsNullOrWhiteSpace(it.BatchNumber) ? $"دفعة: {it.BatchNumber}" : null,
                        Quantity = $"مطلوب: {it.RequestedQuantity:N3} | مصروف: {it.IssuedQuantity:N3} {it.Unit}"
                    });
                }
                if (o.LinkedProductionProcessId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"عملية إنتاج {o.LinkedProductionProcessNumber ?? ("#" + o.LinkedProductionProcessId)}", TransactionKey = $"prod_proc:{o.LinkedProductionProcessId}" });

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                TryAddAtt(dto.Attachments, seen, "prod_order", o.Id.ToString(), "main",
                    "Production", "مرفق أمر الإنتاج",
                    o.AttachmentPath, o.AttachmentFileName, o.AttachmentFileType, o.AttachmentFileSize,
                    UserName(o.ResponsibleUserId, o.CreatedBy, o.LaboratoryManagerName), o.CreatedAt, "production");

                FinalizeAttachments(dto);
                return dto;
            }

            case "prod_proc":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var p = await _db.ProductionProcesses.AsNoTracking()
                    .Include(x => x.Materials)
                    .Include(x => x.FinishedProducts)
                    .Include(x => x.Attachments)
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (p == null) return null;

                var batchLabel = FormatBatchList(p.Materials.Select(m => m.BatchNumber));
                var prodNames = string.Join("، ", p.FinishedProducts.Select(f => f.FinishedProductName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());
                var dto = CreateDetail(key, p.ProcessNumber, "PROD_PROCESS", "Production",
                    UserName(p.ResponsibleUserId, p.CreatedBy, p.ResponsibleEmployee),
                    p.ProductionOrderNumber ?? p.ProcessNumber, null, batchLabel,
                    !string.IsNullOrWhiteSpace(prodNames) ? prodNames : null,
                    p.TotalInputQuantity, p.Unit, p.Status, p.CreatedAt, null, p.Notes, "/production");

                AddField(dto, "رقم العملية", p.ProcessNumber, true);
                AddField(dto, "رقم أمر الإنتاج", p.ProductionOrderNumber, true);
                AddField(dto, "تاريخ الإنتاج", FormatDt(p.ProductionDate));
                AddField(dto, "المستودع", p.StorageLocationName);
                AddField(dto, "إجمالي المدخلات", $"{p.TotalInputQuantity:N3} {p.Unit}");
                AddField(dto, "إجمالي المخرجات", $"{p.TotalOutputQuantity:N3} {p.Unit}");
                AddField(dto, "الهالك", $"{p.TotalWasteQuantity:N3} {p.Unit} ({p.WastePercentage:N2}%)");

                if (p.ProductionOrderId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"أمر إنتاج {p.ProductionOrderNumber ?? ("#" + p.ProductionOrderId)}", TransactionKey = $"prod_order:{p.ProductionOrderId}" });

                foreach (var m in p.Materials)
                {
                    dto.RelatedRecords.Add(new ItRelatedRecordDto
                    {
                        GroupTitle = "الخامات والدفعات المستخدمة",
                        PrimaryLabel = m.MaterialName,
                        SecondaryLabel = $"دفعة: {m.BatchNumber}",
                        Quantity = $"{m.ConsumedQuantity:N3} {m.Unit}"
                    });
                }
                foreach (var fp in p.FinishedProducts)
                {
                    dto.RelatedRecords.Add(new ItRelatedRecordDto
                    {
                        GroupTitle = "المنتجات النهائية الناتجة",
                        PrimaryLabel = fp.FinishedProductName,
                        SecondaryLabel = $"رقم التصنيع: {fp.ManufactureNumber}",
                        Quantity = $"{fp.ManufacturedQuantity:N3} {fp.Unit}",
                        Status = TranslateStatus(fp.LaboratoryConformityStatus),
                        TransactionKey = $"prod_fin:{fp.Id}"
                    });
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in p.Attachments)
                {
                    TryAddAtt(dto.Attachments, seen, "prod_att", a.Id.ToString(), "main",
                        "Production", string.IsNullOrWhiteSpace(a.AttachmentType) ? "مرفق إنتاج" : a.AttachmentType,
                        a.FilePath, a.FileName, a.FileType, a.FileSize,
                        UserName(p.ResponsibleUserId, a.UploadedBy, p.CreatedBy), a.UploadedAt, "production");
                }
                TryAddAtt(dto.Attachments, seen, "prod_proc", p.Id.ToString(), "main",
                    "Production", "مرفق ميزان مدخلات الإنتاج",
                    p.IncomingWeighbridgePath, p.IncomingWeighbridgeFileName, p.IncomingWeighbridgeFileType, p.IncomingWeighbridgeFileSize,
                    UserName(p.ResponsibleUserId, p.CreatedBy, p.ResponsibleEmployee), p.CreatedAt, "production");
                foreach (var fp in p.FinishedProducts)
                {
                    TryAddAtt(dto.Attachments, seen, "prod_fin", fp.Id.ToString(), "main",
                        "Production", $"مرفق ميزان منتج نهائي ({fp.ManufactureNumber})",
                        fp.WeighbridgeAttachmentPath, fp.WeighbridgeFileName, fp.WeighbridgeFileType, fp.WeighbridgeFileSize,
                        UserName(null, fp.CreatedBy, p.CreatedBy), fp.CreatedAt, "production");
                }

                FinalizeAttachments(dto);
                return dto;
            }

            case "prod_fin":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var f = await _db.ProductionFinishedProducts.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (f == null) return null;

                var childAtts = await _db.ProductionAttachments.AsNoTracking()
                    .Where(a => a.FinishedProductId == f.Id)
                    .ToListAsync(ct);

                var dto = CreateDetail(key, f.ManufactureNumber, "PROD_FINISHED", "Production",
                    UserName(null, f.CreatedBy, f.LaboratoryCertifiedBy),
                    f.ProductionOrderNumber ?? f.ManufactureNumber, f.ManufactureNumber, f.ManufactureNumber,
                    f.FinishedProductName, f.ManufacturedQuantity, f.Unit,
                    f.LaboratoryConformityStatus, f.CreatedAt, f.LaboratoryCertifiedAt, f.Notes, "/production");

                AddField(dto, "رقم التصنيع", f.ManufactureNumber, true);
                AddField(dto, "المنتج النهائي", f.FinishedProductName);
                AddField(dto, "الكمية المصنعة", $"{f.ManufacturedQuantity:N3} {f.Unit}");
                AddField(dto, "رقم أمر الإنتاج", f.ProductionOrderNumber, true);
                AddField(dto, "رقم شهادة المعمل", f.LaboratoryCertificateNumber, true);
                AddField(dto, "حالة مطابقة المعمل", TranslateStatus(f.LaboratoryConformityStatus));
                AddField(dto, "سبب الرفض", f.LaboratoryRejectionReason);
                AddField(dto, "المستودع المستهدف", f.DestinationStorageLocationName);

                dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"عملية إنتاج #{f.ProductionProcessId}", TransactionKey = $"prod_proc:{f.ProductionProcessId}" });
                if (f.LaboratoryCertificateId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"شهادة مطابقة {f.LaboratoryCertificateNumber ?? ("#" + f.LaboratoryCertificateId)}", TransactionKey = $"lab_cert:{f.LaboratoryCertificateId}" });

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in childAtts)
                {
                    TryAddAtt(dto.Attachments, seen, "prod_att", a.Id.ToString(), "main",
                        "Production", "مرفق ميزان منتج نهائي",
                        a.FilePath, a.FileName, a.FileType, a.FileSize,
                        UserName(null, a.UploadedBy, f.CreatedBy), a.UploadedAt, "production");
                }
                TryAddAtt(dto.Attachments, seen, "prod_fin", f.Id.ToString(), "main",
                    "Production", "مرفق ميزان منتج نهائي",
                    f.WeighbridgeAttachmentPath, f.WeighbridgeFileName, f.WeighbridgeFileType, f.WeighbridgeFileSize,
                    UserName(null, f.CreatedBy), f.CreatedAt, "production");

                FinalizeAttachments(dto);
                return dto;
            }

            case "prod_out":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var o = await _db.ProductionOutputs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (o == null) return null;

                var dto = CreateDetail(key, o.OutputNumber, "PROD_OUTPUT", "Production",
                    UserName(o.ResponsibleUserId, o.CreatedBy, o.ResponsibleEmployee),
                    o.ProductionReferenceNumber?.ToString() ?? o.OutputNumber, null, null,
                    o.ProductName, o.Quantity, o.Unit, o.LaboratoryConformityStatus, o.CreatedAt, o.StorageReceivedAt, o.Notes, "/production");

                AddField(dto, "رقم تقرير المخرجات", o.OutputNumber, true);
                AddField(dto, "التصنيف", o.Classification);
                AddField(dto, "المرحلة الإنتاجية", o.ProductionStage);
                AddField(dto, "الكمية", $"{o.Quantity:N3} {o.Unit}");
                AddField(dto, "حالة مطابقة المعمل", TranslateStatus(o.LaboratoryConformityStatus));

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                TryAddAtt(dto.Attachments, seen, "prod_out", o.Id.ToString(), "main",
                    "Production", "مرفق تقرير مخرجات الإنتاج",
                    o.AttachmentPath, o.AttachmentFileName, o.AttachmentFileType, o.AttachmentFileSize,
                    UserName(o.ResponsibleUserId, o.CreatedBy, o.ResponsibleEmployee), o.CreatedAt, "production");

                FinalizeAttachments(dto);
                return dto;
            }

            case "prod_daily":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var d = await _db.DailyProductionSubmissions.AsNoTracking()
                    .Include(x => x.Details)
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (d == null) return null;
                var dto = CreateDetail(key, d.SubmissionNumber, "PROD_DAILY", "Production",
                    UserName(d.EmployeeId, d.EmployeeName, d.CreatedBy),
                    d.ProductionReferenceNumber?.ToString() ?? d.SubmissionNumber, null, null,
                    string.Join("، ", d.Details.Select(x => x.ProductName).Distinct()),
                    d.NetProductionQuantity, "كجم", d.Status, d.CreatedAt, d.UpdatedAt, d.Notes, "/production");
                AddField(dto, "الوردية", d.Shift);
                AddField(dto, "الإنتاج الإجمالي", $"{d.TotalGrossQuantity:N3} كجم");
                AddField(dto, "الهالك", $"{d.WasteQuantity:N3} كجم ({d.WastePercentage:N2}%)");
                AddField(dto, "الصافي", $"{d.NetProductionQuantity:N3} كجم");
                FinalizeAttachments(dto);
                return dto;
            }

            case "trans":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var t = await _db.Transportations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (t == null) return null;

                var qty = t.NetWeight > 0 ? t.NetWeight : (t.InternalWeight > 0 ? t.InternalWeight : t.ExternalNetWeight);
                var dto = CreateDetail(key, $"TR-{t.TransactionNumber:D4}", "TRANSPORTATION", "Transportation",
                    UserName(t.SubmittedByUserId, t.SubmittedBy, t.ShippingResponsible),
                    t.PONumber, t.ExportTransactionNumber ?? t.SampleCode, t.BatchNumber,
                    t.MaterialType, qty > 0 ? qty : null, "كجم",
                    t.ApprovalStatus, t.DateOfSubmit != default ? t.DateOfSubmit : t.TransactionDate, t.ReviewedAt, t.Notes, "/transportation");

                AddField(dto, "رقم حركة النقل", $"#{t.TransactionNumber}", true);
                AddField(dto, "رقم أمر الشراء (PO)", t.PONumber, true);
                AddField(dto, "كود المشروع", t.ProjectCodeValue, true);
                AddField(dto, "المادة", t.MaterialType);
                AddField(dto, "رقم السيارة", t.CarNumber, true);
                AddField(dto, "السائق", t.DriverName);
                AddField(dto, "هاتف السائق", t.DriverPhone);
                AddField(dto, "المصدر", t.Source);
                AddField(dto, "الوجهة", t.Destination);
                AddField(dto, "الشركة", t.CompanyName);
                AddField(dto, "الوزن الصافي", t.NetWeight > 0 ? $"{t.NetWeight:N3} كجم" : null);
                AddField(dto, "الوزن الداخلي", t.InternalWeight > 0 ? $"{t.InternalWeight:N3} كجم" : null);
                AddField(dto, "الوزن الصافي الخارجي", t.ExternalNetWeight > 0 ? $"{t.ExternalNetWeight:N3} كجم" : null);
                AddField(dto, "الهالك", t.WasteQuantity > 0 ? $"{t.WasteQuantity:N3} كجم" : null);
                AddField(dto, "حالة المعاملة", t.TransactionStatus);
                AddField(dto, "حالة الاستلام", t.ReceivingStatus);
                AddField(dto, "العهدة", t.CustodyAmount > 0 ? $"{t.CustodyAmount:N2} ج.م" : null);
                AddField(dto, "الإكرامية", t.Ikramiya > 0 ? $"{t.Ikramiya:N2} ج.م" : null);
                AddField(dto, "المراجع", t.ReviewedBy);
                AddField(dto, "سبب الرفض", t.RejectionReason);

                if (t.PurchaseOrderId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"أمر شراء {t.PONumber}", TransactionKey = $"po:{t.PurchaseOrderId}" });
                if (t.StorageOperationId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"إذن مستودع #{t.StorageOperationId}", TransactionKey = $"stg_op:{t.StorageOperationId}" });
                if (t.ProductionOrderId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"أمر إنتاج #{t.ProductionOrderId}", TransactionKey = $"prod_order:{t.ProductionOrderId}" });

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var uploader = UserName(t.SubmittedByUserId, t.SubmittedBy);
                var dt = t.DateOfSubmit != default ? t.DateOfSubmit : t.TransactionDate;
                TryAddAtt(dto.Attachments, seen, "trans", t.Id.ToString(), "inv", "Transportation", "فاتورة الشحن", t.InvoiceAttachmentPath, t.InvoiceFileName, t.InvoiceFileType, t.InvoiceFileSize, uploader, dt, "transportation");
                TryAddAtt(dto.Attachments, seen, "trans", t.Id.ToString(), "wb", "Transportation", "إيصال الميزان", t.WeighbridgeAttachmentPath, t.WeighbridgeFileName, t.WeighbridgeFileType, t.WeighbridgeFileSize, uploader, dt, "transportation");
                TryAddAtt(dto.Attachments, seen, "trans", t.Id.ToString(), "daily", "Transportation", "يومية التوريد", t.DailySupplyAttachmentPath, t.DailySupplyFileName, t.DailySupplyFileType, t.DailySupplyFileSize, uploader, dt, "transportation");
                TryAddAtt(dto.Attachments, seen, "trans", t.Id.ToString(), "bol", "Transportation", "بوليصة الشحن", t.BillOfLadingAttachmentPath, t.BillOfLadingFileName, t.BillOfLadingFileType, t.BillOfLadingFileSize, uploader, dt, "transportation");

                FinalizeAttachments(dto);
                return dto;
            }

            case "po":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var po = await _db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (po == null) return null;
                var dto = CreateDetail(key, po.PONumber, "PURCHASE_ORDER", "Finance",
                    po.PaymentStatusUpdatedBy ?? "—", po.PONumber, null, null, po.MaterialName,
                    po.Quantity, po.Unit, po.Status, po.CreatedAt != default ? po.CreatedAt : po.OrderDate, po.UpdatedAt, po.Notes, "/finance");
                AddField(dto, "رقم أمر الشراء", po.PONumber, true);
                AddField(dto, "المورد", po.Supplier);
                AddField(dto, "المادة", po.MaterialName);
                AddField(dto, "الكمية المطلوبة", $"{po.Quantity:N3} {po.Unit}");
                AddField(dto, "الكمية المورّدة", $"{po.DeliveredQuantity:N3} {po.Unit}");
                AddField(dto, "المتبقي", $"{po.RemainingQuantity:N3} {po.Unit}");
                AddField(dto, "القيمة الإجمالية", po.TotalValue > 0 ? $"{po.TotalValue:N2} ج.م" : null);
                AddField(dto, "حالة الدفع", po.PaymentStatus);
                AddField(dto, "رقم الفاتورة", po.InvoiceNumber, true);
                FinalizeAttachments(dto);
                return dto;
            }

            case "exp":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var e = await _db.Expenses.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (e == null) return null;
                var dto = CreateDetail(key, $"EXP-{e.Id:D4}", "EXPENSE", "Finance",
                    UserName(e.CreatedByUserId, e.CreatedBy), e.ReferenceNumber, null, null, e.Title,
                    e.Amount, "ج.م", "RECORDED", e.CreatedAt != default ? e.CreatedAt : e.ExpenseDate, null, e.Notes, "/finance");
                AddField(dto, "التصنيف", e.Category);
                AddField(dto, "المستفيد", e.Beneficiary);
                AddField(dto, "طريقة الدفع", e.PaymentMethod);
                AddField(dto, "المبلغ", $"{e.Amount:N2} ج.م");
                FinalizeAttachments(dto);
                return dto;
            }

            case "bank":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var b = await _db.BankTransactions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (b == null) return null;
                var dto = CreateDetail(key, $"BNK-{b.Id:D4}", "BANK_TX", "Finance",
                    UserName(b.CreatedByUserId, b.CreatedBy), b.ReferenceNumber, null, null, b.Description,
                    b.Amount, "ج.م", b.Direction, b.CreatedAt != default ? b.CreatedAt : b.TransactionDate, null, b.Notes, "/finance");
                AddField(dto, "البنك", b.BankName);
                AddField(dto, "نوع الحركة", b.TransactionType);
                AddField(dto, "الاتجاه", b.Direction);
                AddField(dto, "المبلغ", $"{b.Amount:N2} ج.م");
                FinalizeAttachments(dto);
                return dto;
            }

            case "pay":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var p = await _db.FinancePayments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (p == null) return null;
                var dto = CreateDetail(key, $"PAY-{p.Id:D4}", "FIN_PAYMENT", "Finance",
                    UserName(null, p.PaidBy), p.ReferenceNumber ?? p.PONumber, null, null, $"دفعة لأمر شراء {p.PONumber}",
                    p.Amount, "ج.م", "PAID", p.CreatedAt != default ? p.CreatedAt : p.PaymentDate, null, p.Notes, "/finance");
                AddField(dto, "رقم أمر الشراء", p.PONumber, true);
                AddField(dto, "طريقة الدفع", p.PaymentMethod);
                AddField(dto, "المبلغ", $"{p.Amount:N2} ج.م");
                if (p.PurchaseOrderId.HasValue)
                    dto.RelatedRecords.Add(new ItRelatedRecordDto { GroupTitle = "السجلات المرتبطة", PrimaryLabel = $"أمر شراء {p.PONumber}", TransactionKey = $"po:{p.PurchaseOrderId}" });
                FinalizeAttachments(dto);
                return dto;
            }

            case "custody":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var c = await _db.CustodyTransactions.AsNoTracking().Include(x => x.CustodyAccount).FirstOrDefaultAsync(x => x.Id == id, ct);
                if (c == null) return null;
                var dto = CreateDetail(key, $"CST-{c.Id:D4}", "CUSTODY_TX", "Finance",
                    UserName(c.CreatedByUserId, c.CreatedBy), c.RecipientNumber, null, null, c.Description,
                    c.Amount, c.Currency, "RECORDED", c.CreatedAt != default ? c.CreatedAt : c.TransactionDateTime, c.UpdatedAt, c.Notes, "/finance");
                AddField(dto, "صاحب العهدة", c.CustodyAccount?.OwnerName);
                AddField(dto, "القسم", c.SectionType);
                AddField(dto, "المستفيد", c.Beneficiary);
                AddField(dto, "طريقة الدفع", c.PaymentMethod);
                AddField(dto, "المبلغ", $"{c.Amount:N2} {c.Currency}");
                FinalizeAttachments(dto);
                return dto;
            }

            case "inv":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var inv = await _db.Invoices.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (inv == null) return null;
                var dto = CreateDetail(key, inv.InvoiceNumber, "INVOICE", "Finance",
                    UserName(null, inv.PriceChangedBy), inv.PONumber ?? inv.InvoiceNumber, null, null, inv.MaterialName ?? inv.CompanyName,
                    inv.TotalAmount, "ج.م", inv.Status, inv.InvoiceDate, inv.PrintedAt, inv.Notes, "/finance");
                AddField(dto, "الشركة / العميل", inv.CompanyName);
                AddField(dto, "المورد", inv.SupplierName);
                AddField(dto, "كود المشروع", inv.ProjectCodeValue, true);
                AddField(dto, "الإجمالي قبل الضريبة", $"{inv.Subtotal:N2} ج.م");
                AddField(dto, "الضريبة", $"{inv.TaxAmount:N2} ج.م");
                AddField(dto, "الإجمالي النهائي", $"{inv.TotalAmount:N2} ج.م");
                FinalizeAttachments(dto);
                return dto;
            }

            case "coord":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var ctRow = await _db.CoordinationTasks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (ctRow == null) return null;
                var chatAtts = await _db.ChatAttachments.AsNoTracking()
                    .Join(_db.ChatMessages.AsNoTracking().Where(m => m.CoordinationTaskId == ctRow.Id),
                        a => a.MessageId, m => m.Id,
                        (a, m) => new { a.Id, a.FileName, a.FilePath, a.FileType, a.FileSizeBytes, a.UploadedAt, m.SenderName, m.SenderId })
                    .ToListAsync(ct);

                var dto = CreateDetail(key, ctRow.TaskNumber, "COORD_TASK", "Coordination",
                    UserName(ctRow.EmployeeUserId, ctRow.EmployeeName, ctRow.CoordinatorName),
                    ctRow.TaskNumber, null, null, ctRow.Title,
                    null, null, ctRow.Status, ctRow.SubmissionDate, ctRow.LastUpdatedAt, ctRow.OriginalMessage, "/coordination");

                AddField(dto, "رقم المهمة", ctRow.TaskNumber, true);
                AddField(dto, "القسم الطالب", ctRow.EmployeeDepartment);
                AddField(dto, "المنسق المسؤول", ctRow.CoordinatorName);
                AddField(dto, "آخر ملاحظة", ctRow.LastNote);

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in chatAtts)
                {
                    TryAddAtt(dto.Attachments, seen, "chat_att", a.Id.ToString("N"), "main",
                        "Coordination", "مرفق مهمة تنسيق",
                        a.FilePath, a.FileName, a.FileType, a.FileSizeBytes,
                        UserName(a.SenderId, a.SenderName), a.UploadedAt, "chat");
                }
                FinalizeAttachments(dto);
                return dto;
            }

            case "att":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var sub = await _db.AttendanceSubmissions.AsNoTracking()
                    .Include(x => x.Attachments)
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (sub == null) return null;

                var dto = CreateDetail(key, $"ATT-{sub.Id:D4}", "ATTENDANCE", "Attendance",
                    UserName(sub.SubmittedByUserId, sub.SubmittedBy),
                    sub.AttendanceDate.ToString("yyyy-MM-dd"), null, null,
                    $"كشف حضور {sub.AttendanceDate:yyyy-MM-dd}",
                    sub.PresentCount, "موظف", sub.ApprovalStatus, sub.SubmittedAt, sub.ReviewedAt, sub.Notes, "/attendance");

                AddField(dto, "إجمالي الموظفين", sub.TotalEmployeesCount.ToString());
                AddField(dto, "الحاضرون", sub.PresentCount.ToString());
                AddField(dto, "الغائبون", sub.AbsentCount.ToString());
                AddField(dto, "المراجع", sub.ReviewedBy);
                AddField(dto, "سبب الرفض", sub.RejectionReason);

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in sub.Attachments)
                {
                    TryAddAtt(dto.Attachments, seen, "att_sub", a.Id.ToString(), "main",
                        "Attendance", "مرفق كشف حضور وانصراف",
                        !string.IsNullOrWhiteSpace(a.FilePath) ? a.FilePath : a.FileName,
                        !string.IsNullOrWhiteSpace(a.OriginalFileName) ? a.OriginalFileName : a.FileName,
                        a.FileType, a.FileSize,
                        UserName(sub.SubmittedByUserId, sub.SubmittedBy), a.UploadedAt, "attendance");
                }
                FinalizeAttachments(dto);
                return dto;
            }

            case "mgmt":
            {
                var m = await _db.Management.AsNoTracking().FirstOrDefaultAsync(x => x.TransactionNumber == idStr, ct);
                if (m == null) return null;
                var dto = CreateDetail(key, m.TransactionNumber, "MGMT_RECORD", "Management",
                    "—", m.PO ?? m.TransactionNumber, null, null, m.MaterialType,
                    m.TotalReceivedAmount, "كجم", m.DeliveryStatus, m.Date, null, m.Notes, "/management");
                AddField(dto, "رقم اللوحة", m.CarPlatesNumber);
                AddField(dto, "الوجهة", m.Destination);
                AddField(dto, "الكمية المقبولة", $"{m.AcceptedQuantity:N3} كجم");
                AddField(dto, "الكمية المعلقة", $"{m.UnacceptedPendingQuantity:N3} كجم");
                FinalizeAttachments(dto);
                return dto;
            }

            default:
                return null;
        }
    }

    // =========================================================================
    // 3. SECURE AUTHENTICATED ATTACHMENT RESOLUTION (PDF/JPG/JPEG/PNG + ANY)
    // =========================================================================

    public async Task<ResolvedItTransactionAttachmentFile?> ResolveAttachmentAsync(
        string attachmentKey,
        CancellationToken ct = default)
    {
        if (!TryDecodeAttKey(attachmentKey, out var tableKey, out var idStr, out var slot))
            return null;

        string? storedPath = null;
        string? origName = null;
        string? explicitMime = null;
        string defaultSubfolder = string.Empty;

        switch (tableKey)
        {
            case "lab_raw":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.LaboratoryRawMaterialReports.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType, x.QuantityConfirmationPath, x.QuantityConfirmationFileName, x.QuantityConfirmationFileType })
                    .FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "laboratory";
                (storedPath, origName, explicitMime) = slot == "qty"
                    ? (r.QuantityConfirmationPath, r.QuantityConfirmationFileName, r.QuantityConfirmationFileType)
                    : (r.AttachmentPath, r.AttachmentFileName, r.AttachmentFileType);
                break;
            }
            case "lab_inproc":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.LaboratoryInProcessReports.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType })
                    .FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "laboratory";
                (storedPath, origName, explicitMime) = (r.AttachmentPath, r.AttachmentFileName, r.AttachmentFileType);
                break;
            }
            case "lab_cert":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.LaboratoryFinalConformityCertificates.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType, x.QuantityConfirmationPath, x.QuantityConfirmationFileName, x.QuantityConfirmationFileType })
                    .FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "laboratory";
                (storedPath, origName, explicitMime) = slot == "qty"
                    ? (r.QuantityConfirmationPath, r.QuantityConfirmationFileName, r.QuantityConfirmationFileType)
                    : (r.AttachmentPath, r.AttachmentFileName, r.AttachmentFileType);
                break;
            }
            case "prod_order":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.ProductionOrders.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "production";
                (storedPath, origName, explicitMime) = (r.AttachmentPath, r.AttachmentFileName, r.AttachmentFileType);
                break;
            }
            case "prod_att":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.ProductionAttachments.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.FilePath, x.FileName, x.FileType }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "production";
                (storedPath, origName, explicitMime) = (r.FilePath, r.FileName, r.FileType);
                break;
            }
            case "prod_proc":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.ProductionProcesses.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.IncomingWeighbridgePath, x.IncomingWeighbridgeFileName, x.IncomingWeighbridgeFileType }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "production";
                (storedPath, origName, explicitMime) = (r.IncomingWeighbridgePath, r.IncomingWeighbridgeFileName, r.IncomingWeighbridgeFileType);
                break;
            }
            case "prod_fin":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.ProductionFinishedProducts.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.WeighbridgeAttachmentPath, x.WeighbridgeFileName, x.WeighbridgeFileType }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "production";
                (storedPath, origName, explicitMime) = (r.WeighbridgeAttachmentPath, r.WeighbridgeFileName, r.WeighbridgeFileType);
                break;
            }
            case "prod_out":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.ProductionOutputs.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "production";
                (storedPath, origName, explicitMime) = (r.AttachmentPath, r.AttachmentFileName, r.AttachmentFileType);
                break;
            }
            case "stg_op":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.StorageOperations.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new
                    {
                        x.WeighbridgeAttachmentPath, x.WeighbridgeFileName, x.WeighbridgeFileType,
                        x.QocAttachmentPath, x.QocFileName, x.QocFileType,
                        x.DocumentAttachmentPath, x.DocumentFileName, x.DocumentFileType
                    }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "storage";
                (storedPath, origName, explicitMime) = slot switch
                {
                    "qoc" => (r.QocAttachmentPath, r.QocFileName, r.QocFileType),
                    "doc" => (r.DocumentAttachmentPath, r.DocumentFileName, r.DocumentFileType),
                    _ => (r.WeighbridgeAttachmentPath, r.WeighbridgeFileName, r.WeighbridgeFileType)
                };
                break;
            }
            case "stg_tx":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.StorageTransactions.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.WeighbridgeAttachmentPath, x.WeighbridgeFileName, x.WeighbridgeFileType }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "storage";
                (storedPath, origName, explicitMime) = (r.WeighbridgeAttachmentPath, r.WeighbridgeFileName, r.WeighbridgeFileType);
                break;
            }
            case "trans":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.Transportations.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new
                    {
                        x.InvoiceAttachmentPath, x.InvoiceFileName, x.InvoiceFileType,
                        x.WeighbridgeAttachmentPath, x.WeighbridgeFileName, x.WeighbridgeFileType,
                        x.DailySupplyAttachmentPath, x.DailySupplyFileName, x.DailySupplyFileType,
                        x.BillOfLadingAttachmentPath, x.BillOfLadingFileName, x.BillOfLadingFileType
                    }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "transportation";
                (storedPath, origName, explicitMime) = slot switch
                {
                    "inv" => (r.InvoiceAttachmentPath, r.InvoiceFileName, r.InvoiceFileType),
                    "wb" => (r.WeighbridgeAttachmentPath, r.WeighbridgeFileName, r.WeighbridgeFileType),
                    "daily" => (r.DailySupplyAttachmentPath, r.DailySupplyFileName, r.DailySupplyFileType),
                    "bol" => (r.BillOfLadingAttachmentPath, r.BillOfLadingFileName, r.BillOfLadingFileType),
                    _ => (null, null, null)
                };
                break;
            }
            case "att_sub":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var r = await _db.AttendanceAttachments.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.FilePath, x.OriginalFileName, x.FileName, x.FileType }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "attendance";
                storedPath = !string.IsNullOrWhiteSpace(r.FilePath) ? r.FilePath : r.FileName;
                origName = !string.IsNullOrWhiteSpace(r.OriginalFileName) ? r.OriginalFileName : r.FileName;
                explicitMime = r.FileType;
                break;
            }
            case "chat_att":
            {
                if (!Guid.TryParse(idStr, out var gid)) return null;
                var r = await _db.ChatAttachments.AsNoTracking().Where(x => x.Id == gid)
                    .Select(x => new { x.FilePath, x.FileName, x.FileType }).FirstOrDefaultAsync(ct);
                if (r == null) return null;
                defaultSubfolder = "chat";
                (storedPath, origName, explicitMime) = (r.FilePath, r.FileName, r.FileType);
                break;
            }
            default:
                return null;
        }

        var diskPath = ResolveDiskPath(storedPath, defaultSubfolder);
        if (string.IsNullOrWhiteSpace(diskPath) || !File.Exists(diskPath))
            return null;

        DescribeFormat(storedPath, origName, explicitMime, out _, out var mimeType, out var isPreviewable);
        var safeName = !string.IsNullOrWhiteSpace(origName)
            ? Path.GetFileName(origName.Trim())
            : Path.GetFileName(diskPath);
        if (string.IsNullOrWhiteSpace(Path.GetExtension(safeName)))
            safeName += Path.GetExtension(diskPath);

        return new ResolvedItTransactionAttachmentFile
        {
            DiskPath = diskPath,
            OriginalFileName = safeName,
            ContentType = mimeType,
            IsPreviewable = isPreviewable
        };
    }

    // =========================================================================
    // 4. COLLECT SUMMARIES FROM ALL DEPARTMENTS (WITH ACCURATE ATT COUNTS)
    // =========================================================================

    private async Task<List<ItTransactionSummaryDto>> CollectAllTransactionSummariesAsync(CancellationToken ct)
    {
        var list = new List<ItTransactionSummaryDto>();
        var users = await _db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        string UserName(Guid? uid, params string?[] fallbacks)
        {
            foreach (var f in fallbacks)
                if (!string.IsNullOrWhiteSpace(f)) return f.Trim();
            if (uid.HasValue && users.TryGetValue(uid.Value, out var n) && !string.IsNullOrWhiteSpace(n)) return n;
            return "—";
        }

        // Preload storage ops QOC attachment linkage for QOC shipment counts
        var qocLinkedAttCounts = await _db.StorageOperations.AsNoTracking()
            .Where(o => o.QocShipmentId.HasValue && o.QocAttachmentPath != null && o.QocAttachmentPath != "")
            .GroupBy(o => o.QocShipmentId!.Value)
            .Select(g => new { ShipmentId = g.Key, Paths = g.Select(x => x.QocAttachmentPath!).ToList() })
            .ToDictionaryAsync(x => x.ShipmentId, x => x.Paths.Distinct(StringComparer.OrdinalIgnoreCase).Count(), ct);

        // 1. QOC Shipments
        var qocShipments = await _db.QocShipments.AsNoTracking()
            .Include(s => s.Batches)
            .ToListAsync(ct);
        foreach (var s in qocShipments)
        {
            var attCount = qocLinkedAttCounts.TryGetValue(s.Id, out var qc) ? qc : 0;
            list.Add(MakeSummary($"qoc_shp:{s.Id}", s.ShipmentReference ?? s.ShipmentNumber, "QOC_SHIPMENT", "QOC",
                UserName(s.CreatedByUserId, s.CreatedBy, s.CompletedBy),
                s.ShipmentReference ?? s.ShipmentNumber,
                s.SupplierShipmentSequence,
                FormatBatchList(s.Batches.OrderBy(b => b.Id).Select(b => b.BatchNumber)),
                s.MaterialName, null, null, s.InspectionStatus, s.CreatedAt, attCount, "/qoc"));
        }

        // 2. Laboratory Final Conformity Certificates
        var labCerts = await _db.LaboratoryFinalConformityCertificates.AsNoTracking().ToListAsync(ct);
        foreach (var c in labCerts)
        {
            var attCount = CountDistinctNonEmpty(c.AttachmentPath, c.QuantityConfirmationPath);
            list.Add(MakeSummary($"lab_cert:{c.Id}", c.CertificateNumber, "LAB_FINAL_CERT", "Laboratory",
                UserName(c.ResponsibleUserId, c.CreatedBy, c.ResponsibleEmployee, c.LabManagerName),
                c.CertificateNumber, c.ManufactureNumber ?? c.ProductionOrderNumber, c.ProductionBatchNumber,
                c.FinalProductName, c.ActualFinalProductQuantity, c.QuantityUnit, c.OverallStatus, c.CreatedAt, attCount, "/laboratory"));
        }

        // 3. Laboratory In-Process Reports
        var labInProc = await _db.LaboratoryInProcessReports.AsNoTracking().ToListAsync(ct);
        foreach (var r in labInProc)
        {
            var attCount = CountDistinctNonEmpty(r.AttachmentPath);
            list.Add(MakeSummary($"lab_inproc:{r.Id}", r.SampleCode ?? $"LAB-IP-{r.Id:D4}", "LAB_IN_PROCESS", "Laboratory",
                UserName(r.ResponsibleUserId, r.CreatedBy, r.ResponsibleEmployee),
                r.SampleCode ?? r.ProductionReferenceNumber.ToString(), null, r.ProductionBatchNumber,
                r.ProductName, null, null, r.InspectionDecision, r.CreatedAt, attCount, "/laboratory"));
        }

        // 4. Laboratory Raw Material Reports (Historical)
        var labRaw = await _db.LaboratoryRawMaterialReports.AsNoTracking().ToListAsync(ct);
        foreach (var r in labRaw)
        {
            var attCount = CountDistinctNonEmpty(r.AttachmentPath, r.QuantityConfirmationPath);
            list.Add(MakeSummary($"lab_raw:{r.Id}", $"LAB-RAW-{r.Id:D4}", "LAB_RAW_LEGACY", "Laboratory",
                UserName(r.ResponsibleUserId, r.CreatedBy, r.ResponsibleEmployee, r.LabManagerName),
                r.SampleCode ?? (r.ProductionReferenceNumber > 0 ? r.ProductionReferenceNumber.ToString() : $"#{r.Id}"),
                r.PONumber, r.BatchNumber,
                !string.IsNullOrWhiteSpace(r.SampleName) ? r.SampleName : r.RawMaterialDescription,
                r.ReceivedQuantity > 0 ? r.ReceivedQuantity : null, r.Unit, r.ComplyStatus, r.CreatedAt, attCount, "/laboratory"));
        }

        // 5. Warehouse StorageOperations
        var opBatches = await _db.WarehouseBatches.AsNoTracking()
            .Where(b => b.StorageOperationId.HasValue)
            .Select(b => new { OpId = b.StorageOperationId!.Value, b.BatchNumber })
            .ToListAsync(ct);
        var batchesByOp = opBatches.GroupBy(x => x.OpId).ToDictionary(g => g.Key, g => g.Select(x => x.BatchNumber).ToList());

        var storageOps = await _db.StorageOperations.AsNoTracking()
            .Include(x => x.Items)
            .ToListAsync(ct);
        foreach (var op in storageOps)
        {
            var opType = (op.OperationType ?? "IMPORT").ToUpperInvariant() switch
            {
                "EXPORT" => "WH_EXPORT",
                "TRANSFER" => "WH_TRANSFER",
                _ => "WH_IMPORT"
            };
            var totalQty = op.Items.Sum(i => i.Quantity);
            if (totalQty <= 0 && op.InternalNetWeight.HasValue) totalQty = op.InternalNetWeight.Value;
            var matNames = string.Join("، ", op.Items.Select(i => i.MaterialName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());
            var attCount = CountDistinctNonEmpty(op.WeighbridgeAttachmentPath, op.QocAttachmentPath, op.DocumentAttachmentPath);
            var bList = batchesByOp.TryGetValue(op.Id, out var bl) ? bl : new List<string>();
            var route = opType == "WH_EXPORT" ? "/storage/export" : (opType == "WH_TRANSFER" ? "/storage/transfer" : "/storage/import");

            list.Add(MakeSummary($"stg_op:{op.Id}", $"WH-{op.OperationType?.ToUpperInvariant()}-{op.TransactionNumber:D4}", opType, "Warehouse",
                UserName(op.CreatedByUserId, op.CreatedBy, op.ResponsibleEmployee),
                op.QocShipmentReference ?? op.QocShipmentNumber ?? op.SampleCode ?? op.ManufactureNumber,
                op.SupplierShipmentSequence ?? op.QocShipmentReference,
                FormatBatchList(bList),
                matNames, totalQty > 0 ? totalQty : null, "كجم",
                op.ApprovalStatus, op.CreatedAt != default ? op.CreatedAt : op.TransactionDate, attCount, route));
        }

        // 6. Legacy StorageTransactions
        var stgTxs = await _db.StorageTransactions.AsNoTracking().ToListAsync(ct);
        foreach (var tx in stgTxs)
        {
            var qty = tx.IncomingQuantity > 0 ? tx.IncomingQuantity : tx.OutgoingQuantity;
            list.Add(MakeSummary($"stg_tx:{tx.Id}", $"WH-LEG-{tx.MovementNumber:D4}", "WH_LEGACY_TX", "Warehouse",
                UserName(tx.CreatedByUserId, tx.CreatedBy, tx.ReceivingEmployee),
                tx.PONumber ?? tx.ReferenceNumber.ToString(), null, null, tx.Material,
                qty > 0 ? qty : null, "كجم", tx.ApprovalStatus,
                tx.CreatedAt != default ? tx.CreatedAt : tx.TransactionDate,
                CountDistinctNonEmpty(tx.WeighbridgeAttachmentPath), "/storage"));
        }

        // 7. Warehouse Store Issues / Returns / Adjustments / Equipment Lending
        var issues = await _db.WarehouseStoreIssueRecords.AsNoTracking().ToListAsync(ct);
        foreach (var r in issues)
            list.Add(MakeSummary($"wh_issue:{r.Id}", $"WH-ISS-{r.Id:D4}", "WH_STORE_ISSUE", "Warehouse",
                UserName(r.IssuedByUserId, r.IssuedBy), $"STORE-{r.StoreType}", null, null, r.ItemNameSnapshot,
                r.QuantityIssued, r.UnitSnapshot, r.Status, r.IssuedAt != default ? r.IssuedAt : r.CreatedAt, 0, "/storage"));

        var returns = await _db.WarehouseStoreReturnRecords.AsNoTracking().Include(x => x.StoreItem).ToListAsync(ct);
        foreach (var r in returns)
            list.Add(MakeSummary($"wh_ret:{r.Id}", $"WH-RET-{r.Id:D4}", "WH_STORE_RETURN", "Warehouse",
                UserName(r.RecordedByUserId, r.RecordedBy), $"ISS-{r.IssueRecordId}", null, null, r.StoreItem?.ItemName,
                r.ReturnedQuantity, r.StoreItem?.Unit ?? "قطعة", "RETURNED", r.ReturnedAt != default ? r.ReturnedAt : r.CreatedAt, 0, "/storage"));

        var adjs = await _db.WarehouseStoreAdjustmentRecords.AsNoTracking().ToListAsync(ct);
        foreach (var r in adjs)
            list.Add(MakeSummary($"wh_adj:{r.Id}", $"WH-ADJ-{r.Id:D4}", "WH_STORE_ADJUST", "Warehouse",
                UserName(r.RecordedByUserId, r.RecordedBy), $"STORE-{r.StoreType}", null, null, r.ItemNameSnapshot,
                r.QuantityDelta, r.UnitSnapshot, "COMPLETED", r.AdjustmentAt != default ? r.AdjustmentAt : r.CreatedAt, 0, "/storage"));

        var lends = await _db.WarehouseEquipmentLendingRecords.AsNoTracking().Include(x => x.Equipment).ToListAsync(ct);
        foreach (var r in lends)
            list.Add(MakeSummary($"wh_lend:{r.Id}", $"WH-LND-{r.Id:D4}", "WH_EQUIP_LEND", "Warehouse",
                UserName(null, r.LentBy), null, null, null, r.Equipment?.EquipmentName,
                1, "معدة", r.ReturnedAt.HasValue ? "RETURNED" : "LENT", r.LentAt, 0, "/storage"));

        // 8. Production Orders
        var prodOrders = await _db.ProductionOrders.AsNoTracking().Include(x => x.Items).ToListAsync(ct);
        foreach (var o in prodOrders)
        {
            list.Add(MakeSummary($"prod_order:{o.Id}", o.OrderNumber, "PROD_ORDER", "Production",
                UserName(o.ResponsibleUserId, o.CreatedBy, o.LaboratoryManagerName, o.ResponsibleEmployee),
                o.ProductionReferenceNumber?.ToString() ?? o.OrderNumber, o.LinkedProductionProcessNumber,
                FormatBatchList(o.Items.Select(i => i.BatchNumber)),
                o.ProductName, o.RequestedQuantity, o.Unit, o.Status, o.CreatedAt,
                CountDistinctNonEmpty(o.AttachmentPath), "/production/orders"));
        }

        // 9. Production Processes (with deduplicated attachments + finished products' attachments)
        var prodProcs = await _db.ProductionProcesses.AsNoTracking()
            .Include(x => x.Materials)
            .Include(x => x.FinishedProducts)
            .Include(x => x.Attachments)
            .ToListAsync(ct);
        foreach (var p in prodProcs)
        {
            var attPaths = new List<string?> { p.IncomingWeighbridgePath };
            attPaths.AddRange(p.Attachments.Select(a => a.FilePath));
            attPaths.AddRange(p.FinishedProducts.Select(fp => fp.WeighbridgeAttachmentPath));
            var prodNames = string.Join("، ", p.FinishedProducts.Select(f => f.FinishedProductName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());

            list.Add(MakeSummary($"prod_proc:{p.Id}", p.ProcessNumber, "PROD_PROCESS", "Production",
                UserName(p.ResponsibleUserId, p.CreatedBy, p.ResponsibleEmployee),
                p.ProductionOrderNumber ?? p.ProcessNumber, null,
                FormatBatchList(p.Materials.Select(m => m.BatchNumber)),
                !string.IsNullOrWhiteSpace(prodNames) ? prodNames : null,
                p.TotalInputQuantity, p.Unit, p.Status, p.CreatedAt,
                CountDistinctNonEmpty(attPaths.ToArray()), "/production"));
        }

        // 10. Production Finished Products
        var prodFinAtts = await _db.ProductionAttachments.AsNoTracking()
            .Where(a => a.FinishedProductId.HasValue)
            .Select(a => new { FpId = a.FinishedProductId!.Value, a.FilePath })
            .ToListAsync(ct);
        var fpAttMap = prodFinAtts.GroupBy(x => x.FpId).ToDictionary(g => g.Key, g => g.Select(x => (string?)x.FilePath).ToList());

        var prodFin = await _db.ProductionFinishedProducts.AsNoTracking().ToListAsync(ct);
        foreach (var f in prodFin)
        {
            var paths = new List<string?> { f.WeighbridgeAttachmentPath };
            if (fpAttMap.TryGetValue(f.Id, out var extra)) paths.AddRange(extra);
            list.Add(MakeSummary($"prod_fin:{f.Id}", f.ManufactureNumber, "PROD_FINISHED", "Production",
                UserName(null, f.CreatedBy, f.LaboratoryCertifiedBy),
                f.ProductionOrderNumber ?? f.ManufactureNumber, f.ManufactureNumber, f.ManufactureNumber,
                f.FinishedProductName, f.ManufacturedQuantity, f.Unit, f.LaboratoryConformityStatus, f.CreatedAt,
                CountDistinctNonEmpty(paths.ToArray()), "/production"));
        }

        // 11. Production Outputs & Daily Submissions
        var prodOuts = await _db.ProductionOutputs.AsNoTracking().ToListAsync(ct);
        foreach (var o in prodOuts)
            list.Add(MakeSummary($"prod_out:{o.Id}", o.OutputNumber, "PROD_OUTPUT", "Production",
                UserName(o.ResponsibleUserId, o.CreatedBy, o.ResponsibleEmployee),
                o.ProductionReferenceNumber?.ToString() ?? o.OutputNumber, null, null, o.ProductName,
                o.Quantity, o.Unit, o.LaboratoryConformityStatus, o.CreatedAt,
                CountDistinctNonEmpty(o.AttachmentPath), "/production"));

        var dailySubs = await _db.DailyProductionSubmissions.AsNoTracking().Include(x => x.Details).ToListAsync(ct);
        foreach (var d in dailySubs)
            list.Add(MakeSummary($"prod_daily:{d.Id}", d.SubmissionNumber, "PROD_DAILY", "Production",
                UserName(d.EmployeeId, d.EmployeeName, d.CreatedBy),
                d.ProductionReferenceNumber?.ToString() ?? d.SubmissionNumber, null, null,
                string.Join("، ", d.Details.Select(x => x.ProductName).Distinct()),
                d.NetProductionQuantity, "كجم", d.Status, d.CreatedAt, 0, "/production"));

        // 12. Transportation
        var transRows = await _db.Transportations.AsNoTracking().ToListAsync(ct);
        foreach (var t in transRows)
        {
            var qty = t.NetWeight > 0 ? t.NetWeight : (t.InternalWeight > 0 ? t.InternalWeight : t.ExternalNetWeight);
            var attCount = CountDistinctNonEmpty(t.InvoiceAttachmentPath, t.WeighbridgeAttachmentPath, t.DailySupplyAttachmentPath, t.BillOfLadingAttachmentPath);
            list.Add(MakeSummary($"trans:{t.Id}", $"TR-{t.TransactionNumber:D4}", "TRANSPORTATION", "Transportation",
                UserName(t.SubmittedByUserId, t.SubmittedBy, t.ShippingResponsible),
                t.PONumber, t.ExportTransactionNumber ?? t.SampleCode, t.BatchNumber, t.MaterialType,
                qty > 0 ? qty : null, "كجم", t.ApprovalStatus,
                t.DateOfSubmit != default ? t.DateOfSubmit : t.TransactionDate, attCount, "/transportation"));
        }

        // 13. Finance
        var pos = await _db.PurchaseOrders.AsNoTracking().ToListAsync(ct);
        foreach (var po in pos)
            list.Add(MakeSummary($"po:{po.Id}", po.PONumber, "PURCHASE_ORDER", "Finance",
                po.PaymentStatusUpdatedBy ?? "—", po.PONumber, null, null, po.MaterialName,
                po.Quantity, po.Unit, po.Status, po.CreatedAt != default ? po.CreatedAt : po.OrderDate, 0, "/finance"));

        var expenses = await _db.Expenses.AsNoTracking().ToListAsync(ct);
        foreach (var e in expenses)
            list.Add(MakeSummary($"exp:{e.Id}", $"EXP-{e.Id:D4}", "EXPENSE", "Finance",
                UserName(e.CreatedByUserId, e.CreatedBy), e.ReferenceNumber, null, null, e.Title,
                e.Amount, "ج.م", "RECORDED", e.CreatedAt != default ? e.CreatedAt : e.ExpenseDate, 0, "/finance"));

        var banks = await _db.BankTransactions.AsNoTracking().ToListAsync(ct);
        foreach (var b in banks)
            list.Add(MakeSummary($"bank:{b.Id}", $"BNK-{b.Id:D4}", "BANK_TX", "Finance",
                UserName(b.CreatedByUserId, b.CreatedBy), b.ReferenceNumber, null, null, b.Description,
                b.Amount, "ج.م", b.Direction, b.CreatedAt != default ? b.CreatedAt : b.TransactionDate, 0, "/finance"));

        var pays = await _db.FinancePayments.AsNoTracking().ToListAsync(ct);
        foreach (var p in pays)
            list.Add(MakeSummary($"pay:{p.Id}", $"PAY-{p.Id:D4}", "FIN_PAYMENT", "Finance",
                UserName(null, p.PaidBy), p.ReferenceNumber ?? p.PONumber, null, null, $"دفعة لأمر شراء {p.PONumber}",
                p.Amount, "ج.م", "PAID", p.CreatedAt != default ? p.CreatedAt : p.PaymentDate, 0, "/finance"));

        var custodies = await _db.CustodyTransactions.AsNoTracking().ToListAsync(ct);
        foreach (var c in custodies)
            list.Add(MakeSummary($"custody:{c.Id}", $"CST-{c.Id:D4}", "CUSTODY_TX", "Finance",
                UserName(c.CreatedByUserId, c.CreatedBy), c.RecipientNumber, null, null, c.Description,
                c.Amount, c.Currency, "RECORDED", c.CreatedAt != default ? c.CreatedAt : c.TransactionDateTime, 0, "/finance"));

        var invs = await _db.Invoices.AsNoTracking().ToListAsync(ct);
        foreach (var inv in invs)
            list.Add(MakeSummary($"inv:{inv.Id}", inv.InvoiceNumber, "INVOICE", "Finance",
                UserName(null, inv.PriceChangedBy), inv.PONumber ?? inv.InvoiceNumber, null, null, inv.MaterialName ?? inv.CompanyName,
                inv.TotalAmount, "ج.م", inv.Status, inv.InvoiceDate, 0, "/finance"));

        // 14. Coordination Tasks
        var coordAttCounts = await _db.ChatAttachments.AsNoTracking()
            .Join(_db.ChatMessages.AsNoTracking().Where(m => m.CoordinationTaskId.HasValue),
                a => a.MessageId, m => m.Id, (a, m) => new { TaskId = m.CoordinationTaskId!.Value, a.FilePath })
            .GroupBy(x => x.TaskId)
            .ToDictionaryAsync(g => g.Key, g => g.Select(x => x.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Count(), ct);

        var coords = await _db.CoordinationTasks.AsNoTracking().ToListAsync(ct);
        foreach (var ctRow in coords)
            list.Add(MakeSummary($"coord:{ctRow.Id}", ctRow.TaskNumber, "COORD_TASK", "Coordination",
                UserName(ctRow.EmployeeUserId, ctRow.EmployeeName, ctRow.CoordinatorName),
                ctRow.TaskNumber, null, null, ctRow.Title, null, null, ctRow.Status, ctRow.SubmissionDate,
                coordAttCounts.TryGetValue(ctRow.Id, out var cc) ? cc : 0, "/coordination"));

        // 15. Attendance Submissions
        var attSubs = await _db.AttendanceSubmissions.AsNoTracking().Include(x => x.Attachments).ToListAsync(ct);
        foreach (var sub in attSubs)
            list.Add(MakeSummary($"att:{sub.Id}", $"ATT-{sub.Id:D4}", "ATTENDANCE", "Attendance",
                UserName(sub.SubmittedByUserId, sub.SubmittedBy), sub.AttendanceDate.ToString("yyyy-MM-dd"), null, null,
                $"كشف حضور {sub.AttendanceDate:yyyy-MM-dd}", sub.PresentCount, "موظف", sub.ApprovalStatus,
                sub.SubmittedAt, CountDistinctNonEmpty(sub.Attachments.Select(a => !string.IsNullOrWhiteSpace(a.FilePath) ? a.FilePath : a.FileName).ToArray()), "/attendance"));

        // 16. Management
        var mgmts = await _db.Management.AsNoTracking().ToListAsync(ct);
        foreach (var m in mgmts)
            list.Add(MakeSummary($"mgmt:{m.TransactionNumber}", m.TransactionNumber, "MGMT_RECORD", "Management",
                "—", m.PO ?? m.TransactionNumber, null, null, m.MaterialType, m.TotalReceivedAmount, "كجم", m.DeliveryStatus, m.Date, 0, "/management"));

        return list;
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private static ItTransactionSummaryDto MakeSummary(
        string key, string txId, string txType, string dept, string employee,
        string? refNum, string? shipNum, string? batchNum, string? material,
        decimal? qty, string? unit, string? status, DateTime createdAt, int attCount, string? route)
    {
        var st = string.IsNullOrWhiteSpace(status) ? "RECORDED" : status.Trim();
        return new ItTransactionSummaryDto
        {
            Key = key,
            TransactionId = txId,
            TransactionType = txType,
            TransactionTypeAr = TypeAr.TryGetValue(txType, out var tAr) ? tAr : txType,
            Department = dept,
            DepartmentAr = DeptAr.TryGetValue(dept, out var dAr) ? dAr : dept,
            Employee = string.IsNullOrWhiteSpace(employee) ? "—" : employee.Trim(),
            ReferenceNumber = NullIfEmpty(refNum),
            ShipmentNumber = NullIfEmpty(shipNum),
            BatchNumber = NullIfEmpty(batchNum),
            MaterialOrProduct = NullIfEmpty(material),
            Quantity = qty,
            Unit = qty.HasValue ? unit : null,
            Status = st,
            StatusAr = TranslateStatus(st),
            CreatedAt = createdAt,
            AttachmentsCount = attCount,
            SourceRoute = route
        };
    }

    private static ItTransactionDetailDto CreateDetail(
        string key, string txId, string txType, string dept, string employee,
        string? refNum, string? shipNum, string? batchNum, string? material,
        decimal? qty, string? unit, string? status, DateTime createdAt, DateTime? updatedAt, string? notes, string? route)
    {
        var s = MakeSummary(key, txId, txType, dept, employee, refNum, shipNum, batchNum, material, qty, unit, status, createdAt, 0, route);
        return new ItTransactionDetailDto
        {
            Key = s.Key,
            TransactionId = s.TransactionId,
            TransactionType = s.TransactionType,
            TransactionTypeAr = s.TransactionTypeAr,
            Department = s.Department,
            DepartmentAr = s.DepartmentAr,
            Employee = s.Employee,
            ReferenceNumber = s.ReferenceNumber,
            ShipmentNumber = s.ShipmentNumber,
            BatchNumber = s.BatchNumber,
            MaterialOrProduct = s.MaterialOrProduct,
            Quantity = s.Quantity,
            Unit = s.Unit,
            Status = s.Status,
            StatusAr = s.StatusAr,
            CreatedAt = s.CreatedAt,
            UpdatedAt = updatedAt,
            Notes = NullIfEmpty(notes),
            SourceRoute = s.SourceRoute
        };
    }

    private static void AddField(ItTransactionDetailDto dto, string label, string? value, bool mono = false)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        dto.Fields.Add(new ItTransactionFieldDto { Label = label, Value = value.Trim(), IsMonospace = mono });
    }

    private static void FinalizeAttachments(ItTransactionDetailDto dto)
    {
        dto.AttachmentsCount = dto.Attachments.Count;
    }

    private void TryAddAtt(
        List<ItTransactionAttachmentDto> list,
        HashSet<string> seenPaths,
        string tableKey, string idStr, string slot,
        string department, string sourceLabel,
        string? storedPath, string? fileName, string? explicitMime, long dbSize,
        string uploadedBy, DateTime? uploadedAt, string defaultSubfolder)
    {
        if (string.IsNullOrWhiteSpace(storedPath) && string.IsNullOrWhiteSpace(fileName))
            return;

        var dedupToken = !string.IsNullOrWhiteSpace(storedPath)
            ? storedPath.Trim().Replace('\\', '/').ToLowerInvariant()
            : $"{tableKey}:{idStr}:{slot}";

        var diskPath = ResolveDiskPath(storedPath, defaultSubfolder);
        var fileAvailable = !string.IsNullOrWhiteSpace(diskPath) && File.Exists(diskPath);
        if (fileAvailable && diskPath != null)
        {
            dedupToken = diskPath.ToLowerInvariant();
        }

        if (!seenPaths.Add(dedupToken))
            return;

        DescribeFormat(storedPath, fileName, explicitMime, out var normalizedType, out var contentType, out var isPreviewable);
        var displayName = !string.IsNullOrWhiteSpace(fileName)
            ? Path.GetFileName(fileName.Trim())
            : Path.GetFileName((storedPath ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(displayName))
            displayName = $"attachment.{normalizedType.ToLowerInvariant()}";

        long size = dbSize;
        if (size <= 0 && fileAvailable && diskPath != null)
        {
            try { size = new FileInfo(diskPath).Length; } catch { }
        }

        var attKey = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes($"{tableKey}|{idStr}|{slot}"));
        list.Add(new ItTransactionAttachmentDto
        {
            Key = attKey,
            FileName = displayName,
            FileType = normalizedType,
            ContentType = contentType,
            IsPreviewable = isPreviewable,
            FileSizeBytes = size,
            UploadedBy = string.IsNullOrWhiteSpace(uploadedBy) ? "غير مسجل" : uploadedBy.Trim(),
            UploadedAt = uploadedAt,
            Department = department,
            DepartmentAr = DeptAr.TryGetValue(department, out var dAr) ? dAr : department,
            SourceLabel = sourceLabel,
            FileAvailable = fileAvailable,
            PreviewUrl = $"/api/it-admin/transactions/attachments/{attKey}/preview",
            DownloadUrl = $"/api/it-admin/transactions/attachments/{attKey}/download"
        });
    }

    private string? ResolveDiskPath(string? storedPath, string defaultSubfolder)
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

    private static void DescribeFormat(
        string? storedPath, string? fileName, string? explicitMime,
        out string normalizedType, out string contentType, out bool isPreviewable)
    {
        var ext = Path.GetExtension(storedPath ?? string.Empty).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext))
            ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();

        switch (ext)
        {
            case ".pdf":
                normalizedType = "PDF"; contentType = "application/pdf"; isPreviewable = true; return;
            case ".jpg":
                normalizedType = "JPG"; contentType = "image/jpeg"; isPreviewable = true; return;
            case ".jpeg":
                normalizedType = "JPEG"; contentType = "image/jpeg"; isPreviewable = true; return;
            case ".png":
                normalizedType = "PNG"; contentType = "image/png"; isPreviewable = true; return;
        }

        var mime = (explicitMime ?? string.Empty).Trim().ToLowerInvariant();
        if (mime == "application/pdf" || mime == "pdf")
        {
            normalizedType = "PDF"; contentType = "application/pdf"; isPreviewable = true; return;
        }
        if (mime == "image/jpeg" || mime == "image/jpg" || mime == "jpeg" || mime == "jpg")
        {
            normalizedType = "JPG"; contentType = "image/jpeg"; isPreviewable = true; return;
        }
        if (mime == "image/png" || mime == "png")
        {
            normalizedType = "PNG"; contentType = "image/png"; isPreviewable = true; return;
        }

        normalizedType = string.IsNullOrEmpty(ext) ? "FILE" : ext.TrimStart('.').ToUpperInvariant();
        contentType = !string.IsNullOrWhiteSpace(explicitMime) && explicitMime.Contains('/')
            ? explicitMime.Trim()
            : "application/octet-stream";
        isPreviewable = false;
    }

    private static int CountDistinctNonEmpty(params string?[] paths) =>
        paths.Where(p => !string.IsNullOrWhiteSpace(p))
             .Select(p => p!.Trim().Replace('\\', '/').ToLowerInvariant())
             .Distinct()
             .Count();

    private static string? FormatBatchList(IEnumerable<string?> batches)
    {
        var distinct = batches.Where(b => !string.IsNullOrWhiteSpace(b)).Select(b => b!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return distinct.Count == 0 ? null : string.Join(", ", distinct);
    }

    private static string TranslateStatus(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        return s.Trim().ToUpperInvariant() switch
        {
            "APPROVED" => "معتمد",
            "REJECTED" => "مرفوض",
            "PENDING" or "PENDING_INSPECTION" => "قيد الانتظار",
            "COMPLETED" => "مكتمل",
            "IN_PROGRESS" or "INSPECTION_IN_PROGRESS" => "جاري التنفيذ",
            "AWAITING_INSPECTION" or "AWAITING_QOC_INSPECTION" => "بانتظار الفحص",
            "AVAILABLE_FOR_IMPORT" => "متاح للاستيراد",
            "PARTIALLY_IMPORTED" => "مستورد جزئياً",
            "FULLY_IMPORTED" => "مستورد بالكامل",
            "ALL_BATCHES_REJECTED" => "جميع الدفعات مرفوضة",
            "ACCEPTED" => "مقبول",
            "CONFORMS" or "COMPLY" or "MEETS_REQUIREMENTS" => "مطابق",
            "NON_CONFORMING" or "DOES_NOT_MEET" => "غير مطابق",
            "DRAFT" => "مسودة",
            "ISSUED" => "صادر",
            "PAID" => "مدفوع",
            "RECORDED" => "مسجل",
            "RETURNED" => "مرتجع",
            "LENT" => "معار",
            "SUBMITTED" => "مقدم",
            "IN" => "وارد",
            "OUT" => "منصرف",
            "نشط" or "مكتمل" => s,
            _ => s
        };
    }

    private static string? TranslateMaterialType(string? mt) =>
        (mt ?? "").Trim().ToUpperInvariant() switch
        {
            "MECHANICAL" => "ميكانيكي",
            "CHEMICAL" => "كيميائي",
            "FINAL_PRODUCT" => "منتج نهائي",
            "" => null,
            _ => mt
        };

    private static string FormatDt(DateTime dt) => dt.ToString("yyyy-MM-dd HH:mm");
    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static bool IsAll(string? v) => string.IsNullOrWhiteSpace(v) || v.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase);
    private static bool ContainsCI(string? src, string needle) =>
        !string.IsNullOrEmpty(src) && src.Contains(needle, StringComparison.OrdinalIgnoreCase);

    private static bool TryParseTxKey(string? key, out string kind, out string idStr)
    {
        kind = string.Empty;
        idStr = string.Empty;
        if (string.IsNullOrWhiteSpace(key)) return false;
        var decoded = Uri.UnescapeDataString(key.Trim());
        var idx = decoded.IndexOf(':');
        if (idx <= 0 || idx >= decoded.Length - 1) return false;
        kind = decoded[..idx].ToLowerInvariant();
        idStr = decoded[(idx + 1)..];
        return !string.IsNullOrWhiteSpace(kind) && !string.IsNullOrWhiteSpace(idStr);
    }

    private static bool TryDecodeAttKey(string? key, out string tableKey, out string idStr, out string slot)
    {
        tableKey = string.Empty;
        idStr = string.Empty;
        slot = string.Empty;
        if (string.IsNullOrWhiteSpace(key)) return false;
        try
        {
            var raw = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(key.Trim()));
            var parts = raw.Split('|');
            if (parts.Length != 3) return false;
            tableKey = parts[0];
            idStr = parts[1];
            slot = parts[2];
            return !string.IsNullOrWhiteSpace(tableKey) && !string.IsNullOrWhiteSpace(idStr);
        }
        catch { return false; }
    }
}
