using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FaceStone.Web.Models;

/// <summary>
/// Inventory item belonging strictly to Mechanical Store ("MECHANICAL"),
/// Electrical Store ("ELECTRICAL"), or Motors Store ("MOTORS").
/// AvailableQuantity is TotalQuantity - BorrowedQuantity - IssuedQuantity when WORKING,
/// or 0 when BROKEN / MAINTENANCE.
/// </summary>
public class WarehouseStoreItem
{
    public int Id { get; set; }

    /// <summary>
    /// Strictly "MECHANICAL", "ELECTRICAL", or "MOTORS"
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string StoreType { get; set; } = string.Empty;

    /// <summary>
    /// Stable key for idempotent one-time initial inventory seeding (null for manually added items).
    /// </summary>
    [MaxLength(120)]
    public string? ImportKey { get; set; }

    [Required]
    [MaxLength(250)]
    public string ItemName { get; set; } = string.Empty;

    [Required]
    [MaxLength(250)]
    public string NormalizedItemName { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalQuantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal BorrowedQuantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal IssuedQuantity { get; set; }

    [NotMapped]
    public decimal AvailableQuantity =>
        string.Equals(ConditionStatus, "WORKING", StringComparison.OrdinalIgnoreCase)
            ? TotalQuantity - BorrowedQuantity - IssuedQuantity
            : 0m;

    /// <summary>
    /// Item/Motor operational condition: "WORKING" (سليم), "BROKEN" (عطلان), or "MAINTENANCE" (صيانة).
    /// Non-WORKING items are excluded from available stock and cannot be borrowed or permanently issued.
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string ConditionStatus { get; set; } = "WORKING";

    [MaxLength(500)]
    public string? ConditionDetails { get; set; }

    public DateTime? ConditionUpdatedAt { get; set; }

    [MaxLength(150)]
    public string? ConditionUpdatedBy { get; set; }

    [Required]
    [MaxLength(40)]
    public string Unit { get; set; } = "قطعة";

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }

    public bool IsInitialSeed { get; set; }

    [Required]
    [MaxLength(150)]
    public string CreatedBy { get; set; } = string.Empty;

    public Guid? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    [MaxLength(150)]
    public string? UpdatedBy { get; set; }

    public ICollection<WarehouseStoreIssueRecord> IssueRecords { get; set; } = new List<WarehouseStoreIssueRecord>();

    public ICollection<WarehouseStoreAdjustmentRecord> AdjustmentRecords { get; set; } = new List<WarehouseStoreAdjustmentRecord>();

    public ICollection<WarehouseStoreReturnRecord> ReturnRecords { get; set; } = new List<WarehouseStoreReturnRecord>();

    public ICollection<WarehouseStoreConditionHistoryRecord> ConditionHistoryRecords { get; set; } = new List<WarehouseStoreConditionHistoryRecord>();
}

/// <summary>
/// Dedicated employee directory for Warehouse Mechanical & Electrical Store
/// equipment lending/issuance transactions. Completely decoupled from login
/// accounts (Users): entries here do NOT create passwords, roles, or access.
/// Optionally links to an existing Users.Id via LinkedUserId when an employee
/// already holds a system account.
/// </summary>
public class WarehouseStoreEmployee
{
    public int Id { get; set; }

    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string NormalizedFullName { get; set; } = string.Empty;

    public int DisplayOrder { get; set; }

    public Guid? LinkedUserId { get; set; }

    [MaxLength(100)]
    public string? Department { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<WarehouseStoreIssueRecord> IssueRecords { get; set; } = new List<WarehouseStoreIssueRecord>();
}

/// <summary>
/// Permanent issuance or temporary borrowing record from Mechanical or Electrical Store.
/// </summary>
public class WarehouseStoreIssueRecord
{
    public int Id { get; set; }

    public int StoreItemId { get; set; }
    public WarehouseStoreItem? StoreItem { get; set; }

    [Required]
    [MaxLength(30)]
    public string StoreType { get; set; } = string.Empty;

    /// <summary>
    /// Strictly "BORROW" (Temporary Borrowing) or "PERMANENT" (Permanent Use)
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string IssueType { get; set; } = "PERMANENT";

