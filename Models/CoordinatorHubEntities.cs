using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FaceStone.Web.Models;

/// <summary>
/// Canonical categories for the centralized Coordinator Department Hub.
/// </summary>
public static class CoordinatorHubCategories
{
    public const string Company = "COMPANY";
    public const string Factory = "FACTORY";
    public const string Suppliers = "SUPPLIERS";
    public const string Ceo = "CEO";
    public const string Clients = "CLIENTS";

    public static readonly string[] All = { Company, Factory, Suppliers, Ceo, Clients };
    public static readonly string[] EntityCategories = { Company, Factory, Suppliers, Clients };

    public static bool IsValid(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return false;
        var norm = category.Trim().ToUpperInvariant();
        return Array.IndexOf(All, norm) >= 0;
    }

    public static string Normalize(string? category) => (category ?? string.Empty).Trim().ToUpperInvariant();

    public static string GetArabicLabel(string? category) => Normalize(category) switch
    {
        Company => "الشركة",
        Factory => "المصنع",
        Suppliers => "الموردين",
        Ceo => "محمد علي ضحا",
        Clients => "العملاء",
        _ => category ?? string.Empty
    };
}

/// <summary>
/// Exact 3 task statuses required across all Coordinator Hub sections.
/// </summary>
public static class CoordinatorTaskStatuses
{
    public const string Suspended = "SUSPENDED";   // معلقة
    public const string Processing = "PROCESSING"; // جاري التنفيذ
    public const string Completed = "COMPLETED";   // مكتملة

    public static readonly string[] All = { Suspended, Processing, Completed };

    public static string? NormalizeOrNull(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        var s = status.Trim().ToUpperInvariant();
        return s switch
        {
            "SUSPENDED" or "PENDING" or "معلقة" => Suspended,
            "PROCESSING" or "IN_PROGRESS" or "جاري التنفيذ" => Processing,
            "COMPLETED" or "DONE" or "مكتملة" => Completed,
            _ => null
        };
    }

    public static string GetArabicLabel(string? status) => NormalizeOrNull(status) switch
    {
        Suspended => "معلقة",
        Processing => "جاري التنفيذ",
        Completed => "مكتملة",
        _ => status ?? string.Empty
    };
}

