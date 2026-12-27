using System;
using System.Collections.Generic;
using System.Linq;

namespace FaceStone.Web.Models;

/// <summary>
/// Standardized supplier codes for incoming raw-material inspection in QOC department.
/// Arbitrary supplier codes are not permitted.
/// </summary>
public enum QocSupplierCode
{
    S,
    A,
    M,
    AL
}

/// <summary>
/// Master-data definitions for QOC suppliers and mandatory quality tests.
/// </summary>
public static class QocConstants
{
    public sealed record SupplierDefinition(QocSupplierCode EnumValue, string Code, string NameAr, int DisplayOrder, string? MatchLegacyName);

    public static readonly IReadOnlyList<SupplierDefinition> Suppliers = new[]
    {
        new SupplierDefinition(QocSupplierCode.S, "S", "إسلام مكاوي", 1, "إسلام مكاوي"),
        new SupplierDefinition(QocSupplierCode.A, "A", "أحمد مصطفى", 2, "أحمد مصطفى"),
        new SupplierDefinition(QocSupplierCode.M, "M", "محمود جمال", 3, "محمود جمال"),
        new SupplierDefinition(QocSupplierCode.AL, "AL", "علاء صديق", 4, "علاء")
    };

    public sealed record QualityTestDefinition(string TestType, string NameAr, string NameEn, int Order);

    public static readonly IReadOnlyList<QualityTestDefinition> MandatoryTests = new[]
    {
        new QualityTestDefinition("SMOOTHNESS", "النعومة", "Smoothness", 1),
        new QualityTestDefinition("MOISTURE", "الرطوبة", "Moisture", 2),
        new QualityTestDefinition("COLOUR", "اللون", "Colour", 3)
    };

    public static bool IsValidSupplierCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return false;
        var norm = code.Trim().ToUpperInvariant();
        return Suppliers.Any(s => s.Code.Equals(norm, StringComparison.OrdinalIgnoreCase));
    }

    public static SupplierDefinition? FindSupplierByCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        return Suppliers.FirstOrDefault(s => s.Code.Equals(norm, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsValidTestResult(string? result)
    {
        if (string.IsNullOrWhiteSpace(result)) return false;
        var norm = result.Trim().ToUpperInvariant();
        return norm == "ACCEPTED" || norm == "REJECTED";
    }

    public static class ShipmentInspectionStatus
    {
        public const string AwaitingInspection = "AWAITING_INSPECTION";
        public const string InProgress = "INSPECTION_IN_PROGRESS";
        public const string Completed = "COMPLETED";

        public static string ToArabic(string? status) => (status ?? string.Empty).ToUpperInvariant() switch
        {
            AwaitingInspection => "في انتظار فحص ضبط الجودة",
            InProgress => "جاري الفحص",
            Completed => "اكتمل فحص ضبط الجودة",
            _ => status ?? "غير محدد"
        };
    }

    public static class ShipmentImportStatus
    {
        public const string AwaitingQocInspection = "AWAITING_QOC_INSPECTION";
        public const string AvailableForImport = "AVAILABLE_FOR_IMPORT";
        public const string PartiallyImported = "PARTIALLY_IMPORTED";
        public const string FullyImported = "FULLY_IMPORTED";
        public const string AllBatchesRejected = "ALL_BATCHES_REJECTED";

        public static string ToArabic(string? status) => (status ?? string.Empty).ToUpperInvariant() switch
        {
            AwaitingQocInspection => "بانتظار فحص ضبط الجودة",
            AvailableForImport => "متاح للاستيراد بالمستودع",
            PartiallyImported => "مستورد جزئياً",
            FullyImported => "مستورد بالكامل",
            AllBatchesRejected => "جميع الدفعات مرفوضة",
            _ => status ?? "غير محدد"
        };
    }

    public static class BatchInspectionStatus
    {
        public const string Pending = "PENDING";
        public const string Accepted = "ACCEPTED";
        public const string Rejected = "REJECTED";

        public static string ToArabic(string? status) => (status ?? string.Empty).ToUpperInvariant() switch
        {
            Pending => "معلق (غير مكتمل)",
            Accepted => "مقبول",
            Rejected => "مرفوض",
            _ => status ?? "غير محدد"
        };
    }

    public static class TestResultStatus
    {
        public const string Pending = "PENDING";
        public const string Accepted = "ACCEPTED";
        public const string Rejected = "REJECTED";

        public static string ToArabic(string? status) => (status ?? string.Empty).ToUpperInvariant() switch
        {
            Pending => "لم يُفحص بعد",
            Accepted => "مقبول",
            Rejected => "مرفوض",
            _ => status ?? "غير محدد"
        };
    }
}

/// <summary>
/// QOC Supplier master-data table (الموردون المعتمدون في ضبط الجودة).
/// Stores fixed supplier codes (S, A, M, AL) and Arabic names.
/// </summary>
public class QocSupplier
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public int? LinkedSupplierId { get; set; }
    public Supplier? LinkedSupplier { get; set; }
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<QocShipment> Shipments { get; set; } = new List<QocShipment>();
    public ICollection<QocBatch> Batches { get; set; } = new List<QocBatch>();
}

