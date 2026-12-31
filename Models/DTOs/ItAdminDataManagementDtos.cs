namespace FaceStone.Web.Models.DTOs;

public class ItClearDataCategoryCountDto
{
    public string CategoryKey { get; set; } = string.Empty;
    public string CategoryAr { get; set; } = string.Empty;
    public string CategoryEn { get; set; } = string.Empty;
    public long RecordCount { get; set; }
    public List<string> TableNames { get; set; } = new();
}

public class ItClearDataPreviewDto
{
    public long TotalRecordsToDelete { get; set; }
    public int AttachmentsFilesCount { get; set; }
    public List<ItClearDataCategoryCountDto> Categories { get; set; } = new();
    public List<string> PreservedItems { get; set; } = new();
    public bool BackupSupported { get; set; } = true;
    public string BackupMethod { get; set; } = "JSON_GZIP_SNAPSHOT";
    public string BackupNoteAr { get; set; } = string.Empty;
}

public class ItClearDataRequestDto
{
    public string ConfirmationPhrase { get; set; } = string.Empty;
    public bool FinalConfirmed { get; set; }
    public bool CreateBackup { get; set; } = true;
    public string? Reason { get; set; }
}

public class ItClearDataBackupFileDto
{
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string DownloadUrl { get; set; } = string.Empty;
}

public class ItClearDataResultDto
{
    public bool BackupCreated { get; set; }
    public string? BackupFileName { get; set; }
    public string? BackupDownloadUrl { get; set; }
    public string BackupFormat { get; set; } = "JSON_GZIP_SNAPSHOT";
    public long TotalRecordsDeleted { get; set; }
    public int FilesDeletedCount { get; set; }
    public int FilesMissingCount { get; set; }
    public List<ItClearDataCategoryCountDto> CategorySummary { get; set; } = new();
    public DateTime CompletedAtUtc { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ItDeleteAffectedRecordDto
{
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class ItDeleteTransactionPreviewDto
{
    public string Key { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public string TransactionTypeAr { get; set; } = string.Empty;
    public string DepartmentAr { get; set; } = string.Empty;
    public string Employee { get; set; } = string.Empty;
    public string? ReferenceNumber { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool CanDelete { get; set; }
    public string? BlockingReason { get; set; }
    public int AttachmentsCount { get; set; }
    public List<ItDeleteAffectedRecordDto> AffectedRecords { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

public class ItDeleteTransactionRequestDto
{
    public bool Confirmed { get; set; }
    public string? Reason { get; set; }
}

public class ItDeleteTransactionResultDto
{
    public string Key { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public int DeletedRecordsCount { get; set; }
    public int DeletedAttachmentsCount { get; set; }
    public List<string> Warnings { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}
