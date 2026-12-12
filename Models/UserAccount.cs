namespace FaceStone.Web.Models;

public class UserAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "+20";
    public string PhoneNumber { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Role { get; set; } = AppRoles.Employee;
    public string Department { get; set; } = string.Empty;

    // Account lifecycle & security state
    public string Status { get; set; } = "Active"; // Active | Suspended | Inactive
    public bool IsActive { get; set; } = true;
    public bool IsSuspended { get; set; } = false;
    public string? SuspensionReason { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public string? SuspendedBy { get; set; }

    // First-login / password reset enforcement
    public bool MustChangePassword { get; set; } = false;
    public DateTime? PasswordChangedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
