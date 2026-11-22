namespace FaceStone.Web.Models;

public class CoordinationTask
{
    public int Id { get; set; }

    /// <summary>
    /// Human-readable task reference number (e.g. TSK-20261122-0001 or TSK-0001).
    /// </summary>
    public string TaskNumber { get; set; } = string.Empty;

    /// <summary>
    /// ID of the original ChatMessage that created this task.
    /// </summary>
    public Guid ChatMessageId { get; set; }

    /// <summary>
    /// Submitting Employee User ID.
    /// </summary>
    public Guid EmployeeUserId { get; set; }

    /// <summary>
    /// Submitting Employee Full Name.
    /// </summary>
    public string EmployeeName { get; set; } = string.Empty;

    /// <summary>
    /// Submitting Employee Department (e.g. الإنتاج, المعمل, المستودعات, النقل, المالية).
    /// </summary>
    public string EmployeeDepartment { get; set; } = string.Empty;

    /// <summary>
    /// Assigned Coordinator User ID (if assigned).
    /// </summary>
    public Guid? CoordinatorUserId { get; set; }

    /// <summary>
    /// Assigned Coordinator Name.
    /// </summary>
    public string? CoordinatorName { get; set; }

    /// <summary>
    /// Short task title or summary.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Full original message content sent by the employee.
    /// </summary>
    public string OriginalMessage { get; set; } = string.Empty;

    /// <summary>
    /// Status: PENDING (قيد الانتظار), IN_PROGRESS (جاري العمل), COMPLETED (تم الانتهاء).
    /// </summary>
    public string Status { get; set; } = "PENDING";

    /// <summary>
    /// Submission timestamp.
    /// </summary>
    public DateTime SubmissionDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Last update timestamp.
    /// </summary>
    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Completion timestamp when marked as COMPLETED.
    /// </summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>
    /// Flag indicating whether the automated completion message ('تم الانتهاء من المهمة')
    /// has already been sent to avoid duplicates.
    /// </summary>
    public bool IsCompletionMessageSent { get; set; } = false;

    /// <summary>
    /// Last note added by Coordinator.
    /// </summary>
    public string? LastNote { get; set; }

    // Navigation properties
    public virtual ChatMessage? ChatMessage { get; set; }
    public virtual ICollection<CoordinationTaskHistory> Histories { get; set; } = new List<CoordinationTaskHistory>();
}