    [Required]
    [MaxLength(250)]
    public string ItemNameSnapshot { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string UnitSnapshot { get; set; } = "قطعة";

    public Guid EmployeeUserId { get; set; }

    /// <summary>
    /// Optional FK reference to dedicated WarehouseStoreEmployees directory.
    /// </summary>
    public int? StoreEmployeeId { get; set; }
    public WarehouseStoreEmployee? StoreEmployee { get; set; }

    [Required]
    [MaxLength(150)]
    public string EmployeeName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? EmployeeUsername { get; set; }

    [MaxLength(100)]
    public string? EmployeeDepartment { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal QuantityIssued { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal ReturnedQuantity { get; set; }

    public DateTime IssuedAt { get; set; }

    public DateTime? ExpectedReturnDate { get; set; }

    public DateTime? ActualReturnAt { get; set; }

    [MaxLength(1000)]
    public string? ReturnNotes { get; set; }

    /// <summary>
    /// "BORROWED" | "PARTIALLY_RETURNED" | "RETURNED" | "PERMANENTLY_ISSUED"
    /// </summary>
    [Required]
    [MaxLength(40)]
    public string Status { get; set; } = "PERMANENTLY_ISSUED";

    [Required]
    [MaxLength(500)]
    public string Purpose { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }

    [Required]
    [MaxLength(150)]
    public string IssuedBy { get; set; } = string.Empty;

    public Guid? IssuedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<WarehouseStoreReturnRecord> ReturnRecords { get; set; } = new List<WarehouseStoreReturnRecord>();
}

/// <summary>
/// Individual return transaction linked to a temporary borrowing issue record (supports partial returns).
/// </summary>
public class WarehouseStoreReturnRecord
{
    public int Id { get; set; }

    public int IssueRecordId { get; set; }
    public WarehouseStoreIssueRecord? IssueRecord { get; set; }

    public int StoreItemId { get; set; }
    public WarehouseStoreItem? StoreItem { get; set; }

    [Required]
    [MaxLength(30)]
    public string StoreType { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal ReturnedQuantity { get; set; }

    public DateTime ReturnedAt { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }

    [Required]
    [MaxLength(150)]
    public string RecordedBy { get; set; } = string.Empty;

    public Guid? RecordedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Explicit audit trail for inventory stock adjustments (Additional Stock, Damaged, Lost, Physical Correction).
/// </summary>
public class WarehouseStoreAdjustmentRecord
{
    public int Id { get; set; }

    public int StoreItemId { get; set; }
    public WarehouseStoreItem? StoreItem { get; set; }

    [Required]
    [MaxLength(30)]
    public string StoreType { get; set; } = string.Empty;

    [Required]
    [MaxLength(250)]
    public string ItemNameSnapshot { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string UnitSnapshot { get; set; } = "قطعة";

    /// <summary>
    /// ADDITIONAL_STOCK | DAMAGED | LOST | PHYSICAL_CORRECTION
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string AdjustmentType { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Quantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal QuantityDelta { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal PreviousTotalQuantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal NewTotalQuantity { get; set; }

    public DateTime AdjustmentAt { get; set; }

    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    public Guid? ResponsibleEmployeeUserId { get; set; }

    [Required]
    [MaxLength(150)]
    public string ResponsibleEmployeeName { get; set; } = string.Empty;

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }

    [Required]
    [MaxLength(150)]
    public string RecordedBy { get; set; } = string.Empty;

    public Guid? RecordedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Audit history for condition transitions on Warehouse store items (primarily Motors: WORKING / BROKEN / MAINTENANCE).
/// </summary>
public class WarehouseStoreConditionHistoryRecord
{
    public int Id { get; set; }

    public int StoreItemId { get; set; }
    public WarehouseStoreItem? StoreItem { get; set; }

    [Required]
    [MaxLength(30)]
    public string StoreType { get; set; } = string.Empty;

    [Required]
    [MaxLength(250)]
    public string ItemNameSnapshot { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string PreviousCondition { get; set; } = "WORKING";

    [Required]
    [MaxLength(30)]
    public string NewCondition { get; set; } = "WORKING";

    [MaxLength(500)]
    public string? ConditionDetails { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }

    [Required]
    [MaxLength(150)]
    public string ChangedBy { get; set; } = string.Empty;

    public Guid? ChangedByUserId { get; set; }

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
