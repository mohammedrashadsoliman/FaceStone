using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Services;

public class AuthService : IAuthService
{
    private readonly FaceStoneDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        FaceStoneDbContext context, 
        IConfiguration configuration,
        ILogger<AuthService> logger)
    {
        _context = context;
        _configuration = configuration;
        _logger = logger;
    }

    public IdentifierType ResolveIdentifierType(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
            return IdentifierType.Unknown;

        var trimmed = identifier.Trim();

        // 1. Email format check
        if (trimmed.Contains('@') && Regex.IsMatch(trimmed, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            return IdentifierType.Email;
        }

        // 2. Phone format check
        var digitsOnly = Regex.Replace(trimmed, @"\D", "");
        if ((trimmed.StartsWith('+') || digitsOnly.Length >= 7) && !Regex.IsMatch(trimmed, @"[a-zA-Z]"))
        {
            return IdentifierType.Phone;
        }

        // 3. Username fallback
        if (Regex.IsMatch(trimmed, @"^[a-zA-Z0-9._-]+$"))
        {
            return IdentifierType.Username;
        }

        return IdentifierType.Unknown;
    }

    public async Task<(bool Success, string? ErrorMessage, UserAccount? User)> AuthenticateAsync(string identifier, string password)
    {
        if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(password))
        {
            return (false, "Please enter both your identifier and password.", null);
        }

        var trimmedId = identifier.Trim();
        var idType = ResolveIdentifierType(trimmedId);
        var inputHash = HashPassword(password);

        _logger.LogInformation("[AUTH] Login request received for identifier type: {IdType}", idType);

        UserAccount? foundUser = null;

        try
        {
            if (idType == IdentifierType.Email)
            {
                foundUser = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email.ToLower() == trimmedId.ToLower());
            }
            else if (idType == IdentifierType.Phone)
            {
                var inputDigits = Regex.Replace(trimmedId, @"\D", "");
                foundUser = await _context.Users.FirstOrDefaultAsync(u => u.PhoneNumber.Contains(inputDigits) || inputDigits.Contains(u.PhoneNumber));
            }
            else if (idType == IdentifierType.Username)
            {
                foundUser = await _context.Users
                    .FirstOrDefaultAsync(u => u.Username.ToLower() == trimmedId.ToLower());
            }

            // Fallback: search across Email, Username, or Phone
            if (foundUser == null)
            {
                foundUser = await _context.Users
                    .FirstOrDefaultAsync(u =>
                        u.Email.ToLower() == trimmedId.ToLower() ||
                        u.Username.ToLower() == trimmedId.ToLower() ||
                        u.PhoneNumber == trimmedId);
            }

            if (foundUser == null)
            {
                _logger.LogWarning("[AUTH] User lookup result: Not Found for identifier: {Identifier}", trimmedId);
                return (false, "لا يوجد حساب مطابق لاسم المستخدم أو البريد الإلكتروني المدخل.", null);
            }

            _logger.LogInformation("[AUTH] User lookup result: Found user {Username} ({Role})", foundUser.Username, foundUser.Role);

            // Strict password check - must match the database hash
            if (foundUser.PasswordHash != inputHash)
            {
                _logger.LogWarning("[AUTH] Password verification result: FAILED for user {Username}", foundUser.Username);
                return (false, "كلمة المرور غير صحيحة. يرجى التحقق من بيانات الدخول والمحاولة مرة أخرى.", null);
            }

            if (foundUser.IsSuspended || string.Equals(foundUser.Status, "Suspended", StringComparison.OrdinalIgnoreCase))
            {
                var reasonSuffix = !string.IsNullOrWhiteSpace(foundUser.SuspensionReason)
                    ? $" السبب: {foundUser.SuspensionReason}"
                    : " يرجى التواصل مع مسؤول تقنية المعلومات (IT).";
                _logger.LogWarning("[AUTH] Login blocked for suspended user {Username}", foundUser.Username);
                return (false, $"تم إيقاف / حظر هذا الحساب مؤقتاً.{reasonSuffix}", null);
            }

            if (!foundUser.IsActive || string.Equals(foundUser.Status, "Inactive", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("[AUTH] Login blocked for inactive user {Username}", foundUser.Username);
                return (false, "هذا الحساب غير مفعل حالياً. يرجى التواصل مع مسؤول تقنية المعلومات (IT).", null);
            }

            foundUser.LastLoginAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            _logger.LogInformation("[AUTH] Login successful for user {Username} ({Role})", foundUser.Username, foundUser.Role);
            return (true, null, foundUser);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database authentication error for identifier: {Identifier}", identifier);
            return (false, $"Database error: {ex.Message}", null);
        }
    }

    public async Task<(bool Success, string? ErrorMessage, AuthResponseDto? AuthResponse)> AuthenticateWithJwtAsync(LoginRequestDto model)
    {
        var (success, error, user) = await AuthenticateAsync(model.Identifier, model.Password);
        if (!success || user == null)
        {
            return (false, error, null);
        }

        var token = GenerateJwtToken(user, out var expiresAt);
        var response = new AuthResponseDto
        {
            Token = token,
            TokenType = "Bearer",
            ExpiresAt = expiresAt,
            User = MapToUserDto(user)
        };

        return (true, null, response);
    }

    public async Task<bool> RequestPasswordResetAsync(string recoveryIdentifier)
    {
        if (string.IsNullOrWhiteSpace(recoveryIdentifier))
            return false;

        var trimmed = recoveryIdentifier.Trim().ToLower();
        var exists = await _context.Users.AnyAsync(u =>
            u.Email.ToLower() == trimmed ||
            u.PhoneNumber.Contains(trimmed) ||
            u.Username.ToLower() == trimmed);

        _logger.LogInformation("Password reset requested for {Identifier}. Account exists in DB: {Exists}", recoveryIdentifier, exists);
        return true;
    }

    public string GenerateJwtToken(UserAccount user, out DateTime expiresAt)
    {
        var secretKey = _configuration["Jwt:Key"] 
            ?? "FaceStone_Secret_Key_For_Jwt_Authentication_2026_Concrete_Solutions_SuperSecureKey!";
        var issuer = _configuration["Jwt:Issuer"] ?? "FaceStoneApi";
        var audience = _configuration["Jwt:Audience"] ?? "FaceStoneClients";
        var expireHours = int.TryParse(_configuration["Jwt:ExpireHours"], out var hours) ? hours : 24;

        expiresAt = DateTime.UtcNow.AddHours(expireHours);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("username", user.Username),
            new Claim("phone", user.PhoneNumber),
            new Claim("department", string.IsNullOrWhiteSpace(user.Department) ? AppRoles.GetDefaultDepartmentForRole(user.Role) : user.Department),
            new Claim("mustChangePassword", user.MustChangePassword ? "true" : "false")
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            Issuer = issuer,
            Audience = audience,
            SigningCredentials = creds
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    public UserDto MapToUserDto(UserAccount user)
    {
        var status = string.IsNullOrWhiteSpace(user.Status)
            ? (user.IsSuspended ? "Suspended" : (user.IsActive ? "Active" : "Inactive"))
            : user.Status;

        return new UserDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Username = user.Username,
            Email = user.Email,
            CountryCode = user.CountryCode,
            PhoneNumber = user.PhoneNumber,
            Role = user.Role,
            Department = string.IsNullOrWhiteSpace(user.Department) ? AppRoles.GetDefaultDepartmentForRole(user.Role) : user.Department,
            Status = status,
            IsActive = user.IsActive,
            IsSuspended = user.IsSuspended,
            SuspensionReason = user.SuspensionReason,
            SuspendedAt = user.SuspendedAt,
            MustChangePassword = user.MustChangePassword,
            PasswordChangedAt = user.PasswordChangedAt,
            LastLoginAt = user.LastLoginAt,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<(bool Success, string? ErrorMessage, AuthResponseDto? AuthResponse)> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequestDto model,
        string? ipAddress = null)
    {
        if (model == null || string.IsNullOrWhiteSpace(model.CurrentPassword) || string.IsNullOrWhiteSpace(model.NewPassword))
        {
            return (false, "يرجى إدخال كلمة المرور الحالية وكلمة المرور الجديدة.", null);
        }

        if (model.NewPassword.Length < 8)
        {
            return (false, "يجب أن تتكون كلمة المرور الجديدة من 8 أحرف على الأقل.", null);
        }

        if (!string.Equals(model.NewPassword, model.ConfirmPassword, StringComparison.Ordinal))
        {
            return (false, "كلمة المرور الجديدة وتأكيدها غير متطابقين.", null);
        }

        if (string.Equals(model.NewPassword, model.CurrentPassword, StringComparison.Ordinal))
        {
            return (false, "يجب اختيار كلمة مرور جديدة مختلفة عن كلمة المرور الحالية.", null);
        }

        var user = await _context.Users.FindAsync(userId);
        if (user == null)
        {
            return (false, "الحساب غير موجود.", null);
        }

        if (user.IsSuspended || !user.IsActive)
        {
            return (false, "لا يمكن تغيير كلمة المرور لحساب موقوف أو غير مفعل.", null);
        }

        var currentHash = HashPassword(model.CurrentPassword);
        if (user.PasswordHash != currentHash)
        {
            return (false, "كلمة المرور الحالية غير صحيحة.", null);
        }

        if (model.NewPassword.Equals(user.Username, StringComparison.OrdinalIgnoreCase) ||
            model.NewPassword.Equals(user.FullName, StringComparison.OrdinalIgnoreCase) ||
            model.NewPassword.Equals(user.Role, StringComparison.OrdinalIgnoreCase))
        {
            return (false, "لا يمكن استخدام اسم المستخدم أو الاسم أو الصلاحية وحدها ككلمة مرور.", null);
        }

        var wasFirstLogin = user.MustChangePassword;
        user.PasswordHash = HashPassword(model.NewPassword);
        user.MustChangePassword = false;
        user.PasswordChangedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = user.Username;

        await _context.AccountAuditLogs.AddAsync(new AccountAuditLog
        {
            ActorUserId = user.Id,
            ActorUsername = user.Username,
            ActorName = user.FullName,
            TargetUserId = user.Id,
            TargetUsername = user.Username,
            TargetName = user.FullName,
            Action = wasFirstLogin ? "FIRST_LOGIN_PASSWORD_CHANGE" : "SELF_PASSWORD_CHANGE",
            Details = wasFirstLogin
                ? "Completed mandatory first-login password change."
                : "Employee changed their own password.",
            IpAddress = ipAddress,
            Timestamp = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();

        var token = GenerateJwtToken(user, out var expiresAt);
        return (true, null, new AuthResponseDto
        {
            Token = token,
            TokenType = "Bearer",
            ExpiresAt = expiresAt,
            User = MapToUserDto(user)
        });
    }

    public string HashPassword(string password)
    {
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password + "_FaceStoneSalt_2026"));
        return Convert.ToBase64String(bytes);
    }
}
