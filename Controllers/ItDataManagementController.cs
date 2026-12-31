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
/// Sensitive IT Administrator Data Deletion & Clear-All Controller.
/// Strictly protected server-side for the authorized IT role ONLY.
/// </summary>
[ApiController]
[Route("api/it-admin")]
[Authorize(Roles = AppRoles.IT)]
[Produces("application/json")]
public class ItDataManagementController : ControllerBase
{
    private readonly FaceStoneDbContext _db;
    private readonly IItDataManagementService _dataMgmt;
    private readonly ILogger<ItDataManagementController> _logger;

    public ItDataManagementController(
        FaceStoneDbContext db,
        IItDataManagementService dataMgmt,
        ILogger<ItDataManagementController> logger)
    {
        _db = db;
        _dataMgmt = dataMgmt;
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
            _logger.LogWarning("Blocked IT data-management attempt by non-IT user {Username} ({Role}).",
                user.Username, user.Role);
            return (false, "عمليات حذف البيانات مخصصة حصرياً لمسؤول تقنية المعلومات (IT Administrator).", null);
        }

        return (true, null, user);
    }

    [HttpGet("data/clear-all/preview")]
    [ProducesResponseType(typeof(ApiResponse<ItClearDataPreviewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetClearAllPreview(CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var preview = await _dataMgmt.GetClearAllPreviewAsync(ct);
        return Ok(ApiResponse<ItClearDataPreviewDto>.Ok(preview));
    }

    [HttpPost("data/clear-all")]
    [ProducesResponseType(typeof(ApiResponse<ItClearDataResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ClearAllOperationalData(
        [FromBody] ItClearDataRequestDto request,
        CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (success, error, result) = await _dataMgmt.ClearAllOperationalDataAsync(
            request ?? new ItClearDataRequestDto(), user!, ip, ct);

        if (!success)
        {
            var isBusy = !string.IsNullOrWhiteSpace(error) && error.Contains("جارية حالياً");
            return StatusCode(isBusy ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest,
                ApiResponse.Fail(error ?? "تعذر تنفيذ عملية مسح البيانات."));
        }

        return Ok(ApiResponse<ItClearDataResultDto>.Ok(result!, result!.Message));
    }

    [HttpGet("data/backups")]
    [ProducesResponseType(typeof(ApiResponse<List<ItClearDataBackupFileDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListBackups(CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        return Ok(ApiResponse<List<ItClearDataBackupFileDto>>.Ok(_dataMgmt.ListBackups()));
    }

    [HttpGet("data/backups/{fileName}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadBackup(string fileName, CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var resolved = _dataMgmt.ResolveBackupFile(fileName);
        if (resolved == null)
            return NotFound(ApiResponse.Fail("ملف النسخة الاحتياطية غير موجود."));

        _logger.LogInformation("IT Admin {Username} downloaded pre-clear backup {FileName}.",
            user!.Username, resolved.Value.FileName);

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.Value.DiskPath, "application/gzip",
            fileDownloadName: resolved.Value.FileName);
    }

    [HttpGet("transactions/{key}/delete-preview")]
    [ProducesResponseType(typeof(ApiResponse<ItDeleteTransactionPreviewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PreviewDeleteTransaction(string key, CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var preview = await _dataMgmt.PreviewDeleteTransactionAsync(key, ct);
        if (preview == null)
            return NotFound(ApiResponse.Fail("العملية المطلوبة غير موجودة."));

        return Ok(ApiResponse<ItDeleteTransactionPreviewDto>.Ok(preview));
    }

    [HttpDelete("transactions/{key}")]
    [ProducesResponseType(typeof(ApiResponse<ItDeleteTransactionResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteTransaction(
        string key,
        [FromBody] ItDeleteTransactionRequestDto? request,
        [FromQuery] bool confirmed = false,
        CancellationToken ct = default)
    {
        var (allowed, reason, user) = await VerifyItAdminAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var req = request ?? new ItDeleteTransactionRequestDto();
        if (confirmed) req.Confirmed = true;

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (success, statusCode, error, result) = await _dataMgmt.DeleteTransactionAsync(key, req, user!, ip, ct);
        if (!success)
            return StatusCode(statusCode, ApiResponse.Fail(error ?? "تعذر حذف العملية."));

        return Ok(ApiResponse<ItDeleteTransactionResultDto>.Ok(result!, result!.Message));
    }
}
