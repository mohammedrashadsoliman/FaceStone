using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace FaceStone.Web.Models.DTOs;

public class QocSupplierDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public int? LinkedSupplierId { get; set; }
    public bool IsActive { get; set; }
    public int DisplayOrder { get; set; }
}

public class QocMaterialOptionDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string MaterialType { get; set; } = "MECHANICAL";
    public string MaterialTypeAr { get; set; } = string.Empty;
}

public class QocStatsDto
{
    public int TotalShipments { get; set; }
    public int AwaitingInspectionShipments { get; set; }
    public int InProgressShipments { get; set; }
    public int CompletedShipments { get; set; }
    public int AvailableForWarehouseShipments { get; set; }
    public int PartiallyImportedShipments { get; set; }
    public int FullyImportedShipments { get; set; }
    public int TotalBatches { get; set; }
    public int AcceptedBatches { get; set; }
    public int RejectedBatches { get; set; }
    public int PendingBatches { get; set; }
    public int ImportedBatches { get; set; }
}

public class CreateQocShipmentRequestDto
{
    public int? QocSupplierId { get; set; }
    public string? SupplierCode { get; set; }

    [Required(ErrorMessage = "يجب اختيار نوع المادة للشحنة قبل إنشاء الدفعات.")]
    public int? RawMaterialId { get; set; }

    public DateTime? RegistrationDate { get; set; }
    public string? Notes { get; set; }
}

public class CreateQocBatchRequestDto
{
    // Optional for new shipments: batch number automatically matches shipment's supplier sequence (e.g. S-01).
    // Retained for backward compatibility with legacy shipments that predate SupplierShipmentSequence.
    public string? BatchSequenceInput { get; set; }

    public int? RawMaterialId { get; set; }
    public string? MaterialName { get; set; }
    public string? MaterialClassification { get; set; }
    public string? Notes { get; set; }
}

public class QocBatchTestInputItemDto
{
    [Required]
    public string TestType { get; set; } = string.Empty; // SMOOTHNESS | MOISTURE | COLOUR

    [Required]
    public string Result { get; set; } = string.Empty; // ACCEPTED | REJECTED

    public string? Notes { get; set; }
}

public class UpdateQocBatchTestsRequestDto
{
    [Required]
    [MinLength(1)]
    public List<QocBatchTestInputItemDto> Tests { get; set; } = new();
}

public class QocBatchTestResultDto
{
    public int Id { get; set; }
    public int QocBatchId { get; set; }
    public int QocShipmentId { get; set; }
    public string TestType { get; set; } = string.Empty;
    public string TestNameAr { get; set; } = string.Empty;
    public string TestNameEn { get; set; } = string.Empty;
    public string Result { get; set; } = "PENDING";
    public string ResultAr { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? TestedBy { get; set; }
    public DateTime? TestedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class QocBatchDto
{
    public int Id { get; set; }
    public int QocShipmentId { get; set; }
    public string ShipmentNumber { get; set; } = string.Empty;
    public string? ShipmentReference { get; set; }
    public string? SupplierShipmentSequence { get; set; }
    public int QocSupplierId { get; set; }
    public string SupplierCode { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string BatchSequenceInput { get; set; } = string.Empty;
    public string BatchNumber { get; set; } = string.Empty;
    public int? RawMaterialId { get; set; }
    public string? MaterialName { get; set; }
    public string? MaterialClassification { get; set; }
    public string InspectionStatus { get; set; } = "PENDING";
    public string InspectionStatusAr { get; set; } = string.Empty;
    public int CompletedTestsCount { get; set; }
    public int AcceptedTestsCount { get; set; }
    public int RejectedTestsCount { get; set; }
    public bool HasAnyRejectedTest { get; set; }
    public bool IsImportedToWarehouse { get; set; }
    public DateTime? ImportedAt { get; set; }
    public int? WarehouseBatchId { get; set; }
    public decimal? WarehouseInitialQuantity { get; set; }
    public int? StorageOperationId { get; set; }
    public bool CanBeImported { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public List<QocBatchTestResultDto> TestResults { get; set; } = new();
}

public class QocShipmentDto
{
    public int Id { get; set; }
    public string ShipmentNumber { get; set; } = string.Empty;
    public string? ShipmentReference { get; set; }
    public string DisplayReference => !string.IsNullOrWhiteSpace(ShipmentReference) ? ShipmentReference : ShipmentNumber;
    public int? SupplierShipmentSequenceNumber { get; set; }
    public string? SupplierShipmentSequence { get; set; }
    public string BatchPrefix { get; set; } = string.Empty;
    public bool IsLegacyRecord { get; set; }
    public int QocSupplierId { get; set; }
    public string SupplierCode { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public int? RawMaterialId { get; set; }
    public string? MaterialName { get; set; }
    public string? MaterialClassification { get; set; }
    public string? MaterialClassificationAr { get; set; }
    public DateTime RegistrationDate { get; set; }
    public string? Notes { get; set; }
    public string InspectionStatus { get; set; } = string.Empty;
    public string InspectionStatusAr { get; set; } = string.Empty;
    public string WarehouseImportStatus { get; set; } = string.Empty;
    public string WarehouseImportStatusAr { get; set; } = string.Empty;
    public int TotalBatchesCount { get; set; }
    public int AcceptedBatchesCount { get; set; }
    public int RejectedBatchesCount { get; set; }
    public int PendingBatchesCount { get; set; }
    public int ImportedBatchesCount { get; set; }
    public int RemainingAcceptableBatchesCount { get; set; }
    public bool CanCompleteInspection { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CompletedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public List<QocBatchDto> Batches { get; set; } = new();
}

public class WarehouseQocBatchImportInputDto
{
    [Required]
    public int QocBatchId { get; set; }

    [Required]
    [Range(0.001, 10000000.0, ErrorMessage = "وزن الدفعة يجب أن يكون أكبر من الصفر.")]
    public decimal Weight { get; set; }

    public int? RawMaterialId { get; set; }
    public string? MaterialClassification { get; set; }
    public string? Notes { get; set; }
}
