using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;
using FaceStone.Web.Services;

namespace FaceStone.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly FaceStoneDbContext _context;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IAuthService authService,
        FaceStoneDbContext context,
        ILogger<AuthController> logger)
    {
        _authService = authService;
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Authenticate a user with email, phone, or username and receive a JWT Bearer token.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
            return BadRequest(ApiResponse.Fail("Validation failed.", errors));
        }

        var (success, error, authResponse) = await _authService.AuthenticateWithJwtAsync(request);
        if (!success || authResponse == null)
        {
            var isBlocked = !string.IsNullOrWhiteSpace(error) && (error.Contains("إيقاف") || error.Contains("حظر") || error.Contains("غير مفعل"));
            if (isBlocked)
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(error!));
            }
            return Unauthorized(ApiResponse.Fail(error ?? "بيانات تسجيل الدخول غير صحيحة."));
        }

        _logger.LogInformation("User {Username} ({Role}) authenticated successfully.", authResponse.User.Username, authResponse.User.Role);
        return Ok(ApiResponse<AuthResponseDto>.Ok(authResponse, $"Welcome back, {authResponse.User.FullName}!"));
    }

    /// <summary>
    /// Request password reset instructions by identifier (email, phone, or username).
    /// </summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequestDto request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ApiResponse.Fail("Invalid recovery identifier."));
        }

        await _authService.RequestPasswordResetAsync(request.RecoveryIdentifier);
        return Ok(ApiResponse.Ok($"Password recovery instructions dispatched to {request.RecoveryIdentifier}."));
    }

    /// <summary>
    /// Smart detection of identifier type (email, phone, or username).
    /// </summary>
    [HttpPost("detect-identifier")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<DetectIdentifierResponseDto>), StatusCodes.Status200OK)]
    public IActionResult DetectIdentifier([FromBody] DetectIdentifierRequestDto request)
    {
        var type = _authService.ResolveIdentifierType(request?.Identifier ?? string.Empty);
        return Ok(ApiResponse<DetectIdentifierResponseDto>.Ok(new DetectIdentifierResponseDto
        {
            Type = type.ToString().ToLowerInvariant()
        }));
    }

    /// <summary>
    /// Get authenticated caller's profile.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProfile()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(ApiResponse.Fail("Unauthorized caller token."));
        }

        var user = await _context.Users.FindAsync(userId);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("User account not found."));
        }

        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user)));
    }

    /// <summary>
    /// Change password for the authenticated user (mandatory on first login).
    /// </summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto request)
    {
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
            return BadRequest(ApiResponse.Fail(errors.FirstOrDefault() ?? "بيانات كلمة المرور غير صالحة.", errors));
        }

        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(ApiResponse.Fail("Unauthorized caller token."));
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (success, error, response) = await _authService.ChangePasswordAsync(userId, request, ip);
        if (!success || response == null)
        {
            return BadRequest(ApiResponse.Fail(error ?? "تعذر تغيير كلمة المرور."));
        }

        _logger.LogInformation("User {Username} updated their password successfully.", response.User.Username);
        return Ok(ApiResponse<AuthResponseDto>.Ok(response, "تم تحديث كلمة المرور بنجاح."));
    }

    /// <summary>
    /// Terminate the authenticated user's session and revoke their active JWT token on the server.
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        Guid.TryParse(userIdClaim, out var userId);

        var jti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        var rawAuth = Request.Headers.Authorization.FirstOrDefault();
        var rawJwt = (!string.IsNullOrWhiteSpace(rawAuth) && rawAuth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            ? rawAuth.Substring("Bearer ".Length).Trim()
            : null;

        string? tokenKey = !string.IsNullOrWhiteSpace(jti) ? jti.Trim() : null;
        if (string.IsNullOrWhiteSpace(tokenKey) && !string.IsNullOrWhiteSpace(rawJwt))
        {
            using var sha = SHA256.Create();
            tokenKey = "tok:" + Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(rawJwt)));
        }

        var expUnixStr = User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;
        DateTime expiresAt = DateTime.UtcNow.AddDays(1);
        if (long.TryParse(expUnixStr, out var expUnix))
        {
            expiresAt = DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime;
        }

        if (!string.IsNullOrWhiteSpace(tokenKey))
        {
            var alreadyRevoked = await _context.RevokedTokens
                .AsNoTracking()
                .AnyAsync(t => t.TokenKey == tokenKey);

            if (!alreadyRevoked)
            {
                await _context.RevokedTokens.AddAsync(new RevokedToken
                {
                    TokenKey = tokenKey,
                    UserId = userId,
                    ExpiresAt = expiresAt,
                    RevokedAt = DateTime.UtcNow
                });
            }

            // Clean up expired revocation entries opportunistically
            var nowUtc = DateTime.UtcNow;
            var expired = await _context.RevokedTokens
                .Where(t => t.ExpiresAt < nowUtc)
                .ToListAsync();
            if (expired.Count > 0)
            {
                _context.RevokedTokens.RemoveRange(expired);
            }

            await _context.SaveChangesAsync();
        }

        foreach (var cookieKey in Request.Cookies.Keys)
        {
            Response.Cookies.Delete(cookieKey);
        }

        Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Expires"] = "0";

        _logger.LogInformation("User {UserId} logged out and session token invalidated.", userId);
        return Ok(ApiResponse.Ok("تم تسجيل الخروج وإنهاء الجلسة بنجاح."));
    }
}
