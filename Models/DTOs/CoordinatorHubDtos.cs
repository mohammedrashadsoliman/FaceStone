using System;
using System.Collections.Generic;

namespace FaceStone.Web.Models.DTOs;

public class CoordinatorHubSummaryDto
{
    public int TotalTasks { get; set; }
    public int SuspendedTasks { get; set; }
    public int ProcessingTasks { get; set; }
    public int CompletedTasks { get; set; }
    public int ApproachingTasks { get; set; }
    public int ExpiredTasks { get; set; }
    public int LegacyChatTasksCount { get; set; }
    public int UnreadNotificationsCount { get; set; }
    public List<CoordinatorCategorySummaryDto> Categories { get; set; } = new();
    public List<CoordinatorTaskDto> AlertTasks { get; set; } = new();
}

public class CoordinatorCategorySummaryDto
{
    public string Category { get; set; } = string.Empty;
    public string TitleAr { get; set; } = string.Empty;
    public string SubtitleEn { get; set; } = string.Empty;
    public int EntitiesCount { get; set; }
    public int FoldersCount { get; set; }
    public int SeparateTasksCount { get; set; }
    public int TotalTasks { get; set; }
    public int SuspendedTasks { get; set; }
    public int ProcessingTasks { get; set; }
    public int CompletedTasks { get; set; }
}

public class CoordinatorEntityDto
{
    public int Id { get; set; }
    public string Category { get; set; } = string.Empty;
    public string CategoryLabel { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public string? TitleOrRole { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
    public Guid? LinkedUserId { get; set; }
    public int? SupplierId { get; set; }
    public int? QocSupplierId { get; set; }
    public string? SupplierCode { get; set; }
    public string? SupplierMasterCode { get; set; }
    public string? SupplierMasterName { get; set; }
    public bool IsSystemSeeded { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public int TotalTasks { get; set; }
    public int SuspendedTasks { get; set; }
    public int ProcessingTasks { get; set; }
    public int CompletedTasks { get; set; }
    public DateTime? LastTaskUpdatedAt { get; set; }
}

public class CoordinatorEntityDetailDto
{
    public CoordinatorEntityDto Entity { get; set; } = new();
    public List<CoordinatorTaskDto> Tasks { get; set; } = new();
}

public class CreateCoordinatorEntityDto
{
    public string Category { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public string? TitleOrRole { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
}

public class UpdateCoordinatorEntityDto
{
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public string? TitleOrRole { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
}

public class CoordinatorTaskDto
{
    public int Id { get; set; }
    public string TaskNumber { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string CategoryLabel { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public string? EntityName { get; set; }
    public string? EntityCode { get; set; }
    public int? FolderId { get; set; }
    public string? FolderNumber { get; set; }
    public string? FolderName { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = "SUSPENDED";
    public string StatusLabel { get; set; } = "معلقة";
    public int ProgressPercent { get; set; } = 0;
    public DateTime? StartDate { get; set; }
    public DateTime? DeadlineDate { get; set; }
    public string? DeadlineTime { get; set; }
    public DateTime? DeadlineAt { get; set; }
    public string DeadlineState { get; set; } = "NO_DEADLINE"; // ON_TRACK | APPROACHING | EXPIRED | COMPLETED_ON_TIME | COMPLETED_LATE | NO_DEADLINE
    public string DeadlineMessage { get; set; } = string.Empty;
    public bool IsApproaching { get; set; }
    public bool IsExpired { get; set; }
    public double? HoursRemaining { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int FollowUpsCount { get; set; }
    public int AttachmentsCount { get; set; }
    public int EvidenceCount { get; set; }
    public string? LatestFollowUpNote { get; set; }
    public string? LatestFollowUpByName { get; set; }
    public DateTime? LatestFollowUpAt { get; set; }
}

public class CoordinatorTaskAttachmentDto
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public int? FollowUpId { get; set; }
    public string AttachmentKind { get; set; } = "TASK_ATTACHMENT";
    public string AttachmentKindLabel { get; set; } = "مرفق مهمة";
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public string FileCategory { get; set; } = "PDF"; // IMAGE | PDF | VIDEO
    public string FileExtension { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string? UploadedByName { get; set; }
    public string? UploadedByRole { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool FileAvailable { get; set; }
    public string ViewUrl { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
}

public class CoordinatorTaskFollowUpDto
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public string UpdateType { get; set; } = string.Empty;
    public string? PreviousStatus { get; set; }
    public string? PreviousStatusLabel { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public string NewStatusLabel { get; set; } = string.Empty;
    public int? PreviousProgressPercent { get; set; }
    public int ProgressPercent { get; set; } = 0;
    public string? Note { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public string? UpdatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<CoordinatorTaskAttachmentDto> Attachments { get; set; } = new();
}

public class CoordinatorTaskDetailDto
{
    public CoordinatorTaskDto Task { get; set; } = new();
    public List<CoordinatorTaskFollowUpDto> FollowUps { get; set; } = new();
    public List<CoordinatorTaskAttachmentDto> Attachments { get; set; } = new();
    public List<CoordinatorTaskAttachmentDto> CompletionEvidence { get; set; } = new();
}

public class CreateCoordinatorTaskDto
{
    public string Category { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public int? FolderId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public string? Status { get; set; }
    public string? StartDate { get; set; }
    public string? DeadlineDate { get; set; }
    public string? DeadlineTime { get; set; }
}

public class UpdateCoordinatorTaskDeadlineDto
{
    public string? StartDate { get; set; }
    public string? DeadlineDate { get; set; }
    public string? DeadlineTime { get; set; }
}

public class AddCoordinatorFollowUpDto
{
    public string? Status { get; set; }
    public int? ProgressPercent { get; set; }
    public string? Note { get; set; }
}

public class CoordinatorFolderDto
{
    public int Id { get; set; }
    public string FolderNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int TotalTasks { get; set; }
    public int SuspendedTasks { get; set; }
    public int ProcessingTasks { get; set; }
    public int CompletedTasks { get; set; }
    public int ProgressPercent { get; set; }
}

public class CoordinatorFolderDetailDto
{
    public CoordinatorFolderDto Folder { get; set; } = new();
    public List<CoordinatorTaskDto> Tasks { get; set; } = new();
}

public class CreateCoordinatorFolderDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Notes { get; set; }
}

public class UpdateCoordinatorFolderDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Notes { get; set; }
}

public class CoordinatorCeoOverviewDto
{
    public int FoldersCount { get; set; }
    public int SeparateTasksCount { get; set; }
    public int TotalTasks { get; set; }
    public int SuspendedTasks { get; set; }
    public int ProcessingTasks { get; set; }
    public int CompletedTasks { get; set; }
    public List<CoordinatorFolderDto> Folders { get; set; } = new();
    public List<CoordinatorTaskDto> SeparateTasks { get; set; } = new();
}
