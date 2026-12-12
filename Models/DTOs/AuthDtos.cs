using System.ComponentModel.DataAnnotations;

namespace FaceStone.Web.Models.DTOs;

public class LoginRequestDto
{
    [Required(ErrorMessage = "يرجى إدخال البريد الإلكتروني أو رقم الهاتف أو اسم المستخدم.")]
    public string Identifier { get; set; } = string.Empty;

    [Required(ErrorMessage = "يرجى إدخال كلمة المرور.")]
    public string Password { get; set; } = string.Empty;
}

public class ForgotPasswordRequestDto
{
    [Required(ErrorMessage = "يرجى إدخال البريد الإلكتروني أو رقم الهاتف لاستعادة كلمة المرور.")]
    public string RecoveryIdentifier { get; set; } = string.Empty;
}

public class UserDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
    public bool IsActive { get; set; } = true;
    public bool IsSuspended { get; set; } = false;
    public string? SuspensionReason { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime? PasswordChangedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AuthResponseDto
{
    public string Token { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAt { get; set; }
    public UserDto User { get; set; } = null!;
}

public class DetectIdentifierRequestDto
{
    [Required]
    public string Identifier { get; set; } = string.Empty;
}

public class DetectIdentifierResponseDto
{
    public string Type { get; set; } = string.Empty;
}

public class AssignRoleDto
{
    [Required]
    public string Role { get; set; } = string.Empty;
    public string? Department { get; set; }
}

public class CreateUserAccountDto
{
    [Required]
    public string FullName { get; set; } = string.Empty;
    [Required]
    public string Username { get; set; } = string.Empty;
    [Required]
    public string Email { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "+20";
    public string PhoneNumber { get; set; } = string.Empty;
    public string Role { get; set; } = AppRoles.Employee;
    public string? Department { get; set; }
    [Required]
    public string Password { get; set; } = string.Empty;
    public bool MustChangePassword { get; set; } = true;
}

public class UpdateUserAccountDto
{
    [Required]
    public string FullName { get; set; } = string.Empty;
    [Required]
    public string Username { get; set; } = string.Empty;
    [Required]
    public string Email { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "+20";
    public string PhoneNumber { get; set; } = string.Empty;
    [Required]
    public string Role { get; set; } = AppRoles.Employee;
    public string? Department { get; set; }
}

public class AdminResetPasswordDto
{
    [Required]
    public string NewPassword { get; set; } = string.Empty;
    public bool RequireChangeOnNextLogin { get; set; } = true;
}

public class SuspendUserDto
{
    public string? Reason { get; set; }
}

public class ChangePasswordRequestDto
{
    [Required(ErrorMessage = "كلمة المرور الحالية مطلوبة.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "كلمة المرور الجديدة مطلوبة.")]
    [MinLength(8, ErrorMessage = "يجب أن لا تقل كلمة المرور الجديدة عن 8 أحرف.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "تأكيد كلمة المرور الجديدة مطلوب.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class AccountAuditLogDto
{
    public long Id { get; set; }
    public string ActorUsername { get; set; } = string.Empty;
    public string ActorName { get; set; } = string.Empty;
    public string TargetUsername { get; set; } = string.Empty;
    public string TargetName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime Timestamp { get; set; }
}

public class RoleOptionDto
{
    public string Value { get; set; } = string.Empty;
    public string LabelAr { get; set; } = string.Empty;
    public string LabelEn { get; set; } = string.Empty;
    public string DefaultDepartment { get; set; } = string.Empty;
}

public class ItAccountsMetadataDto
{
    public List<RoleOptionDto> Roles { get; set; } = new();
    public List<string> Departments { get; set; } = new();
}
