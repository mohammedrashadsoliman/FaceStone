using System;
using System.ComponentModel.DataAnnotations;

namespace FaceStone.Web.Models;

/// <summary>
/// Server-side revocation entry for JWT tokens invalidated via Logout.
/// </summary>
public class RevokedToken
{
    public long Id { get; set; }

    [Required]
    [MaxLength(128)]
    public string TokenKey { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime RevokedAt { get; set; } = DateTime.UtcNow;
}
