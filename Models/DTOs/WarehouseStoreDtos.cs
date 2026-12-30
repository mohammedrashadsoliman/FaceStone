using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace FaceStone.Web.Models.DTOs;

public class WarehouseStoreItemDto
{
    public int Id { get; set; }
    public string StoreType { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal AvailableQuantity { get; set; }
    public decimal BorrowedQuantity { get; set; }
    public decimal IssuedQuantity { get; set; }
    public string Unit { get; set; } = "قطعة";
    public string? Notes { get; set; }
    public string ConditionStatus { get; set; } = "WORKING";
    public string ConditionStatusAr { get; set; } = "سليم";
    public string? ConditionDetails { get; set; }
    public DateTime? ConditionUpdatedAt { get; set; }
    public string? ConditionUpdatedBy { get; set; }
    public bool IsInitialSeed { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class WarehouseStoreIssueDto
{
    public int Id { get; set; }
    public int StoreItemId { get; set; }
    public string StoreType { get; set; } = string.Empty;
    public string IssueType { get; set; } = "PERMANENT";
    public string IssueTypeAr { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string Unit { get; set; } = "قطعة";
    public Guid EmployeeUserId { get; set; }
    public int? StoreEmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? EmployeeDepartment { get; set; }
    public decimal QuantityIssued { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public decimal RemainingBorrowedQuantity { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime? ExpectedReturnDate { get; set; }
    public DateTime? ActualReturnAt { get; set; }
    public string? ReturnNotes { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusAr { get; set; } = string.Empty;
    public bool IsOverdue { get; set; }
    public bool CanReturn { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string IssuedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class EmployeeBorrowedStoreItemDto
{
    public int IssueRecordId { get; set; }
    public int StoreItemId { get; set; }
    public string StoreType { get; set; } = string.Empty;
    public Guid EmployeeUserId { get; set; }
    public int? StoreEmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? EmployeeDepartment { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string Unit { get; set; } = "قطعة";
    public decimal OriginalBorrowedQuantity { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public decimal RemainingBorrowedQuantity { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime? ExpectedReturnDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusAr { get; set; } = string.Empty;
    public bool IsOverdue { get; set; }
    public string Purpose { get; set; } = string.Empty;
}

public class WarehouseStoreAdjustmentDto
{
    public int Id { get; set; }
    public int StoreItemId { get; set; }
    public string StoreType { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string Unit { get; set; } = "قطعة";
    public string AdjustmentType { get; set; } = string.Empty;
    public string AdjustmentTypeAr { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal QuantityDelta { get; set; }
    public decimal PreviousTotalQuantity { get; set; }
    public decimal NewTotalQuantity { get; set; }
    public DateTime AdjustmentAt { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid? ResponsibleEmployeeUserId { get; set; }
    public string ResponsibleEmployeeName { get; set; } = string.Empty;
    public string RecordedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class WarehouseStoreSummaryDto
{
    public string StoreType { get; set; } = string.Empty;
    public int ItemsCount { get; set; }
    public decimal SumTotalQuantity { get; set; }
    public decimal SumAvailableQuantity { get; set; }
    public decimal SumBorrowedQuantity { get; set; }
    public decimal SumIssuedQuantity { get; set; }
    public int OutOfStockCount { get; set; }
    public int OverdueBorrowsCount { get; set; }
    public int WorkingItemsCount { get; set; }
    public int BrokenItemsCount { get; set; }
    public decimal SumWorkingTotalQuantity { get; set; }
    public decimal SumBrokenQuantity { get; set; }
    public int IssuesCount { get; set; }
    public int AdjustmentsCount { get; set; }
}

public class WarehouseStoresOverviewDto
{
    public WarehouseStoreSummaryDto Mechanical { get; set; } = new();
    public WarehouseStoreSummaryDto Electrical { get; set; } = new();
    public WarehouseStoreSummaryDto Motors { get; set; } = new();
}

public class CreateWarehouseStoreItemDto
{
    [Required(ErrorMessage = "المخزن مطلوب.")]
    public string StoreType { get; set; } = string.Empty;

    [Required(ErrorMessage = "اسم الأداة / المعدة مطلوب.")]
    [MaxLength(250)]
    public string ItemName { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Range(0, 999999999.99, ErrorMessage = "الكمية الابتدائية يجب أن تكون صفر أو أكبر.")]
    public decimal InitialQuantity { get; set; }

    [Required(ErrorMessage = "وحدة القياس مطلوبة.")]
    [MaxLength(40)]
    public string Unit { get; set; } = "قطعة";

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(30)]
    public string? ConditionStatus { get; set; }

    [MaxLength(500)]
    public string? ConditionDetails { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }
}

public class UpdateWarehouseStoreItemDto
{
    [Required(ErrorMessage = "اسم الصنف / الماتور مطلوب.")]
    [MaxLength(250)]
    public string ItemName { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "وحدة القياس مطلوبة.")]
    [MaxLength(40)]
    public string Unit { get; set; } = "قطعة";

    [MaxLength(1000)]
    public string? Notes { get; set; }
}

public class UpdateWarehouseStoreItemConditionDto
{
    [Required(ErrorMessage = "الحالة الجديدة مطلوبة.")]
    [MaxLength(30)]
    public string ConditionStatus { get; set; } = "WORKING";

    [MaxLength(500)]
    public string? ConditionDetails { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }
}

public class WarehouseStoreConditionHistoryDto
{
    public int Id { get; set; }
    public int StoreItemId { get; set; }
    public string StoreType { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string PreviousCondition { get; set; } = "WORKING";
    public string PreviousConditionAr { get; set; } = string.Empty;
    public string NewCondition { get; set; } = "WORKING";
    public string NewConditionAr { get; set; } = string.Empty;
    public string? ConditionDetails { get; set; }
    public string? Notes { get; set; }
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
}

public class IssueWarehouseStoreItemDto
{
    public Guid? EmployeeUserId { get; set; }
    public int? StoreEmployeeId { get; set; }

    [MaxLength(150)]
    public string? EmployeeName { get; set; }

    [Range(0.01, 999999999.99, ErrorMessage = "الكمية المصروفة يجب أن تكون أكبر من صفر.")]
    public decimal Quantity { get; set; }

    /// <summary>
    /// Strictly "BORROW" (استعارة مؤقتة) or "PERMANENT" (استخدام / صرف نهائي)
    /// </summary>
    public string IssueType { get; set; } = "PERMANENT";

    public DateTime? IssuedAt { get; set; }

    public DateTime? ExpectedReturnDate { get; set; }

    [MaxLength(500)]
    public string? Purpose { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }
}

public class ReturnWarehouseStoreItemDto
{
    [Range(0.01, 999999999.99, ErrorMessage = "الكمية المرتجعة يجب أن تكون أكبر من صفر.")]
    public decimal ReturnedQuantity { get; set; }

    public DateTime? ReturnedAt { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }
}

public class AdjustWarehouseStoreItemDto
{
    [Required(ErrorMessage = "نوع التسوية مطلوب.")]
    public string AdjustmentType { get; set; } = string.Empty;

    [Range(0.01, 999999999.99, ErrorMessage = "الكمية يجب أن تكون أكبر من صفر.")]
    public decimal Quantity { get; set; }

    /// <summary>
    /// Used for PHYSICAL_CORRECTION: "INCREASE" or "DECREASE"
    /// </summary>
    public string? CorrectionDirection { get; set; }

    public DateTime? AdjustmentAt { get; set; }

    [Required(ErrorMessage = "سبب التسوية مطلوب.")]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    public Guid? ResponsibleEmployeeUserId { get; set; }

    [MaxLength(150)]
    public string? ResponsibleEmployeeName { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }
}

public class WarehouseStoreEmployeeOptionDto
{
    public string SelectionKey { get; set; } = string.Empty;
    public int? StoreEmployeeId { get; set; }
    public Guid? UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? Role { get; set; }
    public string Source { get; set; } = "DIRECTORY";
    public int DisplayOrder { get; set; }
    public bool HasLoginAccount { get; set; }
}
