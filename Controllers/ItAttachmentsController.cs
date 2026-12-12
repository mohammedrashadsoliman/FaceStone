using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;
using FaceStone.Web.Services;

namespace FaceStone.Web.Controllers;

/// <summary>
/// Centralized Read-Only Company Attachments Explorer for Rashad (IT Administrator).
/// Access is strictly enforced on every endpoint against both database user identity (Rashad) and IT Administrator role.
/// </summary>
[ApiController]
[Route("api/it-admin/attachments")]
[Authorize(Roles = AppRoles.IT)]
[Produces("application/json")]
public class ItAttachmentsController : ControllerBase
{
    private readonly FaceStoneDbContext _db;
    private readonly ICompanyAttachmentsService _attachmentsService;
    private readonly ILogger<ItAttachmentsController> _logger;

    public ItAttachmentsController(
        FaceStoneDbContext db,
        ICompanyAttachmentsService attachmentsService,
        ILogger<ItAttachmentsController> logger)
    {
        _db = db;
        _attachmentsService = attachmentsService;
        _logger = logger;
    }

    private async Task<(bool Allowed, string? DenialReason, UserAccount? User)> VerifyRashadItAdminAsync(CancellationToken ct)
    {
        var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(idStr, out var userId) || userId == Guid.Empty)
        {
            return (false, "معرف المستخدم غير صالح.", null);
        }

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user == null || !user.IsActive || user.IsSuspended)
        {
            return (false, "الحساب غير نشط أو تم تعليقه.", null);
        }

        if (!AppRoles.IsItAdministrator(user.Role))
        {
            return (false, "هذا القسم مخصص لمسؤول تقنية المعلومات فقط.", null);
        }

        var isRashad =
            string.Equals(user.Username?.Trim(), "rashad.it", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(user.Email?.Trim(), "rashad.it@facestone.com", StringComparison.OrdinalIgnoreCase);

        if (!isRashad)
        {
            _logger.LogWarning("Blocked company attachments access attempt by non-Rashad IT user {Username} ({UserId}).",
                user.Username, user.Id);
            return (false, "الوصول إلى جميع مرفقات الشركة مقتصر حصرياً على حساب مسؤول تقنية المعلومات (Rashad).", null);
        }

        return (true, null, user);
    }

    /// <summary>
    /// Verify whether the current authenticated user is authorized for the All Company Attachments view.
    /// </summary>
    [HttpGet("access")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> VerifyAccess(CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifyRashadItAdminAsync(ct);
        if (!allowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));
        }

        return Ok(ApiResponse.Ok($"تم التحقق من صلاحية الوصول: {user!.FullName}"));
    }

    /// <summary>
    /// Retrieve filtered and paginated PDF/JPEG/JPG attachments across all FaceStone departments (Read-Only).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<CompanyAttachmentListResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAllAttachments(
        [FromQuery] CompanyAttachmentFilterDto filter,
        CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifyRashadItAdminAsync(ct);
        if (!allowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));
        }

        var result = await _attachmentsService.GetAttachmentsAsync(filter ?? new CompanyAttachmentFilterDto(), ct);
        return Ok(ApiResponse<CompanyAttachmentListResponseDto>.Ok(result));
    }

    /// <summary>
    /// Stream an attachment inline for integrated browser preview without exposing disk paths.
    /// </summary>
    [HttpGet("{key}/preview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PreviewAttachment(string key, CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifyRashadItAdminAsync(ct);
        if (!allowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));
        }

        var resolved = await _attachmentsService.ResolveAttachmentAsync(key, ct);
        if (resolved == null)
        {
            return NotFound(ApiResponse.Fail("المرفق غير موجود أو غير متاح على الخادم."));
        }

        _logger.LogInformation("IT Admin {Username} previewing attachment {FileName}.",
            user!.Username, resolved.OriginalFileName);

        var encodedName = Uri.EscapeDataString(resolved.OriginalFileName);
        Response.Headers["Content-Disposition"] = $"inline; filename=\"{encodedName}\"; filename*=UTF-8''{encodedName}";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.DiskPath, resolved.ContentType, enableRangeProcessing: true);
    }

    /// <summary>
    /// Download the original unmodified attachment file with its original filename.
    /// </summary>
    [HttpGet("{key}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadAttachment(string key, CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifyRashadItAdminAsync(ct);
        if (!allowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));
        }

        var resolved = await _attachmentsService.ResolveAttachmentAsync(key, ct);
        if (resolved == null)
        {
            return NotFound(ApiResponse.Fail("المرفق غير موجود أو غير متاح على الخادم."));
        }

        _logger.LogInformation("IT Admin {Username} downloading original attachment {FileName}.",
            user!.Username, resolved.OriginalFileName);

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.DiskPath, resolved.ContentType,
            fileDownloadName: resolved.OriginalFileName, enableRangeProcessing: true);
    }
}
