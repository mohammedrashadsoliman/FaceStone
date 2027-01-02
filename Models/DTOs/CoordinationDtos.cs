namespace FaceStone.Web.Models.DTOs;

public class PaginatedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}

public class CoordinationDashboardDto
{
    public int TotalTasks { get; set; }
    public int PendingTasks { get; set; }
    public int InProgressTasks { get; set; }
    public int CompletedTasks { get; set; }
    public int UnreadNotificationsCount { get; set; }
    public List<CoordinationTaskSummaryDto> RecentTasks { get; set; } = new();
}

public class CoordinationTaskSummaryDto
{
    public int Id { get; set; }
    public string TaskNumber { get; set; } = string.Empty;
    public Guid ChatMessageId { get; set; }
    public Guid EmployeeUserId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeDepartment { get; set; } = string.Empty;
    public Guid? CoordinatorUserId { get; set; }
    public string? CoordinatorName { get; set; }
    public string Title { get; set; } = string.Empty;
    public string OriginalMessage { get; set; } = string.Empty;
    public string Status { get; set; } = "PENDING";
    public DateTime SubmissionDate { get; set; }
    public DateTime LastUpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public bool IsCompletionMessageSent { get; set; }
    public string? LastNote { get; set; }
}

public class CoordinationTaskHistoryDto
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public string? PreviousStatus { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public Guid? ChangedByUserId { get; set; }
    public string? ChangedByName { get; set; }
    public string? Note { get; set; }
    public DateTime Timestamp { get; set; }
}

public class CoordinationTaskDetailDto
{
    public CoordinationTaskSummaryDto Task { get; set; } = new();
    public List<CoordinationTaskHistoryDto> History { get; set; } = new();
    public List<ChatMessageDto> ConversationMessages { get; set; } = new();
}

public class UpdateTaskStatusDto
{
    public string Status { get; set; } = string.Empty;
    public string? Note { get; set; }
}

public class AddCoordinationNoteDto
{
    public string Note { get; set; } = string.Empty;
}

public class CoordinationNotificationDto
{
    public int Id { get; set; }
    public Guid RecipientUserId { get; set; }
    public Guid? SenderUserId { get; set; }
    public string? SenderName { get; set; }
    public string? SenderDepartment { get; set; }
    public int? TaskId { get; set; }
    public int? CoordinatorTaskId { get; set; }
    public string? NotificationType { get; set; }
    public string Title { get; set; } = string.Empty;
    public string MessagePreview { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}
