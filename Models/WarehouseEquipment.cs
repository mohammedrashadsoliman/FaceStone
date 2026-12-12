using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace FaceStone.Web.Models;

/// <summary>
/// Warehouse-managed Factory Tools & Equipment item (الأدوات والمعدات).
/// Status is strictly "Available" or "Lent".
/// </summary>
public class WarehouseEquipment
{
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string EquipmentName { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Strictly "Available" or "Lent"
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string Status { get; set; } = "Available";

    public Guid? CurrentHolderUserId { get; set; }

    [MaxLength(150)]
    public string? CurrentHolderName { get; set; }

    public DateTime? LentAt { get; set; }

    public int? ActiveLendingRecordId { get; set; }

    [MaxLength(150)]
    public string CreatedBy { get; set; } = string.Empty;

    /// <summary>
    /// Client-generated idempotency key preventing duplicate equipment creation on retries or double-submits.
    /// </summary>
    [MaxLength(64)]
    public string? ClientRequestId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<WarehouseEquipmentLendingRecord> LendingHistory { get; set; } = new List<WarehouseEquipmentLendingRecord>();
}

/// <summary>
/// Database-backed historical record of every Warehouse Tools & Equipment lending & return operation.
/// Never overwritten upon return or subsequent lending.
/// </summary>
public class WarehouseEquipmentLendingRecord
{
    public int Id { get; set; }

    public int EquipmentId { get; set; }
    public WarehouseEquipment? Equipment { get; set; }

    public Guid EmployeeUserId { get; set; }

    [Required]
    [MaxLength(150)]
    public string EmployeeName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? EmployeeUsername { get; set; }

    [MaxLength(100)]
    public string? EmployeeDepartment { get; set; }

    public DateTime LentAt { get; set; }

    [MaxLength(1000)]
    public string? LendingNotes { get; set; }

    [MaxLength(150)]
    public string LentBy { get; set; } = string.Empty;

    public bool IsReturned { get; set; } = false;

    public DateTime? ReturnedAt { get; set; }

    [MaxLength(1000)]
    public string? ReturnNotes { get; set; }

    [MaxLength(150)]
    public string? ReturnedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