/// <summary>
/// Represents a card/person/entity inside the Coordinator Hub sections:
/// COMPANY employees, FACTORY employees, imported SUPPLIERS, or manually added CLIENTS.
/// </summary>
public class CoordinatorEntity
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string Category { get; set; } = CoordinatorHubCategories.Company;

    [Required]
    [MaxLength(200)]
    public string NameAr { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? NameEn { get; set; }

    [MaxLength(150)]
    public string? TitleOrRole { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(150)]
    public string? Email { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// Optional link to Users.Id when the employee corresponds to a real system account.
    /// </summary>
    public Guid? LinkedUserId { get; set; }

    /// <summary>
    /// Optional link to dbo.Suppliers.Id (for SUPPLIERS category imported from database).
    /// </summary>
    public int? SupplierId { get; set; }

    [ForeignKey(nameof(SupplierId))]
    public virtual Supplier? Supplier { get; set; }

    /// <summary>
    /// Optional link to dbo.QocSuppliers.Id (for canonical QOC supplier records S, A, M, AL).
    /// </summary>
    public int? QocSupplierId { get; set; }

    [ForeignKey(nameof(QocSupplierId))]
    public virtual QocSupplier? QocSupplier { get; set; }

    [MaxLength(50)]
    public string? SupplierCode { get; set; }

    public bool IsSystemSeeded { get; set; } = false;

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; } = 0;

    public Guid? CreatedByUserId { get; set; }

    [MaxLength(150)]
    public string? CreatedByName { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<CoordinatorTask> Tasks { get; set; } = new List<CoordinatorTask>();
}

/// <summary>
/// CEO task folder grouping multiple related tasks with live progress calculation.
/// </summary>
public class CoordinatorTaskFolder
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string FolderNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Category { get; set; } = CoordinatorHubCategories.Ceo;

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Notes { get; set; }

    public Guid? CreatedByUserId { get; set; }

    [MaxLength(150)]
    public string? CreatedByName { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<CoordinatorTask> Tasks { get; set; } = new List<CoordinatorTask>();
}

/// <summary>
/// Centralized task record for all 5 Coordinator sections (COMPANY, FACTORY, SUPPLIERS, CEO, CLIENTS).
/// </summary>
public class CoordinatorTask
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string TaskNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Category { get; set; } = CoordinatorHubCategories.Company;

    /// <summary>
    /// Associated employee, supplier, or client card. Null for CEO tasks.
    /// </summary>
    public int? EntityId { get; set; }

    [ForeignKey(nameof(EntityId))]
    public virtual CoordinatorEntity? Entity { get; set; }

    /// <summary>
    /// Optional CEO task folder. Null for separate CEO tasks or non-CEO tasks.
    /// </summary>
    public int? FolderId { get; set; }

    [ForeignKey(nameof(FolderId))]
    public virtual CoordinatorTaskFolder? Folder { get; set; }

    [Required]
    [MaxLength(250)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// Exact statuses: SUSPENDED (معلقة), PROCESSING (جاري التنفيذ), COMPLETED (مكتملة).
    /// Always synchronized with ProgressPercent (0% = SUSPENDED, 1-99% = PROCESSING, 100% = COMPLETED).
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string Status { get; set; } = CoordinatorTaskStatuses.Suspended;

    /// <summary>
    /// Completion progress percentage (0 to 100). New tasks always start at 0%.
    /// </summary>
    public int ProgressPercent { get; set; } = 0;

    /// <summary>
    /// Task start date (optional/defaults to creation date).
    /// </summary>
    public DateTime? StartDate { get; set; }

    /// <summary>
    /// Selected deadline calendar date (mandatory for newly created tasks; nullable for historical tasks).
    /// </summary>
    public DateTime? DeadlineDate { get; set; }

    /// <summary>
    /// Optional deadline clock time in HH:mm format (e.g. "17:00").
    /// </summary>
    [MaxLength(10)]
    public string? DeadlineTime { get; set; }

    /// <summary>
    /// Computed UTC deadline timestamp derived from DeadlineDate + DeadlineTime (or 23:59 local if time omitted).
    /// </summary>
    public DateTime? DeadlineAt { get; set; }

    public DateTime? ApproachingNotifiedAt { get; set; }

    public DateTime? ExpiredNotifiedAt { get; set; }

    public DateTime? LastOverdueNotifyDate { get; set; }

    public Guid? CreatedByUserId { get; set; }

    [MaxLength(150)]
    public string? CreatedByName { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }

    public virtual ICollection<CoordinatorTaskFollowUp> FollowUps { get; set; } = new List<CoordinatorTaskFollowUp>();

    public virtual ICollection<CoordinatorTaskAttachment> Attachments { get; set; } = new List<CoordinatorTaskAttachment>();
}

/// <summary>
/// Attachment kinds for Coordinator tasks.
/// </summary>
public static class CoordinatorAttachmentKinds
{
    public const string TaskAttachment = "TASK_ATTACHMENT";
    public const string CompletionEvidence = "COMPLETION_EVIDENCE";

    public static string Normalize(string? kind)
    {
        var k = (kind ?? string.Empty).Trim().ToUpperInvariant();
        return k == CompletionEvidence ? CompletionEvidence : TaskAttachment;
    }

    public static string GetArabicLabel(string? kind) =>
        Normalize(kind) == CompletionEvidence ? "إثبات إنجاز" : "مرفق مهمة";
}

/// <summary>
/// Persistent file attachment or completion evidence linked to a CoordinatorTask (and optionally a follow-up entry).
/// Files are stored safely under App_Data/coordinator_attachments/{TaskId}/ (never public static URLs).
/// </summary>
public class CoordinatorTaskAttachment
{
    [Key]
    public int Id { get; set; }

    public int TaskId { get; set; }

    [ForeignKey(nameof(TaskId))]
    public virtual CoordinatorTask? Task { get; set; }

    public int? FollowUpId { get; set; }

    [ForeignKey(nameof(FollowUpId))]
    public virtual CoordinatorTaskFollowUp? FollowUp { get; set; }

    /// <summary>
    /// TASK_ATTACHMENT | COMPLETION_EVIDENCE
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string AttachmentKind { get; set; } = CoordinatorAttachmentKinds.TaskAttachment;

    [Required]
    [MaxLength(260)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(260)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string RelativePath { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string ContentType { get; set; } = "application/octet-stream";

    /// <summary>
    /// IMAGE | PDF | VIDEO
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string FileCategory { get; set; } = "PDF";

    [Required]
    [MaxLength(20)]
    public string FileExtension { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public Guid? UploadedByUserId { get; set; }

    [MaxLength(150)]
    public string? UploadedByName { get; set; }

    [MaxLength(50)]
    public string? UploadedByRole { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Immutable chronological follow-up history entry for a CoordinatorTask.
/// Adding new updates never overwrites previous history entries.
/// </summary>
public class CoordinatorTaskFollowUp
{
    [Key]
    public int Id { get; set; }

    public int TaskId { get; set; }

    [ForeignKey(nameof(TaskId))]
    public virtual CoordinatorTask? Task { get; set; }

    /// <summary>
    /// CREATED | STATUS_CHANGE | FOLLOW_UP_NOTE | EDITED
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string UpdateType { get; set; } = "FOLLOW_UP_NOTE";

    [MaxLength(30)]
    public string? PreviousStatus { get; set; }

    [Required]
    [MaxLength(30)]
    public string NewStatus { get; set; } = CoordinatorTaskStatuses.Suspended;

    public int? PreviousProgressPercent { get; set; }

    public int ProgressPercent { get; set; } = 0;

    public string? Note { get; set; }

    public Guid? UpdatedByUserId { get; set; }

    [MaxLength(150)]
    public string? UpdatedByName { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<CoordinatorTaskAttachment> Attachments { get; set; } = new List<CoordinatorTaskAttachment>();
}
