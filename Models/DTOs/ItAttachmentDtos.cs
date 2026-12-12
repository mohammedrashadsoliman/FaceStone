namespace FaceStone.Web.Models.DTOs;

public class CompanyAttachmentFilterDto
{
    public string? Search { get; set; }
    public string? Department { get; set; }
    public string? FileType { get; set; }
    public string? SourceType { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class CompanyAttachmentItemDto
{
    public string Key { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty; // PDF, JPEG, JPG
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Department { get; set; } = string.Empty;
    public string DepartmentAr { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public string SourceTypeAr { get; set; } = string.Empty;
    public string SourceRecordLabel { get; set; } = string.Empty;
    public int? RecordId { get; set; }
    public Guid? GuidRecordId { get; set; }
    public string? SourceRoute { get; set; }
    public string UploadedBy { get; set; } = string.Empty;
    public bool UploadedByKnown { get; set; }
    public DateTime? UploadedAt { get; set; }
    public bool FileAvailable { get; set; }
    public string? MetadataNote { get; set; }
    public string PreviewUrl { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
}

public class CompanyAttachmentFilterOptionDto
{
    public string Value { get; set; } = string.Empty;
    public string LabelAr { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class CompanyAttachmentListResponseDto
{
    public int TotalCount { get; set; }
    public int OverallTotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public Dictionary<string, int> FileTypeCounts { get; set; } = new();
    public List<CompanyAttachmentFilterOptionDto> AvailableDepartments { get; set; } = new();
    public List<CompanyAttachmentFilterOptionDto> AvailableSourceTypes { get; set; } = new();
    public List<CompanyAttachmentItemDto> Items { get; set; } = new();
}

public class ResolvedCompanyAttachmentFile
{
    public string DiskPath { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
}