/// <summary>
/// Global concurrency-safe sequence counter for QOC Shipment Reference numbers (e.g. QOC-0001).
/// Never decremented or reused when shipments are cancelled or deleted.
/// </summary>
public class QocSequence
{
    public string SequenceName { get; set; } = string.Empty;
    public int NextValue { get; set; } = 1;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Independent per-supplier shipment sequence counter (e.g. S-01, S-02 / A-01, A-02 / M-01 / AL-01).
/// Never decremented or reused when shipments are cancelled or deleted.
/// </summary>
public class QocSupplierSequence
{
    public int QocSupplierId { get; set; }
    public QocSupplier? QocSupplier { get; set; }
    public int NextSequenceNumber { get; set; } = 1;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Incoming raw-material shipment registered and inspected by QOC Employee.
/// Intentionally contains NO weight or weighbridge fields (Warehouse responsibility).
/// </summary>
public class QocShipment
{
    public int Id { get; set; }

    /// <summary>
    /// Auto-generated legacy shipment identification number (e.g. QOC-SHP-2026-0001) retained for compatibility.
    /// For new shipments, ShipmentReference (QOC-0001) is the primary tracking identifier.
    /// </summary>
    public string ShipmentNumber { get; set; } = string.Empty;

    /// <summary>
    /// Globally unique QOC Shipment Reference Number across all suppliers (e.g. QOC-0001, QOC-0002).
    /// Nullable solely to protect pre-existing legacy shipment records without inventing data.
    /// </summary>
    public string? ShipmentReference { get; set; }

    /// <summary>
    /// Numeric independent sequence assigned per supplier (1, 2, 3...).
    /// Nullable solely to protect pre-existing legacy shipment records without inventing data.
    /// </summary>
    public int? SupplierShipmentSequenceNumber { get; set; }

    /// <summary>
    /// Formatted supplier-specific shipment sequence (e.g. S-01, S-02, A-01, M-01, AL-01).
    /// Shared as prefix by all batches created under this shipment.
    /// </summary>
    public string? SupplierShipmentSequence { get; set; }

    public int QocSupplierId { get; set; }
    public QocSupplier? QocSupplier { get; set; }

    /// <summary>
    /// Snapshot of master-data supplier code (S | A | M | AL)
    /// </summary>
    public string SupplierCode { get; set; } = string.Empty;

    /// <summary>
    /// Snapshot of master-data Arabic supplier name
    /// </summary>
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>
    /// Mandatory single raw material selected for the entire shipment.
    /// All batches created under this shipment automatically inherit this material.
    /// Nullable at DB level solely to protect pre-existing legacy records.
    /// </summary>
    public int? RawMaterialId { get; set; }
    public RawMaterial? RawMaterial { get; set; }
    public string? MaterialName { get; set; }
    public string? MaterialClassification { get; set; }

    public DateTime RegistrationDate { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }

    /// <summary>
    /// AWAITING_INSPECTION | INSPECTION_IN_PROGRESS | COMPLETED
    /// </summary>
    public string InspectionStatus { get; set; } = QocConstants.ShipmentInspectionStatus.AwaitingInspection;

