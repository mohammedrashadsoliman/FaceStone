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
/// Centralized Read-Only Global Transaction History & Attachments API for Admin / IT users ONLY.
/// Strictly zero write/edit/approve/reject/delete endpoints exist here.
/// </summary>
[ApiController]
[Route("api/it-admin/transactions")]
[Authorize(Roles = AppRoles.IT)]
[Produces("application/json")]
public class ItTransactionsController : ControllerBase
{
    private readonly FaceStoneDbContext _db;
    private readonly IItTransactionHistoryService _service;
    private readonly ILogger<ItTransactionsController> _logger;

    public ItTransactionsController(
        FaceStoneDbContext db,
        IItTransactionHistoryService service,
        ILogger<ItTransactionsController> logger)
    {
        _db = db;
        _service = service;
        _logger = logger;
    }

    private async Task<(bool Allowed, string? DenialReason, UserAccount? User)> VerifyItAdminAsync(CancellationToken ct)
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
            _logger.LogWarning("Blocked transaction history access attempt by non-IT user {Username} ({Role}).",
                user.Username, user.Role);
            return (false, "سجل جميع العمليات مخصص حصرياً لمستخدمي الإدارة / تقنية المعلومات (Admin / IT).", null);
        }

        return (true, null, user);
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<ItTransactionListResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetTransactions(
        [FromQuery] ItTransactionFilterDto filter,
        CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var result = await _service.GetTransactionsAsync(filter ?? new ItTransactionFilterDto(), ct);
        return Ok(ApiResponse<ItTransactionListResponseDto>.Ok(result));
    }

    [HttpGet("{key}")]
    [ProducesResponseType(typeof(ApiResponse<ItTransactionDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTransactionDetail(string key, CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var detail = await _service.GetTransactionDetailAsync(key, ct);
        if (detail == null)
            return NotFound(ApiResponse.Fail("العملية المطلوبة غير موجودة."));

        return Ok(ApiResponse<ItTransactionDetailDto>.Ok(detail));
    }

    [HttpGet("attachments/{attKey}/preview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PreviewAttachment(string attKey, CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var resolved = await _service.ResolveAttachmentAsync(attKey, ct);
        if (resolved == null)
            return NotFound(ApiResponse.Fail("المرفق غير موجود أو غير متاح على الخادم."));

        if (!resolved.IsPreviewable)
            return BadRequest(ApiResponse.Fail("صيغة الملف غير مدعومة للمعاينة المباشرة؛ يمكنك تحميل الملف الأصلي."));

        _logger.LogInformation("IT Admin {Username} previewing transaction attachment {FileName}.",
            user!.Username, resolved.OriginalFileName);

        var encodedName = Uri.EscapeDataString(resolved.OriginalFileName);
        Response.Headers["Content-Disposition"] = $"inline; filename=\"{encodedName}\"; filename*=UTF-8''{encodedName}";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.DiskPath, resolved.ContentType, enableRangeProcessing: true);
    }

    [HttpGet("attachments/{attKey}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadAttachment(string attKey, CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var resolved = await _service.ResolveAttachmentAsync(attKey, ct);
        if (resolved == null)
            return NotFound(ApiResponse.Fail("المرفق غير موجود أو غير متاح على الخادم."));

        _logger.LogInformation("IT Admin {Username} downloading transaction attachment {FileName}.",
            user!.Username, resolved.OriginalFileName);

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.DiskPath, resolved.ContentType,
            fileDownloadName: resolved.OriginalFileName, enableRangeProcessing: true);
    }
}
