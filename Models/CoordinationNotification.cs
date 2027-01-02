namespace FaceStone.Web.Models;

public class CoordinationNotification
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

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
