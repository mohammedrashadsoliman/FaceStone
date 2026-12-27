namespace FaceStone.Web.Models.DTOs;

public class ItTransactionFilterDto
{
    public string? Search { get; set; }
    public string? Department { get; set; }
    public string? Employee { get; set; }
    public string? TransactionType { get; set; }
    public string? Status { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? ShipmentNumber { get; set; }
    public string? BatchNumber { get; set; }
    public string? Material { get; set; }
    public string? HasAttachments { get; set; } // ALL | YES | NO
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class ItTransactionFilterOptionDto
{
    public string Value { get; set; } = string.Empty;
    public string LabelAr { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class ItTransactionFieldDto
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool IsMonospace { get; set; }
}

public class ItRelatedRecordDto
{
    public string GroupTitle { get; set; } = string.Empty;
    public string PrimaryLabel { get; set; } = string.Empty;
    public string? SecondaryLabel { get; set; }
    public string? Status { get; set; }
    public string? Quantity { get; set; }
    public string? TransactionKey { get; set; } // Optional clickable link to another transaction in history
}

public class ItTransactionAttachmentDto
{
    public string Key { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty; // PDF, JPG, JPEG, PNG, or extension
    public string ContentType { get; set; } = "application/octet-stream";
    public bool IsPreviewable { get; set; }
    public long FileSizeBytes { get; set; }
    public string UploadedBy { get; set; } = string.Empty;
    public DateTime? UploadedAt { get; set; }
    public string Department { get; set; } = string.Empty;
    public string DepartmentAr { get; set; } = string.Empty;
    public string SourceLabel { get; set; } = string.Empty;
    public bool FileAvailable { get; set; }
    public string PreviewUrl { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
}

public class ItTransactionSummaryDto
{
    public string Key { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public string TransactionType { get; set; } = string.Empty;
    public string TransactionTypeAr { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string DepartmentAr { get; set; } = string.Empty;
    public string Employee { get; set; } = string.Empty;
    public string? ReferenceNumber { get; set; }
    public string? ShipmentNumber { get; set; }
    public string? BatchNumber { get; set; }
    public string? MaterialOrProduct { get; set; }
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusAr { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int AttachmentsCount { get; set; }
    public string? SourceRoute { get; set; }
}

public class ItTransactionDetailDto : ItTransactionSummaryDto
{
    public DateTime? UpdatedAt { get; set; }
    public string? Notes { get; set; }
    public List<ItTransactionFieldDto> Fields { get; set; } = new();
    public List<ItRelatedRecordDto> RelatedRecords { get; set; } = new();
    public List<ItTransactionAttachmentDto> Attachments { get; set; } = new();
}

public class ItTransactionListResponseDto
{
    public int TotalCount { get; set; }
    public int OverallTotalCount { get; set; }
    public int WithAttachmentsCount { get; set; }
    public int WithoutAttachmentsCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public List<ItTransactionFilterOptionDto> AvailableDepartments { get; set; } = new();
    public List<ItTransactionFilterOptionDto> AvailableTransactionTypes { get; set; } = new();
    public List<ItTransactionFilterOptionDto> AvailableStatuses { get; set; } = new();
    public List<string> AvailableEmployees { get; set; } = new();
    public List<ItTransactionSummaryDto> Items { get; set; } = new();
}

public class ResolvedItTransactionAttachmentFile
{
    public string DiskPath { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public bool IsPreviewable { get; set; }
}
