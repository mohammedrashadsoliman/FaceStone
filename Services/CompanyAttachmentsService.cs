using System.Data;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Services;

public class CompanyAttachmentsService : ICompanyAttachmentsService
{
    private readonly FaceStoneDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CompanyAttachmentsService> _logger;

    private static readonly Dictionary<string, string> DepartmentArabicLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Laboratory"] = "المعمل ومراقبة الجودة",
        ["Production"] = "الإنتاج والتشغيل",
        ["Warehouse"] = "المستودعات والمخازن",
        ["Transportation"] = "النقل واللوجستيات",
        ["Attendance"] = "الحضور والانصراف",
        ["Coordination"] = "التنسيق والمتابعة",
        ["Chat"] = "المحادثات الداخلية",
        ["Finance"] = "المالية والمحاسبة"
    };

    private static readonly Dictionary<string, string> SourceTypeArabicLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LabRawReport"] = "تقرير فحص خامة (المعمل)",
        ["LabRawQtyConfirm"] = "مستند تأكيد كمية (المعمل)",
        ["LabInProcess"] = "فحص تشغيل أثناء الإنتاج (المعمل)",
        ["LabCertificate"] = "شهادة مطابقة نهائية (المعمل)",
        ["ProductionOrder"] = "أمر إنتاج",
        ["ProductionProcessDaily"] = "يومية الإنتاج (عملية إنتاج)",
        ["ProductionFinishedWeighbridge"] = "ميزان بسكول المنتج النهائي",
        ["ProductionOutput"] = "تقرير مخرجات الإنتاج",
        ["StorageWeighbridge"] = "إيصال ميزان (المستودع)",
        ["StorageQoc"] = "تقرير QOC (المستودع)",
        ["StorageDocument"] = "مستند تشغيلي (المستودع)",
        ["StorageLegacyWeighbridge"] = "حركة مستودع (تاريخية)",
        ["TransportInvoice"] = "فاتورة شحن (النقل)",
        ["TransportWeighbridge"] = "إيصال ميزان (النقل)",
        ["TransportDailySupply"] = "يومية التوريد (النقل)",
        ["TransportBillOfLading"] = "بوليصة الشحن (النقل)",
        ["AttendanceSheet"] = "مرفق كشف حضور وانصراف",
        ["ChatAttachment"] = "مرفق محادثة داخلية",
        ["CoordinationAttachment"] = "مرفق مهمة تنسيق",
        ["FinanceInvoice"] = "مستند معاملة مالية"
    };

    public CompanyAttachmentsService(
        FaceStoneDbContext db,
        IWebHostEnvironment env,
        ILogger<CompanyAttachmentsService> logger)
    {
        _db = db;
        _env = env;
        _logger = logger;
    }

    public async Task<CompanyAttachmentListResponseDto> GetAttachmentsAsync(
        CompanyAttachmentFilterDto filter,
        CancellationToken ct = default)
    {
        var all = await CollectAllCompanyAttachmentsAsync(ct);

        var overallTotal = all.Count;

        var fileTypeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["PDF"] = all.Count(x => x.FileType == "PDF"),
            ["JPEG"] = all.Count(x => x.FileType == "JPEG"),
            ["JPG"] = all.Count(x => x.FileType == "JPG")
        };

        var deptOptions = all
            .GroupBy(x => x.Department)
            .Select(g => new CompanyAttachmentFilterOptionDto
            {
                Value = g.Key,
                LabelAr = g.First().DepartmentAr,
                Count = g.Count()
            })
            .OrderByDescending(d => d.Count)
            .ThenBy(d => d.LabelAr)
            .ToList();

        var sourceOptions = all
            .GroupBy(x => x.SourceType)
            .Select(g => new CompanyAttachmentFilterOptionDto
            {
                Value = g.Key,
                LabelAr = g.First().SourceTypeAr,
                Count = g.Count()
            })
            .OrderByDescending(s => s.Count)
            .ThenBy(s => s.LabelAr)
            .ToList();

        IEnumerable<CompanyAttachmentItemDto> query = all;

        if (!string.IsNullOrWhiteSpace(filter.Department) &&
            !filter.Department.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var dept = filter.Department.Trim();
            query = query.Where(x => x.Department.Equals(dept, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filter.FileType) &&
            !filter.FileType.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var ft = filter.FileType.Trim();
            query = query.Where(x => x.FileType.Equals(ft, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filter.SourceType) &&
            !filter.SourceType.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = filter.SourceType.Trim();
            query = query.Where(x => x.SourceType.Equals(st, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.DateFrom.HasValue)
        {
            var fromDate = filter.DateFrom.Value.Date;
            query = query.Where(x => x.UploadedAt.HasValue && x.UploadedAt.Value.Date >= fromDate);
        }

        if (filter.DateTo.HasValue)
        {
            var toEnd = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.UploadedAt.HasValue && x.UploadedAt.Value < toEnd);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            query = query.Where(x =>
                (!string.IsNullOrEmpty(x.FileName) && x.FileName.Contains(s, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.UploadedBy) && x.UploadedBy.Contains(s, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.SourceRecordLabel) && x.SourceRecordLabel.Contains(s, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.SourceTypeAr) && x.SourceTypeAr.Contains(s, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.DepartmentAr) && x.DepartmentAr.Contains(s, StringComparison.OrdinalIgnoreCase)));
        }

        var filtered = query
            .OrderByDescending(x => x.UploadedAt ?? DateTime.MinValue)
            .ThenByDescending(x => x.RecordId ?? 0)
            .ToList();

        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 25 : filter.PageSize, 1, 100);
        var totalCount = filtered.Count;
        var totalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize);
        var page = Math.Clamp(filter.Page <= 0 ? 1 : filter.Page, 1, totalPages);

        var items = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new CompanyAttachmentListResponseDto
        {
            TotalCount = totalCount,
            OverallTotalCount = overallTotal,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            FileTypeCounts = fileTypeCounts,
            AvailableDepartments = deptOptions,
            AvailableSourceTypes = sourceOptions,
            Items = items
        };
    }

    public async Task<ResolvedCompanyAttachmentFile?> ResolveAttachmentAsync(
        string key,
        CancellationToken ct = default)
    {
        if (!TryDecodeKey(key, out var tableKey, out var idStr, out var slot))
        {
            return null;
        }

        string? storedPath = null;
        string? origName = null;
        string? explicitMime = null;
        string defaultSubfolder = string.Empty;

        switch (tableKey)
        {
            case "lab_raw":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.LaboratoryRawMaterialReports.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new
                    {
                        x.AttachmentPath,
                        x.AttachmentFileName,
                        x.AttachmentFileType,
                        x.QuantityConfirmationPath,
                        x.QuantityConfirmationFileName,
                        x.QuantityConfirmationFileType
                    })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "laboratory";
                if (slot == "qty")
                {
                    storedPath = row.QuantityConfirmationPath;
                    origName = row.QuantityConfirmationFileName;
                    explicitMime = row.QuantityConfirmationFileType;
                }
                else
                {
                    storedPath = row.AttachmentPath;
                    origName = row.AttachmentFileName;
                    explicitMime = row.AttachmentFileType;
                }
                break;
            }
            case "lab_inproc":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.LaboratoryInProcessReports.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "laboratory";
                storedPath = row.AttachmentPath;
                origName = row.AttachmentFileName;
                explicitMime = row.AttachmentFileType;
                break;
            }
            case "lab_cert":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.LaboratoryFinalConformityCertificates.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "laboratory";
                storedPath = row.AttachmentPath;
                origName = row.AttachmentFileName;
                explicitMime = row.AttachmentFileType;
                break;
            }
            case "prod_order":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.ProductionOrders.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "production";
                storedPath = row.AttachmentPath;
                origName = row.AttachmentFileName;
                explicitMime = row.AttachmentFileType;
                break;
            }
            case "prod_att":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.ProductionAttachments.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.FilePath, x.FileName, x.FileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "production";
                storedPath = row.FilePath;
                origName = row.FileName;
                explicitMime = row.FileType;
                break;
            }
            case "prod_proc":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.ProductionProcesses.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.IncomingWeighbridgePath, x.IncomingWeighbridgeFileName, x.IncomingWeighbridgeFileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "production";
                storedPath = row.IncomingWeighbridgePath;
                origName = row.IncomingWeighbridgeFileName;
                explicitMime = row.IncomingWeighbridgeFileType;
                break;
            }
            case "prod_fin":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.ProductionFinishedProducts.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.WeighbridgeAttachmentPath, x.WeighbridgeFileName, x.WeighbridgeFileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "production";
                storedPath = row.WeighbridgeAttachmentPath;
                origName = row.WeighbridgeFileName;
                explicitMime = row.WeighbridgeFileType;
                break;
            }
            case "prod_out":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.ProductionOutputs.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.AttachmentPath, x.AttachmentFileName, x.AttachmentFileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "production";
                storedPath = row.AttachmentPath;
                origName = row.AttachmentFileName;
                explicitMime = row.AttachmentFileType;
                break;
            }
            case "stg_op":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.StorageOperations.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new
                    {
                        x.WeighbridgeAttachmentPath,
                        x.WeighbridgeFileName,
                        x.WeighbridgeFileType,
                        x.QocAttachmentPath,
                        x.QocFileName,
                        x.QocFileType,
                        x.DocumentAttachmentPath,
                        x.DocumentFileName,
                        x.DocumentFileType
                    })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "storage";
                if (slot == "qoc")
                {
                    storedPath = row.QocAttachmentPath;
                    origName = row.QocFileName;
                    explicitMime = row.QocFileType;
                }
                else if (slot == "doc")
                {
                    storedPath = row.DocumentAttachmentPath;
                    origName = row.DocumentFileName;
                    explicitMime = row.DocumentFileType;
                }
                else
                {
                    storedPath = row.WeighbridgeAttachmentPath;
                    origName = row.WeighbridgeFileName;
                    explicitMime = row.WeighbridgeFileType;
                }
                break;
            }
            case "stg_tx":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.StorageTransactions.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.WeighbridgeAttachmentPath, x.WeighbridgeFileName, x.WeighbridgeFileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "storage";
                storedPath = row.WeighbridgeAttachmentPath;
                origName = row.WeighbridgeFileName;
                explicitMime = row.WeighbridgeFileType;
                break;
            }
            case "trans":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.Transportations.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new
                    {
                        x.InvoiceAttachmentPath,
                        x.InvoiceFileName,
                        x.InvoiceFileType,
                        x.WeighbridgeAttachmentPath,
                        x.WeighbridgeFileName,
                        x.WeighbridgeFileType,
                        x.DailySupplyAttachmentPath,
                        x.DailySupplyFileName,
                        x.DailySupplyFileType,
                        x.BillOfLadingAttachmentPath,
                        x.BillOfLadingFileName,
                        x.BillOfLadingFileType
                    })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "transportation";
                switch (slot)
                {
                    case "inv":
                        storedPath = row.InvoiceAttachmentPath;
                        origName = row.InvoiceFileName;
                        explicitMime = row.InvoiceFileType;
                        break;
                    case "wb":
                        storedPath = row.WeighbridgeAttachmentPath;
                        origName = row.WeighbridgeFileName;
                        explicitMime = row.WeighbridgeFileType;
                        break;
                    case "daily":
                        storedPath = row.DailySupplyAttachmentPath;
                        origName = row.DailySupplyFileName;
                        explicitMime = row.DailySupplyFileType;
                        break;
                    case "bol":
                        storedPath = row.BillOfLadingAttachmentPath;
                        origName = row.BillOfLadingFileName;
                        explicitMime = row.BillOfLadingFileType;
                        break;
                    default:
                        return null;
                }
                break;
            }
            case "att_sub":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var row = await _db.AttendanceAttachments.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => new { x.FilePath, x.OriginalFileName, x.FileName, x.FileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "attendance";
                storedPath = !string.IsNullOrWhiteSpace(row.FilePath) ? row.FilePath : row.FileName;
                origName = !string.IsNullOrWhiteSpace(row.OriginalFileName) ? row.OriginalFileName : row.FileName;
                explicitMime = row.FileType;
                break;
            }
            case "chat_att":
            {
                if (!Guid.TryParse(idStr, out var guidId)) return null;
                var row = await _db.ChatAttachments.AsNoTracking()
                    .Where(x => x.Id == guidId)
                    .Select(x => new { x.FilePath, x.FileName, x.FileType })
                    .FirstOrDefaultAsync(ct);
                if (row == null) return null;
                defaultSubfolder = "chat";
                storedPath = row.FilePath;
                origName = row.FileName;
                explicitMime = row.FileType;
                break;
            }
            case "fin_tx":
            {
                if (!int.TryParse(idStr, out var id)) return null;
                var finRow = await ResolveLegacyFinanceTransactionFileAsync(id, ct);
                if (finRow == null) return null;
                defaultSubfolder = "finance";
                storedPath = finRow.Value.Path;
                origName = finRow.Value.FileName;
                explicitMime = finRow.Value.FileType;
                break;
            }
            default:
                return null;
        }

        if (!TryNormalizeSupportedFormat(storedPath, origName, explicitMime, out _, out var mimeType))
        {
            return null;
        }

        var diskPath = ResolveDiskPath(storedPath, defaultSubfolder);
        if (string.IsNullOrWhiteSpace(diskPath) || !File.Exists(diskPath))
        {
            return null;
        }

        var safeName = !string.IsNullOrWhiteSpace(origName)
            ? Path.GetFileName(origName.Trim())
            : Path.GetFileName(diskPath);

        if (string.IsNullOrWhiteSpace(Path.GetExtension(safeName)))
        {
            safeName += Path.GetExtension(diskPath);
        }

        return new ResolvedCompanyAttachmentFile
        {
            DiskPath = diskPath,
            OriginalFileName = safeName,
            ContentType = mimeType
        };
    }

    private async Task<List<CompanyAttachmentItemDto>> CollectAllCompanyAttachmentsAsync(CancellationToken ct)
    {
        var results = new List<CompanyAttachmentItemDto>();
        var usersById = await _db.Users.AsNoTracking()
            .ToDictionaryAsync(u => u.Id, u => u, ct);

        string ResolveUserName(Guid? userId, params string?[] fallbacks)
        {
            foreach (var fb in fallbacks)
            {
                if (!string.IsNullOrWhiteSpace(fb))
                    return fb.Trim();
            }
            if (userId.HasValue && usersById.TryGetValue(userId.Value, out var user) && !string.IsNullOrWhiteSpace(user.FullName))
            {
                return user.FullName;
            }
            return string.Empty;
        }

        // 1. Laboratory Raw Material Reports (2 attachment slots)
        var labRawRows = await _db.LaboratoryRawMaterialReports.AsNoTracking()
            .Where(x => (x.AttachmentPath != null && x.AttachmentPath != "") ||
                        (x.QuantityConfirmationPath != null && x.QuantityConfirmationPath != ""))
            .Select(x => new
            {
                x.Id,
                x.ProductionReferenceNumber,
                x.SampleCode,
                x.SampleName,
                x.RawMaterialDescription,
                x.AttachmentPath,
                x.AttachmentFileName,
                x.AttachmentFileType,
                x.AttachmentFileSize,
                x.QuantityConfirmationPath,
                x.QuantityConfirmationFileName,
                x.QuantityConfirmationFileType,
                x.QuantityConfirmationFileSize,
                x.ResponsibleUserId,
                x.ResponsibleEmployee,
                x.CreatedBy,
                x.CreatedAt,
                x.AnalysisDateTime
            })
            .ToListAsync(ct);

        foreach (var r in labRawRows)
        {
            var uploader = ResolveUserName(r.ResponsibleUserId, r.CreatedBy, r.ResponsibleEmployee);
            var uploadedAt = r.CreatedAt != default ? r.CreatedAt : r.AnalysisDateTime;
            var labelSuffix = !string.IsNullOrWhiteSpace(r.SampleCode)
                ? r.SampleCode
                : (r.ProductionReferenceNumber > 0 ? $"مرجع {r.ProductionReferenceNumber}" : $"#{r.Id}");
            var matName = !string.IsNullOrWhiteSpace(r.SampleName) ? r.SampleName : r.RawMaterialDescription;
            var sourceLabel = string.IsNullOrWhiteSpace(matName)
                ? $"تقرير فحص خامة ({labelSuffix})"
                : $"تقرير فحص خامة ({labelSuffix}) — {matName}";

            TryAddAttachment(results,
                tableKey: "lab_raw", idStr: r.Id.ToString(), slot: "main", intId: r.Id, guidId: null,
                department: "Laboratory", sourceType: "LabRawReport",
                sourceRecordLabel: sourceLabel, sourceRoute: "/laboratory",
                storedPath: r.AttachmentPath, fileName: r.AttachmentFileName,
                explicitMime: r.AttachmentFileType, dbSize: r.AttachmentFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "laboratory");

            TryAddAttachment(results,
                tableKey: "lab_raw", idStr: r.Id.ToString(), slot: "qty", intId: r.Id, guidId: null,
                department: "Laboratory", sourceType: "LabRawQtyConfirm",
                sourceRecordLabel: $"تأكيد كمية ({labelSuffix})", sourceRoute: "/laboratory",
                storedPath: r.QuantityConfirmationPath, fileName: r.QuantityConfirmationFileName,
                explicitMime: r.QuantityConfirmationFileType, dbSize: r.QuantityConfirmationFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "laboratory",
                metadataNote: "يشترك في اسم الرافع والتاريخ مع سجل فحص الخامة الأصلي");
        }

        // 2. Laboratory In-Process Reports
        var labInProcRows = await _db.LaboratoryInProcessReports.AsNoTracking()
            .Where(x => x.AttachmentPath != null && x.AttachmentPath != "")
            .Select(x => new
            {
                x.Id,
                x.ProductionReferenceNumber,
                x.SampleCode,
                x.ProductName,
                x.AttachmentPath,
                x.AttachmentFileName,
                x.AttachmentFileType,
                x.AttachmentFileSize,
                x.ResponsibleUserId,
                x.ResponsibleEmployee,
                x.CreatedBy,
                x.CreatedAt,
                x.TestDateTime
            })
            .ToListAsync(ct);

        foreach (var r in labInProcRows)
        {
            var uploader = ResolveUserName(r.ResponsibleUserId, r.CreatedBy, r.ResponsibleEmployee);
            var uploadedAt = r.CreatedAt != default ? r.CreatedAt : r.TestDateTime;
            var refTag = !string.IsNullOrWhiteSpace(r.SampleCode) ? r.SampleCode : r.ProductionReferenceNumber.ToString();
            TryAddAttachment(results,
                tableKey: "lab_inproc", idStr: r.Id.ToString(), slot: "main", intId: r.Id, guidId: null,
                department: "Laboratory", sourceType: "LabInProcess",
                sourceRecordLabel: $"فحص تشغيل ({refTag}) — {r.ProductName}", sourceRoute: "/laboratory",
                storedPath: r.AttachmentPath, fileName: r.AttachmentFileName,
                explicitMime: r.AttachmentFileType, dbSize: r.AttachmentFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "laboratory");
        }

        // 3. Laboratory Final Conformity Certificates
        var labCertRows = await _db.LaboratoryFinalConformityCertificates.AsNoTracking()
            .Where(x => x.AttachmentPath != null && x.AttachmentPath != "")
            .Select(x => new
            {
                x.Id,
                x.CertificateNumber,
                x.FinalProductName,
                x.AttachmentPath,
                x.AttachmentFileName,
                x.AttachmentFileType,
                x.AttachmentFileSize,
                x.ResponsibleUserId,
                x.ResponsibleEmployee,
                x.CreatedBy,
                x.CreatedAt
            })
            .ToListAsync(ct);

        foreach (var c in labCertRows)
        {
            var uploader = ResolveUserName(c.ResponsibleUserId, c.CreatedBy, c.ResponsibleEmployee);
            TryAddAttachment(results,
                tableKey: "lab_cert", idStr: c.Id.ToString(), slot: "main", intId: c.Id, guidId: null,
                department: "Laboratory", sourceType: "LabCertificate",
                sourceRecordLabel: $"شهادة مطابقة #{c.CertificateNumber} — {c.FinalProductName}", sourceRoute: "/laboratory",
                storedPath: c.AttachmentPath, fileName: c.AttachmentFileName,
                explicitMime: c.AttachmentFileType, dbSize: c.AttachmentFileSize,
                uploadedBy: uploader, uploadedAt: c.CreatedAt, defaultSubfolder: "laboratory");
        }

        // 4. Production Orders
        var prodOrders = await _db.ProductionOrders.AsNoTracking()
            .Where(x => x.AttachmentPath != null && x.AttachmentPath != "")
            .Select(x => new
            {
                x.Id,
                x.OrderNumber,
                x.ProductName,
                x.AttachmentPath,
                x.AttachmentFileName,
                x.AttachmentFileType,
                x.AttachmentFileSize,
                x.ResponsibleUserId,
                x.ResponsibleEmployee,
                x.LaboratoryManagerName,
                x.CreatedBy,
                x.CreatedAt
            })
            .ToListAsync(ct);

        foreach (var o in prodOrders)
        {
            var uploader = ResolveUserName(o.ResponsibleUserId, o.CreatedBy, o.LaboratoryManagerName, o.ResponsibleEmployee);
            TryAddAttachment(results,
                tableKey: "prod_order", idStr: o.Id.ToString(), slot: "main", intId: o.Id, guidId: null,
                department: "Production", sourceType: "ProductionOrder",
                sourceRecordLabel: $"أمر إنتاج #{o.OrderNumber} — {o.ProductName}", sourceRoute: "/production/orders",
                storedPath: o.AttachmentPath, fileName: o.AttachmentFileName,
                explicitMime: o.AttachmentFileType, dbSize: o.AttachmentFileSize,
                uploadedBy: uploader, uploadedAt: o.CreatedAt, defaultSubfolder: "production");
        }

        // 5. ProductionAttachments (primary child attachment table) + parent fallback (without duplicates)
        var prodAttachments = await _db.ProductionAttachments.AsNoTracking()
            .Include(a => a.ProductionProcess)
            .Include(a => a.FinishedProduct)
            .ToListAsync(ct);

        var coveredProcessPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var coveredFinishedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var a in prodAttachments)
        {
            var isFinished = a.FinishedProductId.HasValue ||
                             string.Equals(a.AttachmentType, "FinishedProductWeighbridge", StringComparison.OrdinalIgnoreCase);
            var sourceType = isFinished ? "ProductionFinishedWeighbridge" : "ProductionProcessDaily";
            var sourceLabel = isFinished && a.FinishedProduct != null
                ? $"منتج نهائي #{a.FinishedProduct.ManufactureNumber} — {a.FinishedProduct.FinishedProductName}"
                : a.ProductionProcess != null
                    ? $"عملية إنتاج #{a.ProductionProcess.ProcessNumber} (أمر {a.ProductionProcess.ProductionOrderNumber})"
                    : $"مرفق إنتاج #{a.Id}";

            var uploader = ResolveUserName(
                a.ProductionProcess?.ResponsibleUserId,
                a.UploadedBy,
                a.ProductionProcess?.CreatedBy,
                a.ProductionProcess?.ResponsibleEmployee,
                a.FinishedProduct?.CreatedBy);

            if (a.ProductionProcessId > 0 && !string.IsNullOrWhiteSpace(a.FilePath))
                coveredProcessPaths.Add($"{a.ProductionProcessId}:{a.FilePath.Trim()}");
            if (a.FinishedProductId.HasValue && !string.IsNullOrWhiteSpace(a.FilePath))
                coveredFinishedPaths.Add($"{a.FinishedProductId.Value}:{a.FilePath.Trim()}");

            TryAddAttachment(results,
                tableKey: "prod_att", idStr: a.Id.ToString(), slot: "main", intId: a.Id, guidId: null,
                department: "Production", sourceType: sourceType,
                sourceRecordLabel: sourceLabel, sourceRoute: "/production",
                storedPath: a.FilePath, fileName: a.FileName,
                explicitMime: a.FileType, dbSize: a.FileSize,
                uploadedBy: uploader, uploadedAt: a.UploadedAt, defaultSubfolder: "production");
        }

        // 6. ProductionProcesses legacy/direct path fallback
        var prodProcs = await _db.ProductionProcesses.AsNoTracking()
            .Where(x => x.IncomingWeighbridgePath != null && x.IncomingWeighbridgePath != "")
            .Select(x => new
            {
                x.Id,
                x.ProcessNumber,
                x.ProductionOrderNumber,
                x.IncomingWeighbridgePath,
                x.IncomingWeighbridgeFileName,
                x.IncomingWeighbridgeFileType,
                x.IncomingWeighbridgeFileSize,
                x.ResponsibleUserId,
                x.ResponsibleEmployee,
                x.CreatedBy,
                x.CreatedAt
            })
            .ToListAsync(ct);

        foreach (var p in prodProcs)
        {
            if (coveredProcessPaths.Contains($"{p.Id}:{p.IncomingWeighbridgePath!.Trim()}"))
                continue;

            var uploader = ResolveUserName(p.ResponsibleUserId, p.CreatedBy, p.ResponsibleEmployee);
            TryAddAttachment(results,
                tableKey: "prod_proc", idStr: p.Id.ToString(), slot: "main", intId: p.Id, guidId: null,
                department: "Production", sourceType: "ProductionProcessDaily",
                sourceRecordLabel: $"عملية إنتاج #{p.ProcessNumber} (أمر {p.ProductionOrderNumber})", sourceRoute: "/production",
                storedPath: p.IncomingWeighbridgePath, fileName: p.IncomingWeighbridgeFileName,
                explicitMime: p.IncomingWeighbridgeFileType, dbSize: p.IncomingWeighbridgeFileSize,
                uploadedBy: uploader, uploadedAt: p.CreatedAt, defaultSubfolder: "production");
        }

        // 7. ProductionFinishedProducts fallback
        var prodFinished = await _db.ProductionFinishedProducts.AsNoTracking()
            .Where(x => x.WeighbridgeAttachmentPath != null && x.WeighbridgeAttachmentPath != "")
            .Select(x => new
            {
                x.Id,
                x.ManufactureNumber,
                x.FinishedProductName,
                x.WeighbridgeAttachmentPath,
                x.WeighbridgeFileName,
                x.WeighbridgeFileType,
                x.WeighbridgeFileSize,
                x.CreatedBy,
                x.CreatedAt
            })
            .ToListAsync(ct);

        foreach (var f in prodFinished)
        {
            if (coveredFinishedPaths.Contains($"{f.Id}:{f.WeighbridgeAttachmentPath!.Trim()}"))
                continue;

            TryAddAttachment(results,
                tableKey: "prod_fin", idStr: f.Id.ToString(), slot: "main", intId: f.Id, guidId: null,
                department: "Production", sourceType: "ProductionFinishedWeighbridge",
                sourceRecordLabel: $"منتج نهائي #{f.ManufactureNumber} — {f.FinishedProductName}", sourceRoute: "/production",
                storedPath: f.WeighbridgeAttachmentPath, fileName: f.WeighbridgeFileName,
                explicitMime: f.WeighbridgeFileType, dbSize: f.WeighbridgeFileSize,
                uploadedBy: f.CreatedBy, uploadedAt: f.CreatedAt, defaultSubfolder: "production");
        }

        // 8. ProductionOutputs (legacy)
        var prodOutputs = await _db.ProductionOutputs.AsNoTracking()
            .Where(x => x.AttachmentPath != null && x.AttachmentPath != "")
            .Select(x => new
            {
                x.Id,
                x.OutputNumber,
                x.ProductName,
                x.AttachmentPath,
                x.AttachmentFileName,
                x.AttachmentFileType,
                x.AttachmentFileSize,
                x.ResponsibleUserId,
                x.ResponsibleEmployee,
                x.CreatedBy,
                x.CreatedAt
            })
            .ToListAsync(ct);

        foreach (var o in prodOutputs)
        {
            var uploader = ResolveUserName(o.ResponsibleUserId, o.CreatedBy, o.ResponsibleEmployee);
            TryAddAttachment(results,
                tableKey: "prod_out", idStr: o.Id.ToString(), slot: "main", intId: o.Id, guidId: null,
                department: "Production", sourceType: "ProductionOutput",
                sourceRecordLabel: $"مخرجات إنتاج #{o.OutputNumber} — {o.ProductName}", sourceRoute: "/production",
                storedPath: o.AttachmentPath, fileName: o.AttachmentFileName,
                explicitMime: o.AttachmentFileType, dbSize: o.AttachmentFileSize,
                uploadedBy: uploader, uploadedAt: o.CreatedAt, defaultSubfolder: "production");
        }

        // 9. StorageOperations (Weighbridge, QOC, Document)
        var storageOps = await _db.StorageOperations.AsNoTracking()
            .Where(x => (x.WeighbridgeAttachmentPath != null && x.WeighbridgeAttachmentPath != "") ||
                        (x.QocAttachmentPath != null && x.QocAttachmentPath != "") ||
                        (x.DocumentAttachmentPath != null && x.DocumentAttachmentPath != ""))
            .Select(x => new
            {
                x.Id,
                x.OperationType,
                x.TransactionNumber,
                x.WeighbridgeAttachmentPath,
                x.WeighbridgeFileName,
                x.WeighbridgeFileType,
                x.WeighbridgeFileSize,
                x.QocAttachmentPath,
                x.QocFileName,
                x.QocFileType,
                x.QocFileSize,
                x.DocumentAttachmentPath,
                x.DocumentFileName,
                x.DocumentFileType,
                x.DocumentFileSize,
                x.CreatedByUserId,
                x.CreatedBy,
                x.ResponsibleEmployee,
                x.CreatedAt,
                x.TransactionDate
            })
            .ToListAsync(ct);

        foreach (var op in storageOps)
        {
            var uploader = ResolveUserName(op.CreatedByUserId, op.CreatedBy, op.ResponsibleEmployee);
            var uploadedAt = op.CreatedAt != default ? op.CreatedAt : op.TransactionDate;
            var opAr = op.OperationType switch
            {
                "Import" => "إذن وارد مستودع",
                "Export" => "إذن صرف مستودع",
                "Transfer" => "إذن تحويل مستودع",
                _ => $"عملية مستودع ({op.OperationType})"
            };
            var route = op.OperationType switch
            {
                "Import" => "/storage/import",
                "Export" => "/storage/export",
                "Transfer" => "/storage/transfer",
                _ => "/storage"
            };
            var recLabel = $"{opAr} #{op.TransactionNumber}";
            const string sharedNote = "يشترك في اسم الرافع والتاريخ مع سجل عملية المستودع";

            TryAddAttachment(results,
                tableKey: "stg_op", idStr: op.Id.ToString(), slot: "wb", intId: op.Id, guidId: null,
                department: "Warehouse", sourceType: "StorageWeighbridge",
                sourceRecordLabel: recLabel, sourceRoute: route,
                storedPath: op.WeighbridgeAttachmentPath, fileName: op.WeighbridgeFileName,
                explicitMime: op.WeighbridgeFileType, dbSize: op.WeighbridgeFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "storage",
                metadataNote: sharedNote);

            TryAddAttachment(results,
                tableKey: "stg_op", idStr: op.Id.ToString(), slot: "qoc", intId: op.Id, guidId: null,
                department: "Warehouse", sourceType: "StorageQoc",
                sourceRecordLabel: recLabel, sourceRoute: route,
                storedPath: op.QocAttachmentPath, fileName: op.QocFileName,
                explicitMime: op.QocFileType, dbSize: op.QocFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "storage",
                metadataNote: sharedNote);

            TryAddAttachment(results,
                tableKey: "stg_op", idStr: op.Id.ToString(), slot: "doc", intId: op.Id, guidId: null,
                department: "Warehouse", sourceType: "StorageDocument",
                sourceRecordLabel: recLabel, sourceRoute: route,
                storedPath: op.DocumentAttachmentPath, fileName: op.DocumentFileName,
                explicitMime: op.DocumentFileType, dbSize: op.DocumentFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "storage",
                metadataNote: sharedNote);
        }

        // 10. StorageTransactions (legacy/stock log)
        var storageTxs = await _db.StorageTransactions.AsNoTracking()
            .Where(x => x.WeighbridgeAttachmentPath != null && x.WeighbridgeAttachmentPath != "")
            .Select(x => new
            {
                x.Id,
                x.MovementNumber,
                x.Action,
                x.WeighbridgeAttachmentPath,
                x.WeighbridgeFileName,
                x.WeighbridgeFileType,
                x.WeighbridgeFileSize,
                x.CreatedByUserId,
                x.CreatedBy,
                x.ReceivingEmployee,
                x.CreatedAt,
                x.TransactionDate
            })
            .ToListAsync(ct);

        foreach (var tx in storageTxs)
        {
            var uploader = ResolveUserName(tx.CreatedByUserId, tx.CreatedBy, tx.ReceivingEmployee);
            var uploadedAt = tx.CreatedAt != default ? tx.CreatedAt : tx.TransactionDate;
            TryAddAttachment(results,
                tableKey: "stg_tx", idStr: tx.Id.ToString(), slot: "wb", intId: tx.Id, guidId: null,
                department: "Warehouse", sourceType: "StorageLegacyWeighbridge",
                sourceRecordLabel: $"حركة مستودع #{tx.MovementNumber} ({tx.Action})", sourceRoute: "/storage",
                storedPath: tx.WeighbridgeAttachmentPath, fileName: tx.WeighbridgeFileName,
                explicitMime: tx.WeighbridgeFileType, dbSize: tx.WeighbridgeFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "storage");
        }

        // 11. Transportation (Invoice, Weighbridge, Daily Supply, Bill of Lading)
        var transportRows = await _db.Transportations.AsNoTracking()
            .Where(x => (x.InvoiceAttachmentPath != null && x.InvoiceAttachmentPath != "") ||
                        (x.WeighbridgeAttachmentPath != null && x.WeighbridgeAttachmentPath != "") ||
                        (x.DailySupplyAttachmentPath != null && x.DailySupplyAttachmentPath != "") ||
                        (x.BillOfLadingAttachmentPath != null && x.BillOfLadingAttachmentPath != ""))
            .Select(x => new
            {
                x.Id,
                x.TransactionNumber,
                x.Destination,
                x.MaterialType,
                x.InvoiceAttachmentPath,
                x.InvoiceFileName,
                x.InvoiceFileType,
                x.InvoiceFileSize,
                x.WeighbridgeAttachmentPath,
                x.WeighbridgeFileName,
                x.WeighbridgeFileType,
                x.WeighbridgeFileSize,
                x.DailySupplyAttachmentPath,
                x.DailySupplyFileName,
                x.DailySupplyFileType,
                x.DailySupplyFileSize,
                x.BillOfLadingAttachmentPath,
                x.BillOfLadingFileName,
                x.BillOfLadingFileType,
                x.BillOfLadingFileSize,
                x.SubmittedByUserId,
                x.SubmittedBy,
                x.DateOfSubmit,
                x.TransactionDate
            })
            .ToListAsync(ct);

        foreach (var t in transportRows)
        {
            var uploader = ResolveUserName(t.SubmittedByUserId, t.SubmittedBy);
            var uploadedAt = t.DateOfSubmit != default ? t.DateOfSubmit : t.TransactionDate;
            var recLabel = string.IsNullOrWhiteSpace(t.Destination)
                ? $"نقل #{t.TransactionNumber}"
                : $"نقل #{t.TransactionNumber} — {t.Destination}";
            const string sharedTransNote = "يشترك في اسم الرافع والتاريخ مع سجل معاملة النقل";

            TryAddAttachment(results,
                tableKey: "trans", idStr: t.Id.ToString(), slot: "inv", intId: t.Id, guidId: null,
                department: "Transportation", sourceType: "TransportInvoice",
                sourceRecordLabel: recLabel, sourceRoute: "/transportation",
                storedPath: t.InvoiceAttachmentPath, fileName: t.InvoiceFileName,
                explicitMime: t.InvoiceFileType, dbSize: t.InvoiceFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "transportation",
                metadataNote: sharedTransNote);

            TryAddAttachment(results,
                tableKey: "trans", idStr: t.Id.ToString(), slot: "wb", intId: t.Id, guidId: null,
                department: "Transportation", sourceType: "TransportWeighbridge",
                sourceRecordLabel: recLabel, sourceRoute: "/transportation",
                storedPath: t.WeighbridgeAttachmentPath, fileName: t.WeighbridgeFileName,
                explicitMime: t.WeighbridgeFileType, dbSize: t.WeighbridgeFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "transportation",
                metadataNote: sharedTransNote);

            TryAddAttachment(results,
                tableKey: "trans", idStr: t.Id.ToString(), slot: "daily", intId: t.Id, guidId: null,
                department: "Transportation", sourceType: "TransportDailySupply",
                sourceRecordLabel: recLabel, sourceRoute: "/transportation",
                storedPath: t.DailySupplyAttachmentPath, fileName: t.DailySupplyFileName,
                explicitMime: t.DailySupplyFileType, dbSize: t.DailySupplyFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "transportation",
                metadataNote: sharedTransNote);

            TryAddAttachment(results,
                tableKey: "trans", idStr: t.Id.ToString(), slot: "bol", intId: t.Id, guidId: null,
                department: "Transportation", sourceType: "TransportBillOfLading",
                sourceRecordLabel: recLabel, sourceRoute: "/transportation",
                storedPath: t.BillOfLadingAttachmentPath, fileName: t.BillOfLadingFileName,
                explicitMime: t.BillOfLadingFileType, dbSize: t.BillOfLadingFileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "transportation",
                metadataNote: sharedTransNote);
        }

        // 12. AttendanceAttachments
        var attendanceRows = await _db.AttendanceAttachments.AsNoTracking()
            .Join(
                _db.AttendanceSubmissions.AsNoTracking(),
                a => a.AttendanceSubmissionId,
                s => s.Id,
                (a, s) => new
                {
                    a.Id,
                    a.AttendanceSubmissionId,
                    a.FileName,
                    a.OriginalFileName,
                    a.FilePath,
                    a.FileType,
                    a.FileSize,
                    a.UploadedAt,
                    s.AttendanceDate,
                    s.SubmittedByUserId,
                    s.SubmittedBy,
                    s.SubmittedAt
                })
            .ToListAsync(ct);

        foreach (var a in attendanceRows)
        {
            var uploader = ResolveUserName(a.SubmittedByUserId, a.SubmittedBy);
            var uploadedAt = a.UploadedAt != default ? a.UploadedAt : a.SubmittedAt;
            var path = !string.IsNullOrWhiteSpace(a.FilePath) ? a.FilePath : a.FileName;
            var orig = !string.IsNullOrWhiteSpace(a.OriginalFileName) ? a.OriginalFileName : a.FileName;
            TryAddAttachment(results,
                tableKey: "att_sub", idStr: a.Id.ToString(), slot: "main", intId: a.Id, guidId: null,
                department: "Attendance", sourceType: "AttendanceSheet",
                sourceRecordLabel: $"كشف حضور #{a.AttendanceSubmissionId} ({a.AttendanceDate:yyyy-MM-dd})", sourceRoute: "/attendance",
                storedPath: path, fileName: orig,
                explicitMime: a.FileType, dbSize: a.FileSize,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "attendance");
        }

        // 13. ChatAttachments (Chat & Coordination Tasks)
        var chatRows = await _db.ChatAttachments.AsNoTracking()
            .Join(
                _db.ChatMessages.AsNoTracking(),
                a => a.MessageId,
                m => m.Id,
                (a, m) => new
                {
                    a.Id,
                    a.FileName,
                    a.FilePath,
                    a.FileType,
                    a.FileSizeBytes,
                    a.UploadedAt,
                    a.SenderName,
                    m.SenderId,
                    MsgSenderName = m.SenderName,
                    m.SentAt,
                    m.CoordinationTaskId
                })
            .ToListAsync(ct);

        foreach (var c in chatRows)
        {
            var uploader = ResolveUserName(c.SenderId, c.MsgSenderName, c.SenderName);
            var uploadedAt = c.UploadedAt != default ? c.UploadedAt : c.SentAt;
            var isCoord = c.CoordinationTaskId.HasValue;
            var dept = isCoord ? "Coordination" : "Chat";
            var srcType = isCoord ? "CoordinationAttachment" : "ChatAttachment";
            var label = isCoord
                ? $"مهمة تنسيق #{c.CoordinationTaskId}"
                : "محادثة داخلية";

            TryAddAttachment(results,
                tableKey: "chat_att", idStr: c.Id.ToString("N"), slot: "main", intId: null, guidId: c.Id,
                department: dept, sourceType: srcType,
                sourceRecordLabel: label, sourceRoute: isCoord ? "/coordination" : null,
                storedPath: c.FilePath, fileName: c.FileName,
                explicitMime: c.FileType, dbSize: c.FileSizeBytes,
                uploadedBy: uploader, uploadedAt: uploadedAt, defaultSubfolder: "chat");
        }

        // 14. Legacy FinanceTransactions table (safe SQL check if table exists)
        await CollectLegacyFinanceAttachmentsAsync(results, usersById, ct);

        return results;
    }

    private void TryAddAttachment(
        List<CompanyAttachmentItemDto> results,
        string tableKey,
        string idStr,
        string slot,
        int? intId,
        Guid? guidId,
        string department,
        string sourceType,
        string sourceRecordLabel,
        string? sourceRoute,
        string? storedPath,
        string? fileName,
        string? explicitMime,
        long dbSize,
        string? uploadedBy,
        DateTime? uploadedAt,
        string defaultSubfolder,
        string? metadataNote = null)
    {
        if (string.IsNullOrWhiteSpace(storedPath) && string.IsNullOrWhiteSpace(fileName))
            return;

        if (!TryNormalizeSupportedFormat(storedPath, fileName, explicitMime, out var normalizedType, out var contentType))
            return;

        var displayFileName = !string.IsNullOrWhiteSpace(fileName)
            ? Path.GetFileName(fileName.Trim())
            : Path.GetFileName((storedPath ?? string.Empty).Trim());

        if (string.IsNullOrWhiteSpace(displayFileName))
            displayFileName = $"attachment.{normalizedType.ToLowerInvariant()}";

        var diskPath = ResolveDiskPath(storedPath, defaultSubfolder);
        var fileAvailable = !string.IsNullOrWhiteSpace(diskPath) && File.Exists(diskPath);

        long finalSize = dbSize;
        if (finalSize <= 0 && fileAvailable && diskPath != null)
        {
            try { finalSize = new FileInfo(diskPath).Length; } catch { }
        }

        var cleanUploader = string.IsNullOrWhiteSpace(uploadedBy) ? "غير مسجل" : uploadedBy.Trim();
        var uploaderKnown = !string.IsNullOrWhiteSpace(uploadedBy);

        var key = EncodeKey(tableKey, idStr, slot);

        results.Add(new CompanyAttachmentItemDto
        {
            Key = key,
            FileName = displayFileName,
            FileType = normalizedType,
            ContentType = contentType,
            FileSizeBytes = finalSize,
            Department = department,
            DepartmentAr = DepartmentArabicLabels.TryGetValue(department, out var dAr) ? dAr : department,
            SourceType = sourceType,
            SourceTypeAr = SourceTypeArabicLabels.TryGetValue(sourceType, out var sAr) ? sAr : sourceType,
            SourceRecordLabel = sourceRecordLabel,
            RecordId = intId,
            GuidRecordId = guidId,
            SourceRoute = sourceRoute,
            UploadedBy = cleanUploader,
            UploadedByKnown = uploaderKnown,
            UploadedAt = uploadedAt,
            FileAvailable = fileAvailable,
            MetadataNote = metadataNote,
            PreviewUrl = $"/api/it-admin/attachments/{key}/preview",
            DownloadUrl = $"/api/it-admin/attachments/{key}/download"
        });
    }

    private async Task CollectLegacyFinanceAttachmentsAsync(
        List<CompanyAttachmentItemDto> results,
        Dictionary<Guid, Models.UserAccount> usersById,
        CancellationToken ct)
    {
        try
        {
            var conn = _db.Database.GetDbConnection();
            var shouldClose = conn.State != ConnectionState.Open;
            if (shouldClose) await conn.OpenAsync(ct);

            try
            {
                await using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = "SELECT CASE WHEN OBJECT_ID('dbo.FinanceTransactions', 'U') IS NOT NULL THEN 1 ELSE 0 END";
                var exists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync(ct)) == 1;
                if (!exists) return;

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT Id, TransactionNumber, PONumber, Supplier,
                           InvoiceAttachmentPath, InvoiceFileName, InvoiceFileType, InvoiceFileSize,
                           SubmittedBy, SubmittedByUserId, SubmissionDate, CreatedAt
                    FROM dbo.FinanceTransactions
                    WHERE InvoiceAttachmentPath IS NOT NULL AND LTRIM(RTRIM(InvoiceAttachmentPath)) <> ''";

                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var id = reader.GetInt32(0);
                    var txNum = reader.IsDBNull(1) ? id.ToString() : reader.GetString(1);
                    var poNum = reader.IsDBNull(2) ? null : reader.GetString(2);
                    var path = reader.IsDBNull(4) ? null : reader.GetString(4);
                    var fileName = reader.IsDBNull(5) ? null : reader.GetString(5);
                    var fileType = reader.IsDBNull(6) ? null : reader.GetString(6);
                    var fileSize = reader.IsDBNull(7) ? 0L : reader.GetInt64(7);
                    var subBy = reader.IsDBNull(8) ? null : reader.GetString(8);
                    Guid? subUserId = reader.IsDBNull(9) ? null : reader.GetGuid(9);
                    var subDate = reader.IsDBNull(10) ? (DateTime?)null : reader.GetDateTime(10);
                    var createdAt = reader.IsDBNull(11) ? (DateTime?)null : reader.GetDateTime(11);

                    var uploader = subBy;
                    if (string.IsNullOrWhiteSpace(uploader) && subUserId.HasValue && usersById.TryGetValue(subUserId.Value, out var u))
                    {
                        uploader = u.FullName;
                    }

                    var recLabel = string.IsNullOrWhiteSpace(poNum)
                        ? $"معاملة مالية #{txNum}"
                        : $"معاملة مالية #{txNum} (أمر شراء {poNum})";

                    TryAddAttachment(results,
                        tableKey: "fin_tx", idStr: id.ToString(), slot: "inv", intId: id, guidId: null,
                        department: "Finance", sourceType: "FinanceInvoice",
                        sourceRecordLabel: recLabel, sourceRoute: "/finance",
                        storedPath: path, fileName: fileName,
                        explicitMime: fileType, dbSize: fileSize,
                        uploadedBy: uploader, uploadedAt: createdAt ?? subDate, defaultSubfolder: "finance");
                }
            }
            finally
            {
                if (shouldClose && conn.State == ConnectionState.Open)
                {
                    await conn.CloseAsync();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Skipped optional FinanceTransactions attachment scan.");
        }
    }

    private async Task<(string? Path, string? FileName, string? FileType)?> ResolveLegacyFinanceTransactionFileAsync(
        int id,
        CancellationToken ct)
    {
        try
        {
            var conn = _db.Database.GetDbConnection();
            var shouldClose = conn.State != ConnectionState.Open;
            if (shouldClose) await conn.OpenAsync(ct);

            try
            {
                await using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = "SELECT CASE WHEN OBJECT_ID('dbo.FinanceTransactions', 'U') IS NOT NULL THEN 1 ELSE 0 END";
                if (Convert.ToInt32(await checkCmd.ExecuteScalarAsync(ct)) != 1) return null;

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT InvoiceAttachmentPath, InvoiceFileName, InvoiceFileType
                    FROM dbo.FinanceTransactions
                    WHERE Id = @id";
                var param = cmd.CreateParameter();
                param.ParameterName = "@id";
                param.Value = id;
                cmd.Parameters.Add(param);

                await using var reader = await cmd.ExecuteReaderAsync(ct);
                if (!await reader.ReadAsync(ct)) return null;

                return (
                    reader.IsDBNull(0) ? null : reader.GetString(0),
                    reader.IsDBNull(1) ? null : reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2)
                );
            }
            finally
            {
                if (shouldClose && conn.State == ConnectionState.Open)
                {
                    await conn.CloseAsync();
                }
            }
        }
        catch
        {
            return null;
        }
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

        var candidateBaseRoots = new[]
        {
            webRoot,
            contentRoot,
            currentDir,
            Path.Combine(contentRoot, "wwwroot"),
            Path.Combine(currentDir, "wwwroot")
        }
        .Where(r => !string.IsNullOrWhiteSpace(r))
        .Select(Path.GetFullPath)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

        var relPath = trimmed.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        if (!string.IsNullOrWhiteSpace(relPath) && !Path.IsPathRooted(relPath) && !relPath.Contains(".."))
        {
            foreach (var baseRoot in candidateBaseRoots)
            {
                var uploadsRoot = Path.GetFullPath(Path.Combine(baseRoot, "uploads"));
                var candidate = Path.GetFullPath(Path.Combine(baseRoot, relPath));
                if (candidate.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(defaultSubfolder))
        {
            var subfolders = defaultSubfolder == "production"
                ? new[] { Path.Combine("uploads", "production", "weighbridges"), Path.Combine("uploads", "production") }
                : new[] { Path.Combine("uploads", defaultSubfolder) };

            foreach (var baseRoot in candidateBaseRoots)
            {
                var uploadsRoot = Path.GetFullPath(Path.Combine(baseRoot, "uploads"));
                foreach (var sub in subfolders)
                {
                    var candidate = Path.GetFullPath(Path.Combine(baseRoot, sub, fileName));
                    if (candidate.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
        }

        return null;
    }

    private static bool TryNormalizeSupportedFormat(
        string? storedPath,
        string? fileName,
        string? explicitMime,
        out string normalizedType,
        out string contentType)
    {
        var ext = Path.GetExtension(storedPath ?? string.Empty).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext))
            ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();

        switch (ext)
        {
            case ".pdf":
                normalizedType = "PDF";
                contentType = "application/pdf";
                return true;
            case ".jpeg":
                normalizedType = "JPEG";
                contentType = "image/jpeg";
                return true;
            case ".jpg":
                normalizedType = "JPG";
                contentType = "image/jpeg";
                return true;
        }

        var mime = (explicitMime ?? string.Empty).Trim().ToLowerInvariant();
        if (mime == "application/pdf" || mime == "pdf")
        {
            normalizedType = "PDF";
            contentType = "application/pdf";
            return true;
        }

        if (mime == "image/jpeg" || mime == "image/jpg" || mime == "jpeg" || mime == "jpg")
        {
            normalizedType = ext == ".jpeg" ? "JPEG" : "JPG";
            contentType = "image/jpeg";
            return true;
        }

        normalizedType = string.Empty;
        contentType = "application/octet-stream";
        return false;
    }

    private static string EncodeKey(string tableKey, string idStr, string slot)
    {
        var raw = $"{tableKey}|{idStr}|{slot}";
        return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(raw));
    }

    private static bool TryDecodeKey(string? key, out string tableKey, out string idStr, out string slot)
    {
        tableKey = string.Empty;
        idStr = string.Empty;
        slot = string.Empty;

        if (string.IsNullOrWhiteSpace(key)) return false;
        try
        {
            var bytes = WebEncoders.Base64UrlDecode(key.Trim());
            var raw = Encoding.UTF8.GetString(bytes);
            var parts = raw.Split('|');
            if (parts.Length != 3) return false;
            tableKey = parts[0];
            idStr = parts[1];
            slot = parts[2];
            return !string.IsNullOrWhiteSpace(tableKey) && !string.IsNullOrWhiteSpace(idStr);
        }
        catch
        {
            return false;
        }
    }
}
