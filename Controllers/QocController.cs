using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using FaceStone.Web.Data;
using FaceStone.Web.Hubs;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Controllers;

/// <summary>
/// QOC Employee Department Controller (موظف ضبط الجودة)
/// Manages incoming raw-material supplier selection, shipment registration,
/// unique supplier-prefixed batch numbering, and the 3 mandatory quality tests
/// (Smoothness, Moisture, Colour).
/// Intentionally contains NO weighing or weighbridge functionality (Warehouse responsibility).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class QocController : ControllerBase
{
    private readonly FaceStoneDbContext _db;
    private readonly ILogger<QocController> _logger;
    private readonly IHubContext<ChatHub> _hubContext;

    public QocController(
        FaceStoneDbContext db,
        ILogger<QocController> logger,
        IHubContext<ChatHub> hubContext)
    {
        _db = db;
        _logger = logger;
        _hubContext = hubContext;
    }

    private (string Role, string UserName, Guid? UserId) GetCurrentUser()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        var userName = User.Identity?.Name ?? User.FindFirst(ClaimTypes.Name)?.Value ?? "موظف ضبط الجودة";
        Guid? userId = null;
        var subClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (Guid.TryParse(subClaim, out var g)) userId = g;
        return (role, userName, userId);
    }

    // =========================================================================
    // 1. MASTER DATA LOOKUPS (Suppliers & Optional Raw Material Catalog)
    // =========================================================================

    [HttpGet("suppliers")]
    [Authorize(Policy = "QocOrStorageAccess")]
    [ProducesResponseType(typeof(ApiResponse<List<QocSupplierDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSuppliers()
    {
        var suppliers = await _db.QocSuppliers
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.DisplayOrder)
            .ThenBy(s => s.Id)
            .Select(s => new QocSupplierDto
            {
                Id = s.Id,
                Code = s.Code,
                NameAr = s.NameAr,
                LinkedSupplierId = s.LinkedSupplierId,
                IsActive = s.IsActive,
                DisplayOrder = s.DisplayOrder
            })
            .ToListAsync();

        return Ok(ApiResponse<List<QocSupplierDto>>.Ok(suppliers));
    }

    [HttpGet("materials")]
    [Authorize(Policy = "QocOrStorageAccess")]
    [ProducesResponseType(typeof(ApiResponse<List<QocMaterialOptionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRawMaterialOptions()
    {
        var materials = await _db.RawMaterials
            .AsNoTracking()
            .Where(m => m.MaterialType != MaterialProcessType.FinalProduct)
            .OrderBy(m => m.Name)
            .ThenBy(m => m.Id)
            .ToListAsync();

        // Return cleanly deduplicated by normalized trimmed name (preserving existing master-data IDs)
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<QocMaterialOptionDto>();
        foreach (var m in materials)
        {
            var key = (m.Name ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(key) || !seen.Add(key)) continue;
            list.Add(new QocMaterialOptionDto
            {
                Id = m.Id,
                Name = key,
                MaterialType = m.MaterialType,
                MaterialTypeAr = MaterialProcessType.ToArabic(m.MaterialType)
            });
        }

        return Ok(ApiResponse<List<QocMaterialOptionDto>>.Ok(list));
    }

    /// <summary>
    /// Read-only preview of the next global QOC Shipment Reference and supplier-specific shipment sequence.
    /// Does NOT consume or increment sequence counters.
    /// </summary>
    [HttpGet("next-sequence-preview")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNextSequencePreview([FromQuery] int? qocSupplierId = null)
    {
        var globalSeq = await _db.QocSequences
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.SequenceName == "SHIPMENT_REF");
        int nextRefNum = globalSeq?.NextValue ?? 1;
        var nextRefFormatted = $"QOC-{nextRefNum:D4}";

        string? nextSupSeqFormatted = null;
        int? nextSupSeqNum = null;
        string? supplierCode = null;

        if (qocSupplierId.HasValue && qocSupplierId.Value > 0)
        {
            var sup = await _db.QocSuppliers
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == qocSupplierId.Value && s.IsActive);
            if (sup != null)
            {
                supplierCode = sup.Code;
                var supSeq = await _db.QocSupplierSequences
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.QocSupplierId == sup.Id);
                nextSupSeqNum = supSeq?.NextSequenceNumber ?? 1;
                nextSupSeqFormatted = $"{sup.Code}-{nextSupSeqNum.Value:D2}";
            }
        }

        return Ok(ApiResponse<object>.Ok(new
        {
            nextShipmentReference = nextRefFormatted,
            nextShipmentReferenceNumber = nextRefNum,
            supplierCode,
            nextSupplierShipmentSequence = nextSupSeqFormatted,
            nextSupplierShipmentSequenceNumber = nextSupSeqNum
        }));
    }

    // =========================================================================
    // 2. DASHBOARD STATS
    // =========================================================================

    [HttpGet("stats")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<QocStatsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStats()
    {
        var shipments = await _db.QocShipments
            .AsNoTracking()
            .Select(s => new { s.InspectionStatus, s.WarehouseImportStatus })
            .ToListAsync();

        var batches = await _db.QocBatches
            .AsNoTracking()
            .Select(b => new { b.InspectionStatus, b.IsImportedToWarehouse })
            .ToListAsync();

        var stats = new QocStatsDto
        {
            TotalShipments = shipments.Count,
            AwaitingInspectionShipments = shipments.Count(s => s.InspectionStatus == QocConstants.ShipmentInspectionStatus.AwaitingInspection),
            InProgressShipments = shipments.Count(s => s.InspectionStatus == QocConstants.ShipmentInspectionStatus.InProgress),
            CompletedShipments = shipments.Count(s => s.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed),
            AvailableForWarehouseShipments = shipments.Count(s => s.WarehouseImportStatus == QocConstants.ShipmentImportStatus.AvailableForImport),
            PartiallyImportedShipments = shipments.Count(s => s.WarehouseImportStatus == QocConstants.ShipmentImportStatus.PartiallyImported),
            FullyImportedShipments = shipments.Count(s => s.WarehouseImportStatus == QocConstants.ShipmentImportStatus.FullyImported),
            TotalBatches = batches.Count,
            AcceptedBatches = batches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Accepted),
            RejectedBatches = batches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Rejected),
            PendingBatches = batches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Pending),
            ImportedBatches = batches.Count(b => b.IsImportedToWarehouse)
        };

        return Ok(ApiResponse<QocStatsDto>.Ok(stats));
    }

    // =========================================================================
    // 3. SHIPMENTS LIST, DETAILS & REGISTRATION
    // =========================================================================

    [HttpGet("shipments")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<List<QocShipmentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetShipments(
        [FromQuery] string? status = null,
        [FromQuery] string? importStatus = null,
        [FromQuery] string? supplierCode = null,
        [FromQuery] string? search = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        var query = _db.QocShipments
            .AsNoTracking()
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .Include(s => s.Batches)
                .ThenInclude(b => b.WarehouseBatch)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = query.Where(s => s.InspectionStatus == st);
        }

        if (!string.IsNullOrWhiteSpace(importStatus) && !importStatus.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var ist = importStatus.Trim().ToUpperInvariant();
            query = query.Where(s => s.WarehouseImportStatus == ist);
        }

        if (!string.IsNullOrWhiteSpace(supplierCode) && !supplierCode.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var sc = supplierCode.Trim().ToUpperInvariant();
            query = query.Where(s => s.SupplierCode == sc);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(s => s.RegistrationDate >= fromDate.Value.Date);
        }

        if (toDate.HasValue)
        {
            var endOfDay = toDate.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(s => s.RegistrationDate <= endOfDay);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            query = query.Where(s =>
                s.ShipmentNumber.ToLower().Contains(q) ||
                (s.ShipmentReference != null && s.ShipmentReference.ToLower().Contains(q)) ||
                (s.SupplierShipmentSequence != null && s.SupplierShipmentSequence.ToLower().Contains(q)) ||
                (s.MaterialName != null && s.MaterialName.ToLower().Contains(q)) ||
                s.SupplierName.ToLower().Contains(q) ||
                s.SupplierCode.ToLower().Contains(q) ||
                (s.Notes != null && s.Notes.ToLower().Contains(q)) ||
                s.Batches.Any(b => b.BatchNumber.ToLower().Contains(q)));
        }

        var shipments = await query
            .OrderByDescending(s => s.Id)
            .Take(200)
            .ToListAsync();

        var dtos = shipments.Select(MapShipmentToDto).ToList();
        return Ok(ApiResponse<List<QocShipmentDto>>.Ok(dtos));
    }

    [HttpGet("shipments/{id:int}")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<QocShipmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetShipmentById(int id)
    {
        var shipment = await _db.QocShipments
            .AsNoTracking()
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .Include(s => s.Batches)
                .ThenInclude(b => b.WarehouseBatch)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (shipment == null)
        {
            return NotFound(ApiResponse.Fail($"الشحنة رقم #{id} غير موجودة."));
        }

        return Ok(ApiResponse<QocShipmentDto>.Ok(MapShipmentToDto(shipment)));
    }

    [HttpPost("shipments")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<QocShipmentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateShipment([FromBody] CreateQocShipmentRequestDto request)
    {
        if (request == null)
        {
            return BadRequest(ApiResponse.Fail("بيانات الشحنة غير صالحة."));
        }

        QocSupplier? supplier = null;
        if (request.QocSupplierId.HasValue && request.QocSupplierId.Value > 0)
        {
            supplier = await _db.QocSuppliers
                .FirstOrDefaultAsync(s => s.Id == request.QocSupplierId.Value && s.IsActive);
        }
        else if (!string.IsNullOrWhiteSpace(request.SupplierCode))
        {
            var codeNorm = request.SupplierCode.Trim().ToUpperInvariant();
            if (!QocConstants.IsValidSupplierCode(codeNorm))
            {
                return BadRequest(ApiResponse.Fail("رمز المورد غير مسموح به. الرموز المعتمدة فقط: S, A, M, AL."));
            }
            supplier = await _db.QocSuppliers
                .FirstOrDefaultAsync(s => s.Code == codeNorm && s.IsActive);
        }

        if (supplier == null)
        {
            return BadRequest(ApiResponse.Fail("يجب اختيار مورد معتمد من قائمة الموردين الرسمية."));
        }

        // Reject tampered arbitrary supplier code when both ID and Code were supplied
        if (!string.IsNullOrWhiteSpace(request.SupplierCode) &&
            !supplier.Code.Equals(request.SupplierCode.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(ApiResponse.Fail("رمز المورد لا يطابق المورد المختار. يتم استرجاع الرمز تلقائياً من البيانات الأساسية."));
        }

        // Mandatory single material selection for the entire shipment
        if (!request.RawMaterialId.HasValue || request.RawMaterialId.Value <= 0)
        {
            return BadRequest(ApiResponse.Fail("يجب اختيار نوع المادة للشحنة قبل إنشاء الدفعات."));
        }

        var material = await _db.RawMaterials
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == request.RawMaterialId.Value && m.MaterialType != MaterialProcessType.FinalProduct);
        if (material == null)
        {
            return BadRequest(ApiResponse.Fail("نوع المادة المختار غير موجود في دليل المواد الخام."));
        }

        var (_, userName, userId) = GetCurrentUser();
        var regDate = request.RegistrationDate ?? DateTime.UtcNow;

        using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            // Concurrency-safe, non-reusable global QOC shipment reference (QOC-0001, QOC-0002...)
            var nextRefNum = await ReserveNextGlobalShipmentReferenceNumberAsync();
            var shipmentReference = $"QOC-{nextRefNum:D4}";

            // Concurrency-safe, non-reusable independent per-supplier sequence (S-01, A-01, M-01, AL-01...)
            var nextSupSeqNum = await ReserveNextSupplierShipmentSequenceAsync(supplier.Id);
            var supplierShipmentSeq = $"{supplier.Code.ToUpperInvariant()}-{nextSupSeqNum:D2}";

            var shipment = new QocShipment
            {
                ShipmentNumber = shipmentReference,
                ShipmentReference = shipmentReference,
                SupplierShipmentSequenceNumber = nextSupSeqNum,
                SupplierShipmentSequence = supplierShipmentSeq,
                QocSupplierId = supplier.Id,
                SupplierCode = supplier.Code,
                SupplierName = supplier.NameAr,
                RawMaterialId = material.Id,
                MaterialName = material.Name,
                MaterialClassification = material.MaterialType,
                RegistrationDate = regDate,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                InspectionStatus = QocConstants.ShipmentInspectionStatus.AwaitingInspection,
                WarehouseImportStatus = QocConstants.ShipmentImportStatus.AwaitingQocInspection,
                TotalBatchesCount = 0,
                AcceptedBatchesCount = 0,
                RejectedBatchesCount = 0,
                PendingBatchesCount = 0,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userName,
                CreatedByUserId = userId
            };

            await _db.QocShipments.AddAsync(shipment);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            _logger.LogInformation("QOC Shipment {ShipmentReference} ({SupplierSeq}) created for supplier {SupplierName} ({SupplierCode}), material '{Material}' by {User}.",
                shipment.ShipmentReference, shipment.SupplierShipmentSequence, shipment.SupplierName, shipment.SupplierCode, shipment.MaterialName, userName);

            await BroadcastQocChangedAsync("SHIPMENT_CREATED", shipment.Id, shipment.ShipmentReference ?? shipment.ShipmentNumber, shipment.InspectionStatus);

            return StatusCode(StatusCodes.Status201Created,
                ApiResponse<QocShipmentDto>.Ok(MapShipmentToDto(shipment),
                    $"تم تسجيل الشحنة بنجاح بالرقم المرجعي {shipment.ShipmentReference} — تسلسل المورد: {shipment.SupplierShipmentSequence} ({shipment.SupplierName})."));
        }
        catch (DbUpdateException ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Database constraint conflict while creating QOC shipment for supplier {Code}.", supplier.Code);
            return StatusCode(StatusCodes.Status409Conflict,
                ApiResponse.Fail("حدث تعارض في توليد رقم الشحنة أو التسلسل. يرجى إعادة المحاولة."));
        }
    }

    // =========================================================================
    // 4. BATCH CREATION & REMOVAL (Supplier Prefix Auto-Generated)
    // =========================================================================

    [HttpPost("shipments/{shipmentId:int}/batches")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<QocShipmentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddBatch(int shipmentId, [FromBody] CreateQocBatchRequestDto? request)
    {
        request ??= new CreateQocBatchRequestDto();

        var shipment = await _db.QocShipments
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .Include(s => s.Batches)
                .ThenInclude(b => b.WarehouseBatch)
            .FirstOrDefaultAsync(s => s.Id == shipmentId);

        if (shipment == null)
        {
            return NotFound(ApiResponse.Fail($"الشحنة رقم #{shipmentId} غير موجودة."));
        }

        if (shipment.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed)
        {
            return BadRequest(ApiResponse.Fail("تم إنهاء فحص هذه الشحنة بالفعل ولا يمكن إضافة دفعات جديدة إليها."));
        }

        string rawSeq;
        string fullBatchNumber;

        if (!string.IsNullOrWhiteSpace(shipment.SupplierShipmentSequence))
        {
            // New numbering rule: every batch under a shipment uses the shipment's supplier-specific number itself
            // (e.g. S-01, S-02, A-01, M-01, AL-01) with NO extra suffix (-001, -002, -003).
            // Each batch remains a separate DB record with its own 3 quality tests and Warehouse weighing/import record.
            var shipSeq = shipment.SupplierShipmentSequence.Trim().ToUpperInvariant();
            rawSeq = shipSeq;
            fullBatchNumber = shipSeq;
        }
        else
        {
            // Fallback strictly for historical legacy shipments created before SupplierShipmentSequence existed
            if (string.IsNullOrWhiteSpace(request.BatchSequenceInput))
            {
                return BadRequest(ApiResponse.Fail("يجب إدخال الرقم التسلسلي أو معرف الدفعة."));
            }

            rawSeq = Regex.Replace(request.BatchSequenceInput.Trim().ToUpperInvariant(), @"\s+", "");
            var batchPrefix = shipment.SupplierCode.ToUpperInvariant();
            var expectedPrefix = batchPrefix + "-";

            if (rawSeq.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(ApiResponse.Fail($"لا تكتب بادئة المورد ({expectedPrefix}) يدوياً. أدخل الرقم التسلسلي للدفعة فقط."));
            }

            foreach (var def in QocConstants.Suppliers)
            {
                var otherPrefix = def.Code.ToUpperInvariant() + "-";
                if (rawSeq.StartsWith(otherPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(ApiResponse.Fail($"لا يُسمح بإدخال رمز مورد يدوياً في معرف الدفعة. النظام يضيف البادئة ({expectedPrefix}) تلقائياً."));
                }
            }

            if (!Regex.IsMatch(rawSeq, @"^[A-Z0-9][A-Z0-9\-_]{0,40}$"))
            {
                return BadRequest(ApiResponse.Fail("معرف الدفعة غير صالح. يُسمح بالأحرف الإنجليزية والأرقام والشرطة فقط."));
            }

            fullBatchNumber = $"{batchPrefix}-{rawSeq}";

            var existsInQoc = await _db.QocBatches.AnyAsync(b => b.BatchNumber == fullBatchNumber);
            if (existsInQoc)
            {
                return BadRequest(ApiResponse.Fail($"رقم الدفعة ({fullBatchNumber}) مسجل مسبقاً. لا يُسمح بتكرار أو إعادة استخدام أرقام الدفعات."));
            }

            var existsInWarehouse = await _db.WarehouseBatches.AnyAsync(b => b.BatchNumber == fullBatchNumber);
            if (existsInWarehouse)
            {
                return BadRequest(ApiResponse.Fail($"رقم الدفعة ({fullBatchNumber}) موجود بالفعل في سجلات المستودع التاريخية."));
            }
        }

        // Enforce single material per shipment: every batch inherits shipment's material automatically!
        RawMaterial? rawMat = null;
        string? materialName = null;
        string? materialClass = null;
        if (shipment.RawMaterialId.HasValue && shipment.RawMaterialId.Value > 0)
        {
            if (request.RawMaterialId.HasValue && request.RawMaterialId.Value > 0 && request.RawMaterialId.Value != shipment.RawMaterialId.Value)
            {
                return BadRequest(ApiResponse.Fail($"لا يُسمح باختلاف نوع المادة داخل نفس الشحنة. ترث جميع الدفعات المادة المحددة للشحنة تلقائياً ({shipment.MaterialName})."));
            }
            if (!string.IsNullOrWhiteSpace(request.MaterialName) &&
                !string.Equals(request.MaterialName.Trim(), (shipment.MaterialName ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(ApiResponse.Fail($"لا يُسمح بتغيير نوع المادة داخل نفس الشحنة. المادة المعتمدة لهذه الشحنة هي: {shipment.MaterialName}."));
            }

            rawMat = await _db.RawMaterials.AsNoTracking().FirstOrDefaultAsync(m => m.Id == shipment.RawMaterialId.Value);
            materialName = shipment.MaterialName ?? rawMat?.Name;
            materialClass = shipment.MaterialClassification ?? rawMat?.MaterialType;
        }
        else
        {
            // Fallback strictly for legacy pre-modification shipments that had no shipment-level material
            if (request.RawMaterialId.HasValue && request.RawMaterialId.Value > 0)
            {
                rawMat = await _db.RawMaterials.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.RawMaterialId.Value);
                if (rawMat == null)
                {
                    return BadRequest(ApiResponse.Fail("المادة الخام المختارة غير موجودة في دليل الأصناف."));
                }
                materialName = rawMat.Name;
                materialClass = rawMat.MaterialType;
            }
            else if (!string.IsNullOrWhiteSpace(request.MaterialName))
            {
                materialName = request.MaterialName.Trim();
                materialClass = string.IsNullOrWhiteSpace(request.MaterialClassification)
                    ? MaterialProcessType.Mechanical
                    : request.MaterialClassification.Trim().ToUpperInvariant();
            }
        }

        var (_, userName, userId) = GetCurrentUser();

        using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var batch = new QocBatch
            {
                QocShipmentId = shipment.Id,
                QocSupplierId = shipment.QocSupplierId,
                SupplierCode = shipment.SupplierCode,
                SupplierName = shipment.SupplierName,
                BatchSequenceInput = rawSeq,
                BatchNumber = fullBatchNumber,
                RawMaterialId = rawMat?.Id,
                MaterialName = materialName,
                MaterialClassification = materialClass,
                InspectionStatus = QocConstants.BatchInspectionStatus.Pending,
                IsImportedToWarehouse = false,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userName,
                CreatedByUserId = userId
            };

            await _db.QocBatches.AddAsync(batch);
            await _db.SaveChangesAsync();

            // Create 3 separate mandatory quality test rows initialized to PENDING
            foreach (var testDef in QocConstants.MandatoryTests)
            {
                await _db.QocBatchTestResults.AddAsync(new QocBatchTestResult
                {
                    QocBatchId = batch.Id,
                    QocShipmentId = shipment.Id,
                    TestType = testDef.TestType,
                    TestNameAr = testDef.NameAr,
                    Result = QocConstants.TestResultStatus.Pending,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync();

            // Reload shipment batches & recalculate summary counts
            await RecalculateShipmentCountsAsync(shipment.Id, keepInProgress: true);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            await BroadcastQocChangedAsync("BATCH_ADDED", shipment.Id, shipment.ShipmentNumber, shipment.InspectionStatus);

            var updated = await _db.QocShipments
                .AsNoTracking()
                .Include(s => s.Batches)
                    .ThenInclude(b => b.TestResults)
                .Include(s => s.Batches)
                    .ThenInclude(b => b.WarehouseBatch)
                .FirstAsync(s => s.Id == shipment.Id);

            return StatusCode(StatusCodes.Status201Created,
                ApiResponse<QocShipmentDto>.Ok(MapShipmentToDto(updated),
                    $"تم إضافة دفعة جديدة ({fullBatchNumber}) وإرفاق الاختبارات الإلزامية الثلاثة (النعومة، الرطوبة، اللون)."));
        }
        catch (DbUpdateException ex)
        {
            await tx.RollbackAsync();
            _logger.LogWarning(ex, "Duplicate or DB constraint error while creating QOC batch {BatchNumber}.", fullBatchNumber);
            return BadRequest(ApiResponse.Fail($"تعذر إنشاء الدفعة ({fullBatchNumber}): رقم الدفعة مستخدم بالفعل."));
        }
    }

    [HttpDelete("shipments/{shipmentId:int}/batches/{batchId:int}")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<QocShipmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteBatch(int shipmentId, int batchId)
    {
        var shipment = await _db.QocShipments.FirstOrDefaultAsync(s => s.Id == shipmentId);
        if (shipment == null)
        {
            return NotFound(ApiResponse.Fail($"الشحنة رقم #{shipmentId} غير موجودة."));
        }

        if (shipment.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed)
        {
            return BadRequest(ApiResponse.Fail("لا يمكن حذف دفعة بعد إنهاء فحص الشحنة."));
        }

        var batch = await _db.QocBatches
            .Include(b => b.TestResults)
            .FirstOrDefaultAsync(b => b.Id == batchId && b.QocShipmentId == shipmentId);

        if (batch == null)
        {
            return NotFound(ApiResponse.Fail($"الدفعة رقم #{batchId} غير موجودة في هذه الشحنة."));
        }

        if (batch.IsImportedToWarehouse)
        {
            return BadRequest(ApiResponse.Fail("لا يمكن حذف دفعة تم استيرادها إلى المستودع."));
        }

        _db.QocBatchTestResults.RemoveRange(batch.TestResults);
        _db.QocBatches.Remove(batch);
        await _db.SaveChangesAsync();

        await RecalculateShipmentCountsAsync(shipment.Id, keepInProgress: false);
        await _db.SaveChangesAsync();

        var updated = await _db.QocShipments
            .AsNoTracking()
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .Include(s => s.Batches)
                .ThenInclude(b => b.WarehouseBatch)
            .FirstAsync(s => s.Id == shipment.Id);

        return Ok(ApiResponse<QocShipmentDto>.Ok(MapShipmentToDto(updated), $"تم حذف الدفعة ({batch.BatchNumber}) بنجاح."));
    }

    // =========================================================================
    // 5. MANDATORY QUALITY TESTS (Smoothness, Moisture, Colour)
    // =========================================================================

    [HttpPut("batches/{batchId:int}/tests")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<QocShipmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateBatchTests(int batchId, [FromBody] UpdateQocBatchTestsRequestDto request)
    {
        if (request == null || request.Tests == null || request.Tests.Count == 0)
        {
            return BadRequest(ApiResponse.Fail("يرجى إرسال نتائج الاختبارات المطلوبة."));
        }

        var batch = await _db.QocBatches
            .Include(b => b.QocShipment)
            .Include(b => b.TestResults)
            .FirstOrDefaultAsync(b => b.Id == batchId);

        if (batch == null)
        {
            return NotFound(ApiResponse.Fail($"الدفعة رقم #{batchId} غير موجودة."));
        }

        if (batch.QocShipment == null || batch.QocShipment.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed)
        {
            return BadRequest(ApiResponse.Fail("تم إنهاء فحص هذه الشحنة بالفعل ولا يمكن تعديل نتائج الاختبارات."));
        }

        var (_, userName, userId) = GetCurrentUser();
        var allowedTypes = QocConstants.MandatoryTests.ToDictionary(t => t.TestType, t => t, StringComparer.OrdinalIgnoreCase);

        foreach (var item in request.Tests)
        {
            var typeNorm = (item.TestType ?? string.Empty).Trim().ToUpperInvariant();
            if (!allowedTypes.TryGetValue(typeNorm, out var testDef))
            {
                return BadRequest(ApiResponse.Fail($"نوع الاختبار غير معروف: {item.TestType}. الاختبارات المعتمدة: SMOOTHNESS, MOISTURE, COLOUR."));
            }

            var resultNorm = (item.Result ?? string.Empty).Trim().ToUpperInvariant();
            if (!QocConstants.IsValidTestResult(resultNorm))
            {
                return BadRequest(ApiResponse.Fail($"نتيجة الاختبار '{testDef.NameAr}' غير صالحة. القيم المسموحة فقط: ACCEPTED (مقبول) أو REJECTED (مرفوض)."));
            }

            var existing = batch.TestResults.FirstOrDefault(t => t.TestType.Equals(testDef.TestType, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = new QocBatchTestResult
                {
                    QocBatchId = batch.Id,
                    QocShipmentId = batch.QocShipmentId,
                    TestType = testDef.TestType,
                    TestNameAr = testDef.NameAr,
                    Result = resultNorm,
                    Notes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim(),
                    TestedBy = userName,
                    TestedByUserId = userId,
                    TestedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                await _db.QocBatchTestResults.AddAsync(existing);
                batch.TestResults.Add(existing);
            }
            else
            {
                existing.Result = resultNorm;
                if (item.Notes != null)
                {
                    existing.Notes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim();
                }
                existing.TestedBy = userName;
                existing.TestedByUserId = userId;
                existing.TestedAt = DateTime.UtcNow;
                existing.UpdatedAt = DateTime.UtcNow;
            }
        }

        // Strict batch acceptance rules:
        // - PENDING when one or more of the 3 mandatory tests have not been completed
        // - REJECTED when all 3 are completed and at least one test is Rejected
        // - ACCEPTED when all 3 tests are Accepted
        batch.InspectionStatus = ComputeBatchInspectionStatus(batch.TestResults);

        await _db.SaveChangesAsync();
        await RecalculateShipmentCountsAsync(batch.QocShipmentId, keepInProgress: true);
        await _db.SaveChangesAsync();

        await BroadcastQocChangedAsync("TESTS_UPDATED", batch.QocShipmentId, batch.QocShipment.ShipmentNumber, batch.QocShipment.InspectionStatus);

        var updated = await _db.QocShipments
            .AsNoTracking()
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .Include(s => s.Batches)
                .ThenInclude(b => b.WarehouseBatch)
            .FirstAsync(s => s.Id == batch.QocShipmentId);

        var statusAr = QocConstants.BatchInspectionStatus.ToArabic(batch.InspectionStatus);
        return Ok(ApiResponse<QocShipmentDto>.Ok(MapShipmentToDto(updated),
            $"تم حفظ نتائج فحص الدفعة ({batch.BatchNumber}) — الحالة الحالية: {statusAr}."));
    }

    // =========================================================================
    // 6. COMPLETE SHIPMENT INSPECTION (إنهاء فحص الشحنة)
    // =========================================================================

    [HttpPost("shipments/{shipmentId:int}/complete")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse<QocShipmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CompleteShipmentInspection(int shipmentId)
    {
        var shipment = await _db.QocShipments
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .FirstOrDefaultAsync(s => s.Id == shipmentId);

        if (shipment == null)
        {
            return NotFound(ApiResponse.Fail($"الشحنة رقم #{shipmentId} غير موجودة."));
        }

        if (shipment.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed)
        {
            return BadRequest(ApiResponse.Fail("تم إنهاء فحص هذه الشحنة بالفعل."));
        }

        if (shipment.Batches == null || shipment.Batches.Count == 0)
        {
            return BadRequest(ApiResponse.Fail("لا يمكن إنهاء فحص الشحنة بدون إضافة دفعة واحدة على الأقل."));
        }

        var incompleteBatches = new List<string>();
        var orderedBatches = shipment.Batches.OrderBy(b => b.Id).ToList();
        for (int i = 0; i < orderedBatches.Count; i++)
        {
            var batch = orderedBatches[i];
            var computed = ComputeBatchInspectionStatus(batch.TestResults);
            if (computed == QocConstants.BatchInspectionStatus.Pending)
            {
                incompleteBatches.Add(orderedBatches.Count > 1
                    ? $"{batch.BatchNumber} (دفعة #{i + 1})"
                    : batch.BatchNumber);
            }
            else
            {
                batch.InspectionStatus = computed;
            }
        }

        if (incompleteBatches.Count > 0)
        {
            return BadRequest(ApiResponse.Fail(
                $"لا يمكن إنهاء فحص الشحنة قبل استكمال الاختبارات الإلزامية الثلاثة (النعومة، الرطوبة، اللون) لكل دفعة. الدفعات غير المكتملة: {string.Join("، ", incompleteBatches)}"));
        }

        var (_, userName, userId) = GetCurrentUser();

        shipment.TotalBatchesCount = shipment.Batches.Count;
        shipment.AcceptedBatchesCount = shipment.Batches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Accepted);
        shipment.RejectedBatchesCount = shipment.Batches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Rejected);
        shipment.PendingBatchesCount = 0;
        shipment.InspectionStatus = QocConstants.ShipmentInspectionStatus.Completed;
        shipment.WarehouseImportStatus = shipment.AcceptedBatchesCount > 0
            ? QocConstants.ShipmentImportStatus.AvailableForImport
            : QocConstants.ShipmentImportStatus.AllBatchesRejected;
        shipment.CompletedAt = DateTime.UtcNow;
        shipment.CompletedBy = userName;
        shipment.CompletedByUserId = userId;

        await _db.SaveChangesAsync();

        _logger.LogInformation("QOC Shipment {ShipmentNumber} completed by {User}. Accepted={Accepted}, Rejected={Rejected}, ImportStatus={ImportStatus}.",
            shipment.ShipmentNumber, userName, shipment.AcceptedBatchesCount, shipment.RejectedBatchesCount, shipment.WarehouseImportStatus);

        await BroadcastQocChangedAsync("SHIPMENT_COMPLETED", shipment.Id, shipment.ShipmentNumber, shipment.InspectionStatus);
        try
        {
            await _hubContext.Clients.All.SendAsync("OnWarehouseInventoryChanged", new
            {
                Action = "QOC_SHIPMENT_COMPLETED",
                ShipmentId = shipment.Id,
                ShipmentNumber = shipment.ShipmentNumber,
                ImportStatus = shipment.WarehouseImportStatus,
                Timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR broadcast to Warehouse failed for QOC shipment {ShipmentNumber}.", shipment.ShipmentNumber);
        }

        var updated = await _db.QocShipments
            .AsNoTracking()
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .Include(s => s.Batches)
                .ThenInclude(b => b.WarehouseBatch)
            .FirstAsync(s => s.Id == shipment.Id);

        var dispRef = !string.IsNullOrWhiteSpace(shipment.ShipmentReference) ? shipment.ShipmentReference : shipment.ShipmentNumber;
        var msg = shipment.AcceptedBatchesCount > 0
            ? $"تم إنهاء فحص الشحنة ({dispRef}) بنجاح! مقبول: {shipment.AcceptedBatchesCount} | مرفوض: {shipment.RejectedBatchesCount}. الشحنة متاحة الآن لقسم المستودعات للاستيراد والوزن."
            : $"تم إنهاء فحص الشحنة ({dispRef}) — جميع الدفعات ({shipment.RejectedBatchesCount}) مرفوضة ولن تُضاف إلى المخزون القابل للاستخدام.";

        return Ok(ApiResponse<QocShipmentDto>.Ok(MapShipmentToDto(updated), msg));
    }

    // =========================================================================
    // 7. COMPLETED SHIPMENTS FOR WAREHOUSE IMPORT (Read-only for Warehouse)
    // =========================================================================

    [HttpGet("completed-shipments")]
    [Authorize(Policy = "QocOrStorageAccess")]
    [ProducesResponseType(typeof(ApiResponse<List<QocShipmentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCompletedShipmentsForWarehouse([FromQuery] bool includeClosed = true)
    {
        var list = await QueryCompletedShipmentsForWarehouseAsync(_db, includeClosed);
        return Ok(ApiResponse<List<QocShipmentDto>>.Ok(list));
    }

    [HttpGet("completed-shipments/{id:int}")]
    [Authorize(Policy = "QocOrStorageAccess")]
    [ProducesResponseType(typeof(ApiResponse<QocShipmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCompletedShipmentById(int id)
    {
        var shipment = await _db.QocShipments
            .AsNoTracking()
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .Include(s => s.Batches)
                .ThenInclude(b => b.WarehouseBatch)
            .FirstOrDefaultAsync(s => s.Id == id && s.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed);

        if (shipment == null)
        {
            return NotFound(ApiResponse.Fail("الشحنة غير موجودة أو لم يكتمل فحص ضبط الجودة (QOC) لها بعد."));
        }

        return Ok(ApiResponse<QocShipmentDto>.Ok(MapShipmentToDto(shipment)));
    }

    // =========================================================================
    // 8. SHARED HELPERS & MAPPERS
    // =========================================================================

    public static async Task<List<QocShipmentDto>> QueryCompletedShipmentsForWarehouseAsync(FaceStoneDbContext db, bool includeClosed = true)
    {
        var query = db.QocShipments
            .AsNoTracking()
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .Include(s => s.Batches)
                .ThenInclude(b => b.WarehouseBatch)
            .Where(s => s.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed);

        if (!includeClosed)
        {
            query = query.Where(s =>
                s.WarehouseImportStatus == QocConstants.ShipmentImportStatus.AvailableForImport ||
                s.WarehouseImportStatus == QocConstants.ShipmentImportStatus.PartiallyImported);
        }

        var shipments = await query
            .OrderByDescending(s => s.CompletedAt ?? s.CreatedAt)
            .ThenByDescending(s => s.Id)
            .Take(200)
            .ToListAsync();

        return shipments.Select(MapShipmentToDto).ToList();
    }

    public static string ComputeBatchInspectionStatus(IEnumerable<QocBatchTestResult>? testResults)
    {
        var list = (testResults ?? Enumerable.Empty<QocBatchTestResult>()).ToList();
        foreach (var def in QocConstants.MandatoryTests)
        {
            var match = list.FirstOrDefault(t => t.TestType.Equals(def.TestType, StringComparison.OrdinalIgnoreCase));
            if (match == null || (match.Result != QocConstants.TestResultStatus.Accepted && match.Result != QocConstants.TestResultStatus.Rejected))
            {
                return QocConstants.BatchInspectionStatus.Pending;
            }
        }

        if (list.Any(t =>
            QocConstants.MandatoryTests.Any(def => def.TestType.Equals(t.TestType, StringComparison.OrdinalIgnoreCase)) &&
            t.Result == QocConstants.TestResultStatus.Rejected))
        {
            return QocConstants.BatchInspectionStatus.Rejected;
        }

        return QocConstants.BatchInspectionStatus.Accepted;
    }

    private async Task RecalculateShipmentCountsAsync(int shipmentId, bool keepInProgress)
    {
        var shipment = await _db.QocShipments
            .Include(s => s.Batches)
                .ThenInclude(b => b.TestResults)
            .FirstOrDefaultAsync(s => s.Id == shipmentId);
        if (shipment == null) return;

        foreach (var b in shipment.Batches)
        {
            b.InspectionStatus = ComputeBatchInspectionStatus(b.TestResults);
        }

        shipment.TotalBatchesCount = shipment.Batches.Count;
        shipment.AcceptedBatchesCount = shipment.Batches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Accepted);
        shipment.RejectedBatchesCount = shipment.Batches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Rejected);
        shipment.PendingBatchesCount = shipment.Batches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Pending);

        if (shipment.InspectionStatus != QocConstants.ShipmentInspectionStatus.Completed)
        {
            shipment.InspectionStatus = shipment.TotalBatchesCount > 0 || keepInProgress
                ? QocConstants.ShipmentInspectionStatus.InProgress
                : QocConstants.ShipmentInspectionStatus.AwaitingInspection;
            shipment.WarehouseImportStatus = QocConstants.ShipmentImportStatus.AwaitingQocInspection;
        }
        else
        {
            shipment.WarehouseImportStatus = ComputeShipmentImportStatus(shipment);
        }
    }

    public static string ComputeShipmentImportStatus(QocShipment shipment)
    {
        if (shipment.InspectionStatus != QocConstants.ShipmentInspectionStatus.Completed)
            return QocConstants.ShipmentImportStatus.AwaitingQocInspection;

        var acceptedBatches = (shipment.Batches ?? Enumerable.Empty<QocBatch>())
            .Where(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Accepted)
            .ToList();

        if (acceptedBatches.Count == 0)
            return QocConstants.ShipmentImportStatus.AllBatchesRejected;

        var importedCount = acceptedBatches.Count(b => b.IsImportedToWarehouse);
        if (importedCount == 0)
            return QocConstants.ShipmentImportStatus.AvailableForImport;
        if (importedCount >= acceptedBatches.Count)
            return QocConstants.ShipmentImportStatus.FullyImported;

        return QocConstants.ShipmentImportStatus.PartiallyImported;
    }

    /// <summary>
    /// Atomically reserves the next globally unique QOC Shipment Reference number (1 -> QOC-0001).
    /// Must be called inside an active database transaction. Never decremented or reused.
    /// </summary>
    private async Task<int> ReserveNextGlobalShipmentReferenceNumberAsync()
    {
        var nextValParam = new Microsoft.Data.SqlClient.SqlParameter("@nextVal", System.Data.SqlDbType.Int)
        {
            Direction = System.Data.ParameterDirection.Output
        };
        var seqNameParam = new Microsoft.Data.SqlClient.SqlParameter("@seqName", "SHIPMENT_REF");

        await _db.Database.ExecuteSqlRawAsync(@"
            UPDATE QocSequences WITH (UPDLOCK, ROWLOCK)
            SET @nextVal = NextValue, NextValue = NextValue + 1, UpdatedAt = GETUTCDATE()
            WHERE SequenceName = @seqName;
            IF @@ROWCOUNT = 0
            BEGIN
                INSERT INTO QocSequences (SequenceName, NextValue, UpdatedAt) VALUES (@seqName, 2, GETUTCDATE());
                SET @nextVal = 1;
            END", seqNameParam, nextValParam);

        return (int)nextValParam.Value;
    }

    /// <summary>
    /// Atomically reserves the next independent sequence number for a specific QOC supplier (1 -> S-01, A-01...).
    /// Must be called inside an active database transaction. Never decremented or reused.
    /// </summary>
    private async Task<int> ReserveNextSupplierShipmentSequenceAsync(int qocSupplierId)
    {
        var nextValParam = new Microsoft.Data.SqlClient.SqlParameter("@nextVal", System.Data.SqlDbType.Int)
        {
            Direction = System.Data.ParameterDirection.Output
        };
        var supIdParam = new Microsoft.Data.SqlClient.SqlParameter("@supId", qocSupplierId);

        await _db.Database.ExecuteSqlRawAsync(@"
            UPDATE QocSupplierSequences WITH (UPDLOCK, ROWLOCK)
            SET @nextVal = NextSequenceNumber, NextSequenceNumber = NextSequenceNumber + 1, UpdatedAt = GETUTCDATE()
            WHERE QocSupplierId = @supId;
            IF @@ROWCOUNT = 0
            BEGIN
                INSERT INTO QocSupplierSequences (QocSupplierId, NextSequenceNumber, UpdatedAt) VALUES (@supId, 2, GETUTCDATE());
                SET @nextVal = 1;
            END", supIdParam, nextValParam);

        return (int)nextValParam.Value;
    }

    private async Task BroadcastQocChangedAsync(string action, int shipmentId, string shipmentNumber, string status)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("OnDepartmentDataChanged", new
            {
                Department = "QOC",
                Action = action,
                ShipmentId = shipmentId,
                ShipmentNumber = shipmentNumber,
                Status = status,
                Timestamp = DateTime.UtcNow
            });
            await _hubContext.Clients.All.SendAsync("OnQocShipmentChanged", new
            {
                Action = action,
                ShipmentId = shipmentId,
                ShipmentNumber = shipmentNumber,
                Status = status,
                Timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast QOC SignalR notification for {ShipmentNumber}.", shipmentNumber);
        }
    }

    public static QocShipmentDto MapShipmentToDto(QocShipment s)
    {
        var orderedBatches = (s.Batches ?? Enumerable.Empty<QocBatch>())
            .OrderBy(b => b.Id)
            .Select(b => MapBatchToDto(b, s))
            .ToList();

        var total = orderedBatches.Count;
        var accepted = orderedBatches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Accepted);
        var rejected = orderedBatches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Rejected);
        var pending = orderedBatches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Pending);
        var imported = orderedBatches.Count(b => b.IsImportedToWarehouse);
        var remainingAcceptable = orderedBatches.Count(b => b.InspectionStatus == QocConstants.BatchInspectionStatus.Accepted && !b.IsImportedToWarehouse);

        var isCompleted = s.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed;
        var batchPrefix = !string.IsNullOrWhiteSpace(s.SupplierShipmentSequence) ? s.SupplierShipmentSequence : s.SupplierCode;

        return new QocShipmentDto
        {
            Id = s.Id,
            ShipmentNumber = s.ShipmentNumber,
            ShipmentReference = s.ShipmentReference,
            SupplierShipmentSequenceNumber = s.SupplierShipmentSequenceNumber,
            SupplierShipmentSequence = s.SupplierShipmentSequence,
            BatchPrefix = batchPrefix,
            IsLegacyRecord = string.IsNullOrWhiteSpace(s.ShipmentReference) || string.IsNullOrWhiteSpace(s.SupplierShipmentSequence) || !s.RawMaterialId.HasValue,
            QocSupplierId = s.QocSupplierId,
            SupplierCode = s.SupplierCode,
            SupplierName = s.SupplierName,
            RawMaterialId = s.RawMaterialId,
            MaterialName = s.MaterialName,
            MaterialClassification = s.MaterialClassification,
            MaterialClassificationAr = !string.IsNullOrWhiteSpace(s.MaterialClassification) ? MaterialProcessType.ToArabic(s.MaterialClassification) : null,
            RegistrationDate = s.RegistrationDate,
            Notes = s.Notes,
            InspectionStatus = s.InspectionStatus,
            InspectionStatusAr = QocConstants.ShipmentInspectionStatus.ToArabic(s.InspectionStatus),
            WarehouseImportStatus = s.WarehouseImportStatus,
            WarehouseImportStatusAr = QocConstants.ShipmentImportStatus.ToArabic(s.WarehouseImportStatus),
            TotalBatchesCount = total,
            AcceptedBatchesCount = accepted,
            RejectedBatchesCount = rejected,
            PendingBatchesCount = pending,
            ImportedBatchesCount = imported,
            RemainingAcceptableBatchesCount = remainingAcceptable,
            CanCompleteInspection = !isCompleted && total > 0 && pending == 0,
            CompletedAt = s.CompletedAt,
            CompletedBy = s.CompletedBy,
            CreatedAt = s.CreatedAt,
            CreatedBy = s.CreatedBy,
            Batches = orderedBatches
        };
    }

    public static QocBatchDto MapBatchToDto(QocBatch b, QocShipment? shipment = null)
    {
        var rawTests = (b.TestResults ?? Enumerable.Empty<QocBatchTestResult>()).ToList();
        var orderedTests = new List<QocBatchTestResultDto>();

        foreach (var def in QocConstants.MandatoryTests)
        {
            var match = rawTests.FirstOrDefault(t => t.TestType.Equals(def.TestType, StringComparison.OrdinalIgnoreCase));
            orderedTests.Add(new QocBatchTestResultDto
            {
                Id = match?.Id ?? 0,
                QocBatchId = b.Id,
                QocShipmentId = b.QocShipmentId,
                TestType = def.TestType,
                TestNameAr = def.NameAr,
                TestNameEn = def.NameEn,
                Result = match?.Result ?? QocConstants.TestResultStatus.Pending,
                ResultAr = QocConstants.TestResultStatus.ToArabic(match?.Result ?? QocConstants.TestResultStatus.Pending),
                Notes = match?.Notes,
                TestedBy = match?.TestedBy,
                TestedAt = match?.TestedAt,
                UpdatedAt = match?.UpdatedAt ?? b.CreatedAt
            });
        }

        var completedCount = orderedTests.Count(t => t.Result == QocConstants.TestResultStatus.Accepted || t.Result == QocConstants.TestResultStatus.Rejected);
        var acceptedCount = orderedTests.Count(t => t.Result == QocConstants.TestResultStatus.Accepted);
        var rejectedCount = orderedTests.Count(t => t.Result == QocConstants.TestResultStatus.Rejected);
        var status = ComputeBatchInspectionStatus(rawTests);
        var shipmentCompleted = (shipment ?? b.QocShipment)?.InspectionStatus == QocConstants.ShipmentInspectionStatus.Completed;

        return new QocBatchDto
        {
            Id = b.Id,
            QocShipmentId = b.QocShipmentId,
            ShipmentNumber = (shipment ?? b.QocShipment)?.ShipmentNumber ?? string.Empty,
            ShipmentReference = (shipment ?? b.QocShipment)?.ShipmentReference,
            SupplierShipmentSequence = (shipment ?? b.QocShipment)?.SupplierShipmentSequence,
            QocSupplierId = b.QocSupplierId,
            SupplierCode = b.SupplierCode,
            SupplierName = b.SupplierName,
            BatchSequenceInput = b.BatchSequenceInput,
            BatchNumber = b.BatchNumber,
            RawMaterialId = b.RawMaterialId,
            MaterialName = b.MaterialName,
            MaterialClassification = b.MaterialClassification,
            InspectionStatus = status,
            InspectionStatusAr = QocConstants.BatchInspectionStatus.ToArabic(status),
            CompletedTestsCount = completedCount,
            AcceptedTestsCount = acceptedCount,
            RejectedTestsCount = rejectedCount,
            HasAnyRejectedTest = rejectedCount > 0,
            IsImportedToWarehouse = b.IsImportedToWarehouse,
            ImportedAt = b.ImportedAt,
            WarehouseBatchId = b.WarehouseBatchId,
            WarehouseInitialQuantity = b.WarehouseBatch?.InitialQuantity,
            StorageOperationId = b.StorageOperationId,
            CanBeImported = shipmentCompleted && status == QocConstants.BatchInspectionStatus.Accepted && !b.IsImportedToWarehouse,
            Notes = b.Notes,
            CreatedAt = b.CreatedAt,
            CreatedBy = b.CreatedBy,
            TestResults = orderedTests
        };
    }
}