    /// <summary>
    /// AWAITING_QOC_INSPECTION | AVAILABLE_FOR_IMPORT | PARTIALLY_IMPORTED | FULLY_IMPORTED | ALL_BATCHES_REJECTED
    /// </summary>
    public string WarehouseImportStatus { get; set; } = QocConstants.ShipmentImportStatus.AwaitingQocInspection;

    public int TotalBatchesCount { get; set; }
    public int AcceptedBatchesCount { get; set; }
    public int RejectedBatchesCount { get; set; }
    public int PendingBatchesCount { get; set; }

    public DateTime? CompletedAt { get; set; }
    public string? CompletedBy { get; set; }
    public Guid? CompletedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;
    public Guid? CreatedByUserId { get; set; }

    public ICollection<QocBatch> Batches { get; set; } = new List<QocBatch>();
}

/// <summary>
/// Individual batch created under a QOC incoming shipment.
/// BatchNumber is generated strictly as "{SupplierCode}-{BatchSequenceInput}" (e.g. S-001).
/// Contains NO weight fields (weighing belongs exclusively to Warehouse).
/// </summary>
public class QocBatch
{
    public int Id { get; set; }

    public int QocShipmentId { get; set; }
    public QocShipment? QocShipment { get; set; }

    public int QocSupplierId { get; set; }
    public QocSupplier? QocSupplier { get; set; }

    public string SupplierCode { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>
    /// Sequential batch identifier entered by QOC employee WITHOUT supplier prefix (e.g. "001")
    /// </summary>
    public string BatchSequenceInput { get; set; } = string.Empty;

    /// <summary>
    /// Globally unique generated batch number (e.g. "S-001", "A-001", "M-001", "AL-001")
    /// </summary>
    public string BatchNumber { get; set; } = string.Empty;

    /// <summary>
    /// Optional raw material selection (independent of supplier selection)
    /// </summary>
    public int? RawMaterialId { get; set; }
    public RawMaterial? RawMaterial { get; set; }
    public string? MaterialName { get; set; }
    public string? MaterialClassification { get; set; }

    /// <summary>
    /// PENDING | ACCEPTED | REJECTED
    /// Computed strictly from the 3 mandatory quality tests.
    /// </summary>
    public string InspectionStatus { get; set; } = QocConstants.BatchInspectionStatus.Pending;

    public bool IsImportedToWarehouse { get; set; }
    public DateTime? ImportedAt { get; set; }

    public int? WarehouseBatchId { get; set; }
    public WarehouseBatch? WarehouseBatch { get; set; }

    public int? StorageOperationId { get; set; }
    public StorageOperation? StorageOperation { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;
    public Guid? CreatedByUserId { get; set; }

    public ICollection<QocBatchTestResult> TestResults { get; set; } = new List<QocBatchTestResult>();
}

/// <summary>
/// Separate database record for each mandatory quality test per batch:
/// SMOOTHNESS (النعومة), MOISTURE (الرطوبة), COLOUR (اللون).
/// </summary>
public class QocBatchTestResult
{
    public int Id { get; set; }

    public int QocBatchId { get; set; }
    public QocBatch? QocBatch { get; set; }

    /// <summary>
    /// Direct FK to parent QOC shipment for audit integrity & querying
    /// </summary>
    public int QocShipmentId { get; set; }
    public QocShipment? QocShipment { get; set; }

    /// <summary>
    /// SMOOTHNESS | MOISTURE | COLOUR
    /// </summary>
    public string TestType { get; set; } = string.Empty;

    /// <summary>
    /// النعومة | الرطوبة | اللون
    /// </summary>
    public string TestNameAr { get; set; } = string.Empty;

    /// <summary>
    /// PENDING | ACCEPTED | REJECTED
    /// </summary>
    public string Result { get; set; } = QocConstants.TestResultStatus.Pending;

    public string? Notes { get; set; }

    public string? TestedBy { get; set; }
    public Guid? TestedByUserId { get; set; }
    public DateTime? TestedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
