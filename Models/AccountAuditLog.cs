using System.ComponentModel.DataAnnotations;

namespace FaceStone.Web.Models;

/// <summary>
/// Security & IT Account Management Audit Trail (never stores plaintext passwords).
/// </summary>
public class AccountAuditLog
{
    public long Id { get; set; }

    public Guid? ActorUserId { get; set; }

    [MaxLength(100)]
    public string ActorUsername { get; set; } = string.Empty;

    [MaxLength(150)]
    public string ActorName { get; set; } = string.Empty;

    public Guid? TargetUserId { get; set; }

    [MaxLength(100)]
    public string TargetUsername { get; set; } = string.Empty;

    [MaxLength(150)]
    public string TargetName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Details { get; set; }

    [MaxLength(64)]
    public string? IpAddress { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
