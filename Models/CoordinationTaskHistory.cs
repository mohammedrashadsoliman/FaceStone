namespace FaceStone.Web.Models;

public class CoordinationTaskHistory
{
    public int Id { get; set; }

    public int TaskId { get; set; }

    public string? PreviousStatus { get; set; }

    public string NewStatus { get; set; } = string.Empty;

    public Guid? ChangedByUserId { get; set; }

    public string? ChangedByName { get; set; }

    public string? Note { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // Navigation property
    public virtual CoordinationTask? Task { get; set; }
}
