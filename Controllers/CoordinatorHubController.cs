using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Hubs;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;
using FaceStone.Web.Services;

namespace FaceStone.Web.Controllers;

[ApiController]
[Route("api/coordination/hub")]
[Authorize]
[Produces("application/json")]
public class CoordinatorHubController : ControllerBase
{
    private readonly FaceStoneDbContext _context;
    private readonly IItTransactionHistoryService _txHistory;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CoordinatorHubController> _logger;

    private static readonly Dictionary<string, (string Category, string Mime, long MaxBytes)> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = ("IMAGE", "image/jpeg", 15L * 1024 * 1024),
            [".jpeg"] = ("IMAGE", "image/jpeg", 15L * 1024 * 1024),
            [".png"] = ("IMAGE", "image/png", 15L * 1024 * 1024),
            [".webp"] = ("IMAGE", "image/webp", 15L * 1024 * 1024),
            [".pdf"] = ("PDF", "application/pdf", 25L * 1024 * 1024),
            [".mp4"] = ("VIDEO", "video/mp4", 100L * 1024 * 1024),
            [".mov"] = ("VIDEO", "video/quicktime", 100L * 1024 * 1024),
            [".webm"] = ("VIDEO", "video/webm", 100L * 1024 * 1024)
        };

    public CoordinatorHubController(
        FaceStoneDbContext context,
        IItTransactionHistoryService txHistory,
        IServiceScopeFactory scopeFactory,
        IHubContext<ChatHub> hubContext,
        IWebHostEnvironment env,
        ILogger<CoordinatorHubController> logger)
    {
        _context = context;
        _txHistory = txHistory;
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _env = env;
        _logger = logger;
    }

    private string AttachmentsRootDir =>
        Path.Combine(_env.ContentRootPath, "App_Data", "coordinator_attachments");

    private (Guid UserId, string FullName, string Username, string Role) GetCurrentUser()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        Guid.TryParse(idClaim, out var userId);
        var fullName = User.FindFirst(ClaimTypes.Name)?.Value ?? "المنسق";
        var username = User.FindFirst("username")?.Value ?? "coordinator";
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? AppRoles.Coordinator;
        return (userId, fullName, username, role);
    }

    private async Task<(bool Allowed, bool IsCoordinator, UserAccount? User, string? Reason)> CheckTaskAccessAsync(
        CoordinatorTask? task,
        CancellationToken ct)
    {
        var (userId, _, _, _) = GetCurrentUser();
        if (userId == Guid.Empty) return (false, false, null, "معرف المستخدم غير صالح.");

        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null || !user.IsActive || user.IsSuspended)
            return (false, false, null, "الحساب غير نشط أو تم تعليقه.");

        if (AppRoles.HasCoordinationAccess(user.Role))
            return (true, true, user, null);

        if (task != null)
        {
            var linkedUserId = task.Entity?.LinkedUserId;
            if (linkedUserId == null && task.EntityId.HasValue)
            {
                linkedUserId = await _context.CoordinatorEntities
                    .AsNoTracking()
                    .Where(e => e.Id == task.EntityId.Value)
                    .Select(e => e.LinkedUserId)
                    .FirstOrDefaultAsync(ct);
            }

            if (linkedUserId.HasValue && linkedUserId.Value == userId)
                return (true, false, user, null);
        }

        return (false, false, user, "ليس لديك صلاحية للوصول إلى هذه المهمة أو مرفقاتها.");
    }

    private async Task<string> GenerateNextTaskNumberAsync()
    {
        var last = await _context.CoordinatorTasks
            .AsNoTracking()
            .OrderByDescending(t => t.Id)
            .Select(t => t.Id)
            .FirstOrDefaultAsync();
        var next = last + 1;
        while (await _context.CoordinatorTasks.AnyAsync(t => t.TaskNumber == $"CT-{next:D4}"))
        {
            next++;
        }
        return $"CT-{next:D4}";
    }

    private async Task<string> GenerateNextFolderNumberAsync()
    {
        var last = await _context.CoordinatorTaskFolders
            .AsNoTracking()
            .OrderByDescending(f => f.Id)
            .Select(f => f.Id)
            .FirstOrDefaultAsync();
        var next = last + 1;
        while (await _context.CoordinatorTaskFolders.AnyAsync(f => f.FolderNumber == $"CF-{next:D4}"))
        {
            next++;
        }
        return $"CF-{next:D4}";
    }

    private CoordinatorTaskAttachmentDto MapAttachmentDto(CoordinatorTaskAttachment a)
    {
        var diskPath = Path.Combine(AttachmentsRootDir, a.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        return new CoordinatorTaskAttachmentDto
        {
            Id = a.Id,
            TaskId = a.TaskId,
            FollowUpId = a.FollowUpId,
            AttachmentKind = a.AttachmentKind,
            AttachmentKindLabel = CoordinatorAttachmentKinds.GetArabicLabel(a.AttachmentKind),
            OriginalFileName = a.OriginalFileName,
            ContentType = a.ContentType,
            FileCategory = a.FileCategory,
            FileExtension = a.FileExtension,
            FileSizeBytes = a.FileSizeBytes,
            UploadedByName = a.UploadedByName,
            UploadedByRole = a.UploadedByRole,
            CreatedAt = a.CreatedAt,
            FileAvailable = System.IO.File.Exists(diskPath),
            ViewUrl = $"/api/coordination/hub/tasks/{a.TaskId}/attachments/{a.Id}/view",
            DownloadUrl = $"/api/coordination/hub/tasks/{a.TaskId}/attachments/{a.Id}/download"
        };
    }

    private static CoordinatorTaskDto MapTaskDto(
        CoordinatorTask t,
        CoordinatorEntity? entity,
        CoordinatorTaskFolder? folder,
        int followUpsCount,
        CoordinatorTaskFollowUp? latestFollowUp,
        int attachmentsCount,
        int evidenceCount)
    {
        var eval = CoordinatorDeadlineHelper.Evaluate(t, DateTime.UtcNow);
        return new CoordinatorTaskDto
        {
            Id = t.Id,
            TaskNumber = t.TaskNumber,
            Category = t.Category,
            CategoryLabel = CoordinatorHubCategories.GetArabicLabel(t.Category),
            EntityId = t.EntityId,
            EntityName = entity?.NameAr,
            EntityCode = entity?.SupplierCode,
            FolderId = t.FolderId,
            FolderNumber = folder?.FolderNumber,
            FolderName = folder?.Name,
            Title = t.Title,
            Description = t.Description,
            Notes = t.Notes,
            Status = t.Status,
            StatusLabel = CoordinatorTaskStatuses.GetArabicLabel(t.Status),
            ProgressPercent = t.ProgressPercent,
            StartDate = t.StartDate,
            DeadlineDate = t.DeadlineDate,
            DeadlineTime = t.DeadlineTime,
            DeadlineAt = t.DeadlineAt,
            DeadlineState = eval.State,
            DeadlineMessage = eval.Message,
            IsApproaching = eval.IsApproaching,
            IsExpired = eval.IsExpired,
            HoursRemaining = eval.HoursRemaining,
            CreatedByName = t.CreatedByName,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            CompletedAt = t.CompletedAt,
            FollowUpsCount = followUpsCount,
            AttachmentsCount = attachmentsCount,
            EvidenceCount = evidenceCount,
            LatestFollowUpNote = latestFollowUp?.Note,
            LatestFollowUpByName = latestFollowUp?.UpdatedByName,
            LatestFollowUpAt = latestFollowUp?.CreatedAt
        };
    }

    private async Task<List<CoordinatorTaskDto>> BuildTaskDtosAsync(List<CoordinatorTask> tasks)
    {
        if (tasks.Count == 0) return new List<CoordinatorTaskDto>();

        var taskIds = tasks.Select(t => t.Id).ToList();
        var entityIds = tasks.Where(t => t.EntityId.HasValue).Select(t => t.EntityId!.Value).Distinct().ToList();
        var folderIds = tasks.Where(t => t.FolderId.HasValue).Select(t => t.FolderId!.Value).Distinct().ToList();

        var entities = entityIds.Count == 0
            ? new Dictionary<int, CoordinatorEntity>()
            : await _context.CoordinatorEntities.AsNoTracking()
                .Where(e => entityIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id);

        var folders = folderIds.Count == 0
            ? new Dictionary<int, CoordinatorTaskFolder>()
            : await _context.CoordinatorTaskFolders.AsNoTracking()
                .Where(f => folderIds.Contains(f.Id))
                .ToDictionaryAsync(f => f.Id);

        var followUpRows = await _context.CoordinatorTaskFollowUps
            .AsNoTracking()
            .Where(fu => taskIds.Contains(fu.TaskId))
            .OrderByDescending(fu => fu.CreatedAt)
            .ThenByDescending(fu => fu.Id)
            .ToListAsync();

        var fuCounts = followUpRows
            .GroupBy(f => f.TaskId)
            .ToDictionary(g => g.Key, g => g.Count());

        var latestFu = followUpRows
            .GroupBy(f => f.TaskId)
            .ToDictionary(g => g.Key, g => g.First());

        var attCounts = await _context.CoordinatorTaskAttachments
            .AsNoTracking()
            .Where(a => taskIds.Contains(a.TaskId))
            .GroupBy(a => a.TaskId)
            .Select(g => new
            {
                TaskId = g.Key,
                Total = g.Count(),
                Evidence = g.Count(x => x.AttachmentKind == CoordinatorAttachmentKinds.CompletionEvidence)
            })
            .ToDictionaryAsync(x => x.TaskId);

        return tasks.Select(t =>
        {
            entities.TryGetValue(t.EntityId ?? 0, out var en);
            folders.TryGetValue(t.FolderId ?? 0, out var fl);
            fuCounts.TryGetValue(t.Id, out var cnt);
            latestFu.TryGetValue(t.Id, out var lfu);
            attCounts.TryGetValue(t.Id, out var ac);
            return MapTaskDto(t, en, fl, cnt, lfu, ac?.Total ?? 0, ac?.Evidence ?? 0);
        }).ToList();
    }

    private static List<CoordinatorTaskDto> ApplyTaskFilterAndSort(
        List<CoordinatorTaskDto> dtos,
        string? statusFilter,
        string? sortBy)
    {
        IEnumerable<CoordinatorTaskDto> q = dtos;

        if (!string.IsNullOrWhiteSpace(statusFilter) && !statusFilter.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var sf = statusFilter.Trim().ToUpperInvariant();
            q = sf switch
            {
                "APPROACHING" => q.Where(t => t.IsApproaching),
                "EXPIRED" => q.Where(t => t.IsExpired),
                "NOT_STARTED" or "SUSPENDED" or "PENDING" => q.Where(t => t.ProgressPercent == 0 || t.Status == CoordinatorTaskStatuses.Suspended),
                "IN_PROGRESS" or "PROCESSING" => q.Where(t => t.ProgressPercent > 0 && t.ProgressPercent < 100),
                "COMPLETED" => q.Where(t => t.ProgressPercent >= 100 || t.Status == CoordinatorTaskStatuses.Completed),
                _ => q
            };
        }

        var sort = (sortBy ?? "CREATED").Trim().ToUpperInvariant();
        q = sort switch
        {
            "DEADLINE" => q.OrderBy(t => t.DeadlineAt.HasValue ? 0 : 1)
                           .ThenBy(t => t.DeadlineAt ?? DateTime.MaxValue)
                           .ThenByDescending(t => t.UpdatedAt),
            "PROGRESS_DESC" => q.OrderByDescending(t => t.ProgressPercent).ThenByDescending(t => t.UpdatedAt),
            "PROGRESS" or "PROGRESS_ASC" => q.OrderBy(t => t.ProgressPercent).ThenBy(t => t.DeadlineAt ?? DateTime.MaxValue),
            "EMPLOYEE" => q.OrderBy(t => t.EntityName ?? t.FolderName ?? "محمد علي ضحا").ThenByDescending(t => t.UpdatedAt),
            "CREATED_ASC" => q.OrderBy(t => t.CreatedAt),
            _ => q.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
        };

        return q.ToList();
    }

    private async Task<List<CoordinatorEntityDto>> BuildEntityDtosAsync(List<CoordinatorEntity> entities)
    {
        if (entities.Count == 0) return new List<CoordinatorEntityDto>();

        var entityIds = entities.Select(e => e.Id).ToList();
        var supplierIds = entities.Where(e => e.SupplierId.HasValue).Select(e => e.SupplierId!.Value).Distinct().ToList();

        var masterSuppliers = supplierIds.Count == 0
            ? new Dictionary<int, (string Code, string Name, string? Phone, string? Email)>()
            : (await _context.Suppliers.AsNoTracking()
                .Where(s => supplierIds.Contains(s.Id))
                .Select(s => new { s.Id, s.SupplierCode, s.Name, s.PhoneNumber, s.Email })
                .ToListAsync())
                .ToDictionary(
                    s => s.Id,
                    s => (Code: s.SupplierCode, Name: s.Name, Phone: s.PhoneNumber, Email: s.Email));

        var taskStats = await _context.CoordinatorTasks
            .AsNoTracking()
            .Where(t => t.EntityId.HasValue && entityIds.Contains(t.EntityId.Value))
            .GroupBy(t => t.EntityId!.Value)
            .Select(g => new
            {
                EntityId = g.Key,
                Total = g.Count(),
                Suspended = g.Count(t => t.Status == CoordinatorTaskStatuses.Suspended),
                Processing = g.Count(t => t.Status == CoordinatorTaskStatuses.Processing),
                Completed = g.Count(t => t.Status == CoordinatorTaskStatuses.Completed),
                LastUpdated = g.Max(t => t.UpdatedAt)
            })
            .ToDictionaryAsync(x => x.EntityId);

        return entities.Select(e =>
        {
            taskStats.TryGetValue(e.Id, out var st);
            string? mCode = null;
            string? mName = null;
            string? phone = e.Phone;
            string? email = e.Email;
            if (e.SupplierId.HasValue && masterSuppliers.TryGetValue(e.SupplierId.Value, out var ms))
            {
                mCode = ms.Code;
                mName = ms.Name;
                if (string.IsNullOrWhiteSpace(phone)) phone = ms.Phone;
                if (string.IsNullOrWhiteSpace(email)) email = ms.Email;
            }

            return new CoordinatorEntityDto
            {
                Id = e.Id,
                Category = e.Category,
                CategoryLabel = CoordinatorHubCategories.GetArabicLabel(e.Category),
                NameAr = e.NameAr,
                NameEn = e.NameEn,
                TitleOrRole = e.TitleOrRole,
                Phone = phone,
                Email = email,
                Notes = e.Notes,
                LinkedUserId = e.LinkedUserId,
                SupplierId = e.SupplierId,
                QocSupplierId = e.QocSupplierId,
                SupplierCode = e.SupplierCode,
                SupplierMasterCode = mCode,
                SupplierMasterName = mName,
                IsSystemSeeded = e.IsSystemSeeded,
                SortOrder = e.SortOrder,
                CreatedAt = e.CreatedAt,
                UpdatedAt = e.UpdatedAt,
                TotalTasks = st?.Total ?? 0,
                SuspendedTasks = st?.Suspended ?? 0,
                ProcessingTasks = st?.Processing ?? 0,
                CompletedTasks = st?.Completed ?? 0,
                LastTaskUpdatedAt = st?.LastUpdated
            };
        }).ToList();
    }

    private static CoordinatorFolderDto MapFolderDto(CoordinatorTaskFolder f, List<CoordinatorTask> folderTasks)
    {
        var total = folderTasks.Count;
        var suspended = folderTasks.Count(t => t.Status == CoordinatorTaskStatuses.Suspended);
        var processing = folderTasks.Count(t => t.Status == CoordinatorTaskStatuses.Processing);
        var completed = folderTasks.Count(t => t.Status == CoordinatorTaskStatuses.Completed);
        var progress = total == 0 ? 0 : (int)Math.Round(folderTasks.Average(t => t.ProgressPercent));

        return new CoordinatorFolderDto
        {
            Id = f.Id,
            FolderNumber = f.FolderNumber,
            Name = f.Name,
            Description = f.Description,
            Notes = f.Notes,
            CreatedByName = f.CreatedByName,
            CreatedAt = f.CreatedAt,
            UpdatedAt = f.UpdatedAt,
            TotalTasks = total,
            SuspendedTasks = suspended,
            ProcessingTasks = processing,
            CompletedTasks = completed,
            ProgressPercent = progress
        };
    }

    private async Task<CoordinatorTaskDetailDto> BuildTaskDetailDtoAsync(CoordinatorTask task)
    {
        var taskDto = (await BuildTaskDtosAsync(new List<CoordinatorTask> { task })).First();

        var allAttEntities = await _context.CoordinatorTaskAttachments
            .AsNoTracking()
            .Where(a => a.TaskId == task.Id)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        var allAttDtos = allAttEntities.Select(MapAttachmentDto).ToList();
        var attsByFollowUp = allAttDtos
            .Where(a => a.FollowUpId.HasValue)
            .GroupBy(a => a.FollowUpId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var followUpsRaw = await _context.CoordinatorTaskFollowUps
            .AsNoTracking()
            .Where(fu => fu.TaskId == task.Id)
            .OrderByDescending(fu => fu.CreatedAt)
            .ThenByDescending(fu => fu.Id)
            .ToListAsync();

        var followUps = followUpsRaw.Select(fu => new CoordinatorTaskFollowUpDto
        {
            Id = fu.Id,
            TaskId = fu.TaskId,
            UpdateType = fu.UpdateType,
            PreviousStatus = fu.PreviousStatus,
            PreviousStatusLabel = fu.PreviousStatus == null ? null : CoordinatorTaskStatuses.GetArabicLabel(fu.PreviousStatus),
            NewStatus = fu.NewStatus,
            NewStatusLabel = CoordinatorTaskStatuses.GetArabicLabel(fu.NewStatus),
            PreviousProgressPercent = fu.PreviousProgressPercent,
            ProgressPercent = fu.ProgressPercent,
            Note = fu.Note,
            UpdatedByUserId = fu.UpdatedByUserId,
            UpdatedByName = fu.UpdatedByName,
            CreatedAt = fu.CreatedAt,
            Attachments = attsByFollowUp.TryGetValue(fu.Id, out var list) ? list : new List<CoordinatorTaskAttachmentDto>()
        }).ToList();

        return new CoordinatorTaskDetailDto
        {
            Task = taskDto,
            FollowUps = followUps,
            Attachments = allAttDtos.Where(a => a.AttachmentKind == CoordinatorAttachmentKinds.TaskAttachment).ToList(),
            CompletionEvidence = allAttDtos.Where(a => a.AttachmentKind == CoordinatorAttachmentKinds.CompletionEvidence).ToList()
        };
    }

    /// <summary>
    /// Summary statistics for the 5 main Coordinator Hub cards + live deadline alerts.
    /// </summary>
    [HttpGet("summary")]
    [Authorize(Policy = "CoordinationAccess")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorHubSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        try
        {
            await CoordinatorDeadlineMonitorService.CheckDeadlinesOnceAsync(_scopeFactory, _hubContext, _logger, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[CoordinatorHub] Inline deadline scan skipped.");
        }

        var (userId, _, _, _) = GetCurrentUser();

        var entityCounts = await _context.CoordinatorEntities
            .AsNoTracking()
            .Where(e => e.IsActive)
            .GroupBy(e => e.Category)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Category, x => x.Count, ct);

        var allTasks = await _context.CoordinatorTasks
            .AsNoTracking()
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        var alertTaskEntities = allTasks
            .Select(t => new { Task = t, Eval = CoordinatorDeadlineHelper.Evaluate(t, now) })
            .Where(x => x.Eval.IsExpired || x.Eval.IsApproaching)
            .OrderBy(x => x.Eval.IsExpired ? 0 : 1)
            .ThenBy(x => x.Task.DeadlineAt ?? DateTime.MaxValue)
            .ToList();

        var approachingCount = alertTaskEntities.Count(x => x.Eval.IsApproaching);
        var expiredCount = alertTaskEntities.Count(x => x.Eval.IsExpired);

        var alertDtos = await BuildTaskDtosAsync(alertTaskEntities.Take(20).Select(x => x.Task).ToList());

        var ceoFoldersCount = await _context.CoordinatorTaskFolders
            .AsNoTracking()
            .CountAsync(f => f.Category == CoordinatorHubCategories.Ceo, ct);

        var legacyChatTasksCount = await _context.CoordinationTasks.AsNoTracking().CountAsync(ct);
        var unreadNotifs = await _context.CoordinationNotifications
            .AsNoTracking()
            .CountAsync(n => (n.RecipientUserId == userId || n.RecipientUserId == Guid.Empty) && !n.IsRead, ct);

        var specs = new[]
        {
            (Code: CoordinatorHubCategories.Company,   Title: "الشركة",        Sub: "Company"),
            (Code: CoordinatorHubCategories.Factory,   Title: "المصنع",        Sub: "Factory"),
            (Code: CoordinatorHubCategories.Suppliers, Title: "الموردين",      Sub: "Suppliers"),
            (Code: CoordinatorHubCategories.Ceo,       Title: "محمد علي ضحا", Sub: "CEO"),
            (Code: CoordinatorHubCategories.Clients,   Title: "العملاء",       Sub: "Clients")
        };

        var categories = specs.Select(sp =>
        {
            var catTasks = allTasks.Where(t => t.Category == sp.Code).ToList();
            entityCounts.TryGetValue(sp.Code, out var eCnt);
            return new CoordinatorCategorySummaryDto
            {
                Category = sp.Code,
                TitleAr = sp.Title,
                SubtitleEn = sp.Sub,
                EntitiesCount = eCnt,
                FoldersCount = sp.Code == CoordinatorHubCategories.Ceo ? ceoFoldersCount : 0,
                SeparateTasksCount = sp.Code == CoordinatorHubCategories.Ceo ? catTasks.Count(t => t.FolderId == null) : 0,
                TotalTasks = catTasks.Count,
                SuspendedTasks = catTasks.Count(t => t.Status == CoordinatorTaskStatuses.Suspended),
                ProcessingTasks = catTasks.Count(t => t.Status == CoordinatorTaskStatuses.Processing),
                CompletedTasks = catTasks.Count(t => t.Status == CoordinatorTaskStatuses.Completed)
            };
        }).ToList();

        return Ok(ApiResponse<CoordinatorHubSummaryDto>.Ok(new CoordinatorHubSummaryDto
        {
            TotalTasks = allTasks.Count,
            SuspendedTasks = allTasks.Count(t => t.Status == CoordinatorTaskStatuses.Suspended),
            ProcessingTasks = allTasks.Count(t => t.Status == CoordinatorTaskStatuses.Processing),
            CompletedTasks = allTasks.Count(t => t.Status == CoordinatorTaskStatuses.Completed),
            ApproachingTasks = approachingCount,
            ExpiredTasks = expiredCount,
            LegacyChatTasksCount = legacyChatTasksCount,
            UnreadNotificationsCount = unreadNotifs,
            Categories = categories,
            AlertTasks = alertDtos
        }));
    }

    /// <summary>
    /// Retrieve active cards (employees, suppliers, or clients) for a specific category.
    /// </summary>
    [HttpGet("entities")]
    [Authorize(Policy = "CoordinationAccess")]
    [ProducesResponseType(typeof(ApiResponse<List<CoordinatorEntityDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEntities([FromQuery] string category, [FromQuery] string? search = null)
    {
        var normCat = CoordinatorHubCategories.Normalize(category);
        if (!CoordinatorHubCategories.EntityCategories.Contains(normCat))
            return BadRequest(ApiResponse.Fail("تصنيف غير صالح. التصنيفات المتاحة: COMPANY, FACTORY, SUPPLIERS, CLIENTS."));

        var query = _context.CoordinatorEntities
            .AsNoTracking()
            .Where(e => e.Category == normCat && e.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(e =>
                e.NameAr.ToLower().Contains(s) ||
                (e.NameEn != null && e.NameEn.ToLower().Contains(s)) ||
                (e.SupplierCode != null && e.SupplierCode.ToLower().Contains(s)) ||
                (e.TitleOrRole != null && e.TitleOrRole.ToLower().Contains(s)));
        }

        var entities = await query.OrderBy(e => e.SortOrder).ThenBy(e => e.Id).ToListAsync();
        return Ok(ApiResponse<List<CoordinatorEntityDto>>.Ok(await BuildEntityDtosAsync(entities)));
    }

    /// <summary>
    /// Retrieve a single entity card with all its previous tasks, live status counters, filter & sort.
    /// </summary>
    [HttpGet("entities/{id:int}")]
    [Authorize(Policy = "CoordinationAccess")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorEntityDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEntityById(
        int id,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sort = null)
    {
        var entity = await _context.CoordinatorEntities.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.IsActive);

        if (entity == null) return NotFound(ApiResponse.Fail("السجل المطلوب غير موجود."));

        var entityDto = (await BuildEntityDtosAsync(new List<CoordinatorEntity> { entity })).First();

        var taskQuery = _context.CoordinatorTasks.AsNoTracking().Where(t => t.EntityId == id);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            taskQuery = taskQuery.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s)) ||
                (t.Notes != null && t.Notes.ToLower().Contains(s)));
        }

        var tasks = await taskQuery.ToListAsync();
        var dtos = ApplyTaskFilterAndSort(await BuildTaskDtosAsync(tasks), status, sort);

        return Ok(ApiResponse<CoordinatorEntityDetailDto>.Ok(new CoordinatorEntityDetailDto
        {
            Entity = entityDto,
            Tasks = dtos
        }));
    }

    /// <summary>
    /// Add a new employee to COMPANY/FACTORY or a new client to CLIENTS.
    /// </summary>
    [HttpPost("entities")]
    [Authorize(Policy = "CoordinationAccess")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorEntityDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateEntity([FromBody] CreateCoordinatorEntityDto dto)
    {
        if (dto == null) return BadRequest(ApiResponse.Fail("بيانات الإدخال غير صالحة."));

        var normCat = CoordinatorHubCategories.Normalize(dto.Category);
        if (normCat != CoordinatorHubCategories.Company &&
            normCat != CoordinatorHubCategories.Factory &&
            normCat != CoordinatorHubCategories.Clients)
        {
            return BadRequest(ApiResponse.Fail("لا يمكن الإضافة يدوياً إلا ضمن أقسام: الشركة، المصنع، أو العملاء."));
        }

        var nameAr = dto.NameAr?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nameAr))
            return BadRequest(ApiResponse.Fail(normCat == CoordinatorHubCategories.Clients ? "اسم العميل مطلوب." : "اسم الموظف مطلوب."));

        var exists = await _context.CoordinatorEntities
            .AnyAsync(e => e.Category == normCat && e.IsActive && e.NameAr.ToLower() == nameAr.ToLower());
        if (exists)
            return BadRequest(ApiResponse.Fail(normCat == CoordinatorHubCategories.Clients ? "يوجد عميل مسجل بهذا الاسم مسبقاً." : "يوجد موظف مسجل بهذا الاسم مسبقاً في هذا القسم."));

        var maxOrder = await _context.CoordinatorEntities
            .Where(e => e.Category == normCat)
            .Select(e => (int?)e.SortOrder)
            .MaxAsync() ?? 0;

        var (userId, fullName, _, _) = GetCurrentUser();
        var now = DateTime.UtcNow;

        var entity = new CoordinatorEntity
        {
            Category = normCat,
            NameAr = nameAr,
            NameEn = string.IsNullOrWhiteSpace(dto.NameEn) ? null : dto.NameEn.Trim(),
            TitleOrRole = string.IsNullOrWhiteSpace(dto.TitleOrRole)
                ? (normCat == CoordinatorHubCategories.Clients ? "عميل" : normCat == CoordinatorHubCategories.Factory ? "موظف المصنع" : "موظف الشركة")
                : dto.TitleOrRole.Trim(),
            Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim(),
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            IsSystemSeeded = false,
            IsActive = true,
            SortOrder = maxOrder + 1,
            CreatedByUserId = userId == Guid.Empty ? null : userId,
            CreatedByName = fullName,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _context.CoordinatorEntities.AddAsync(entity);
        await _context.SaveChangesAsync();

        var resultDto = (await BuildEntityDtosAsync(new List<CoordinatorEntity> { entity })).First();
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<CoordinatorEntityDto>.Ok(resultDto, normCat == CoordinatorHubCategories.Clients ? "تم إضافة العميل بنجاح." : "تم إضافة الموظف بنجاح."));
    }

    [HttpPut("entities/{id:int}")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> UpdateEntity(int id, [FromBody] UpdateCoordinatorEntityDto dto)
    {
        var entity = await _context.CoordinatorEntities.FirstOrDefaultAsync(e => e.Id == id && e.IsActive);
        if (entity == null) return NotFound(ApiResponse.Fail("السجل غير موجود."));
        if (entity.Category == CoordinatorHubCategories.Suppliers)
            return BadRequest(ApiResponse.Fail("بيانات الموردين مرتبطة بسجل الموردين الأساسي ولا يمكن تعديلها من هنا."));

        var nameAr = dto?.NameAr?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nameAr)) return BadRequest(ApiResponse.Fail("الاسم مطلوب."));

        var duplicate = await _context.CoordinatorEntities
            .AnyAsync(e => e.Id != id && e.Category == entity.Category && e.IsActive && e.NameAr.ToLower() == nameAr.ToLower());
        if (duplicate) return BadRequest(ApiResponse.Fail("يوجد سجل آخر مسجل بنفس الاسم."));

        entity.NameAr = nameAr;
        entity.NameEn = string.IsNullOrWhiteSpace(dto!.NameEn) ? null : dto.NameEn.Trim();
        entity.TitleOrRole = string.IsNullOrWhiteSpace(dto.TitleOrRole) ? entity.TitleOrRole : dto.TitleOrRole.Trim();
        entity.Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        entity.Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
        entity.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return Ok(ApiResponse<CoordinatorEntityDto>.Ok(
            (await BuildEntityDtosAsync(new List<CoordinatorEntity> { entity })).First(),
            "تم تحديث البيانات بنجاح."));
    }

    /// <summary>
    /// Retrieve tasks filtered by category, entity, folder, status/deadline state, search, and sort.
    /// </summary>
    [HttpGet("tasks")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> GetTasks(
        [FromQuery] string? category = null,
        [FromQuery] int? entityId = null,
        [FromQuery] int? folderId = null,
        [FromQuery] bool separateOnly = false,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sort = null)
    {
        var query = _context.CoordinatorTasks.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(category) && !category.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normCat = CoordinatorHubCategories.Normalize(category);
            query = query.Where(t => t.Category == normCat);
        }
        if (entityId.HasValue && entityId.Value > 0) query = query.Where(t => t.EntityId == entityId.Value);
        if (folderId.HasValue && folderId.Value > 0) query = query.Where(t => t.FolderId == folderId.Value);
        else if (separateOnly) query = query.Where(t => t.FolderId == null);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s)) ||
                (t.Notes != null && t.Notes.ToLower().Contains(s)));
        }

        var tasks = await query.ToListAsync();
        var result = ApplyTaskFilterAndSort(await BuildTaskDtosAsync(tasks), status, sort);
        return Ok(ApiResponse<List<CoordinatorTaskDto>>.Ok(result));
    }

    /// <summary>
    /// Assigned employee endpoint: returns ONLY tasks assigned to the authenticated employee.
    /// </summary>
    [HttpGet("my-tasks")]
    [Authorize]
    public async Task<IActionResult> GetMyAssignedTasks(CancellationToken ct)
    {
        var (userId, _, _, _) = GetCurrentUser();
        if (userId == Guid.Empty) return Unauthorized(ApiResponse.Fail("يرجى تسجيل الدخول."));

        var myEntityIds = await _context.CoordinatorEntities
            .AsNoTracking()
            .Where(e => e.IsActive && e.LinkedUserId == userId)
            .Select(e => e.Id)
            .ToListAsync(ct);

        if (myEntityIds.Count == 0)
            return Ok(ApiResponse<List<CoordinatorTaskDto>>.Ok(new List<CoordinatorTaskDto>()));

        var tasks = await _context.CoordinatorTasks
            .AsNoTracking()
            .Where(t => t.EntityId.HasValue && myEntityIds.Contains(t.EntityId.Value))
            .OrderByDescending(t => t.UpdatedAt)
            .ToListAsync(ct);

        return Ok(ApiResponse<List<CoordinatorTaskDto>>.Ok(await BuildTaskDtosAsync(tasks)));
    }

    /// <summary>
    /// Retrieve a single task with full progress history, attachments, and completion evidence.
    /// Accessible by Coordinator/CEO/IT OR the assigned employee only.
    /// </summary>
    [HttpGet("tasks/{id:int}")]
    [Authorize]
    public async Task<IActionResult> GetTaskById(int id, CancellationToken ct)
    {
        var task = await _context.CoordinatorTasks
            .AsNoTracking()
            .Include(t => t.Entity)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (task == null) return NotFound(ApiResponse.Fail("المهمة المطلوبة غير موجودة."));

        var access = await CheckTaskAccessAsync(task, ct);
        if (!access.Allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(access.Reason ?? "غير مصرح."));

        return Ok(ApiResponse<CoordinatorTaskDetailDto>.Ok(await BuildTaskDetailDtoAsync(task)));
    }

    /// <summary>
    /// Create a new task. Always starts at 0% completion (معلقة) and requires a deadline date.
    /// </summary>
    [HttpPost("tasks")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> CreateTask([FromBody] CreateCoordinatorTaskDto dto)
    {
        if (dto == null) return BadRequest(ApiResponse.Fail("بيانات المهمة غير صالحة."));

        var title = dto.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title))
            return BadRequest(ApiResponse.Fail("عنوان المهمة مطلوب."));

        var normCat = CoordinatorHubCategories.Normalize(dto.Category);
        if (!CoordinatorHubCategories.IsValid(normCat))
            return BadRequest(ApiResponse.Fail("تصنيف المهمة غير صالح."));

        if (!CoordinatorDeadlineHelper.TryComputeDeadlineUtc(
                dto.DeadlineDate, dto.DeadlineTime, out var deadlineDate, out var cleanTime, out var deadlineUtc, out var dlErr))
        {
            return BadRequest(ApiResponse.Fail(dlErr ?? "تاريخ الموعد النهائي مطلوب."));
        }

        var startDate = CoordinatorDeadlineHelper.TryParseStartDate(dto.StartDate);
        if (startDate.HasValue && deadlineDate.HasValue && deadlineDate.Value.Date < startDate.Value.Date)
        {
            return BadRequest(ApiResponse.Fail("تاريخ الموعد النهائي لا يمكن أن يكون قبل تاريخ البدء."));
        }

        CoordinatorEntity? entity = null;
        CoordinatorTaskFolder? folder = null;

        if (normCat == CoordinatorHubCategories.Ceo)
        {
            if (dto.FolderId.HasValue && dto.FolderId.Value > 0)
            {
                folder = await _context.CoordinatorTaskFolders.FirstOrDefaultAsync(f => f.Id == dto.FolderId.Value);
                if (folder == null) return BadRequest(ApiResponse.Fail("ملف المهام المحدد غير موجود."));
            }
        }
        else
        {
            if (!dto.EntityId.HasValue || dto.EntityId.Value <= 0)
                return BadRequest(ApiResponse.Fail("يرجى اختيار الشخص أو الجهة المسند إليها المهمة."));

            entity = await _context.CoordinatorEntities.FirstOrDefaultAsync(e => e.Id == dto.EntityId.Value && e.IsActive);
            if (entity == null) return BadRequest(ApiResponse.Fail("السجل المحدد غير موجود."));
            normCat = entity.Category;
        }

        var (userId, fullName, _, _) = GetCurrentUser();
        var now = DateTime.UtcNow;
        var taskNumber = await GenerateNextTaskNumberAsync();

        // Every new task ALWAYS starts at 0% (معلقة / SUSPENDED)
        var task = new CoordinatorTask
        {
            TaskNumber = taskNumber,
            Category = normCat,
            EntityId = entity?.Id,
            FolderId = folder?.Id,
            Title = title,
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            Status = CoordinatorTaskStatuses.Suspended,
            ProgressPercent = 0,
            StartDate = startDate,
            DeadlineDate = deadlineDate,
            DeadlineTime = cleanTime,
            DeadlineAt = deadlineUtc,
            CreatedByUserId = userId == Guid.Empty ? null : userId,
            CreatedByName = fullName,
            CreatedAt = now,
            UpdatedAt = now,
            CompletedAt = null
        };

        await _context.CoordinatorTasks.AddAsync(task);
        await _context.SaveChangesAsync();

        var initialNote = !string.IsNullOrWhiteSpace(task.Notes)
            ? $"تم إنشاء المهمة (0%) — ملاحظات: {task.Notes}"
            : "تم إنشاء المهمة بنسبة إنجاز ابتدائية 0%.";

        var followUp = new CoordinatorTaskFollowUp
        {
            TaskId = task.Id,
            UpdateType = "CREATED",
            PreviousStatus = null,
            NewStatus = CoordinatorTaskStatuses.Suspended,
            PreviousProgressPercent = null,
            ProgressPercent = 0,
            Note = initialNote,
            UpdatedByUserId = userId == Guid.Empty ? null : userId,
            UpdatedByName = fullName,
            CreatedAt = now
        };

        await _context.CoordinatorTaskFollowUps.AddAsync(followUp);
        if (folder != null) folder.UpdatedAt = now;
        await _context.SaveChangesAsync();

        var resultDto = MapTaskDto(task, entity, folder, 1, followUp, 0, 0);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<CoordinatorTaskDto>.Ok(resultDto, "تم إنشاء المهمة بنجاح (0% — معلقة)."));
    }

    /// <summary>
    /// Update start date and deadline for an existing task (Coordinator only).
    /// </summary>
    [HttpPut("tasks/{id:int}/deadline")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> UpdateTaskDeadline(int id, [FromBody] UpdateCoordinatorTaskDeadlineDto dto)
    {
        var task = await _context.CoordinatorTasks.Include(t => t.Entity).FirstOrDefaultAsync(t => t.Id == id);
        if (task == null) return NotFound(ApiResponse.Fail("المهمة غير موجودة."));

        if (!CoordinatorDeadlineHelper.TryComputeDeadlineUtc(
                dto?.DeadlineDate, dto?.DeadlineTime, out var deadlineDate, out var cleanTime, out var deadlineUtc, out var dlErr))
        {
            return BadRequest(ApiResponse.Fail(dlErr ?? "تاريخ الموعد النهائي مطلوب."));
        }

        var startDate = CoordinatorDeadlineHelper.TryParseStartDate(dto?.StartDate) ?? task.StartDate;
        if (startDate.HasValue && deadlineDate.HasValue && deadlineDate.Value.Date < startDate.Value.Date)
            return BadRequest(ApiResponse.Fail("تاريخ الموعد النهائي لا يمكن أن يكون قبل تاريخ البدء."));

        var (userId, fullName, _, _) = GetCurrentUser();
        var now = DateTime.UtcNow;
        task.StartDate = startDate;
        task.DeadlineDate = deadlineDate;
        task.DeadlineTime = cleanTime;
        task.DeadlineAt = deadlineUtc;
        task.ApproachingNotifiedAt = null;
        task.ExpiredNotifiedAt = null;
        task.LastOverdueNotifyDate = null;
        task.UpdatedAt = now;

        var dlLabel = deadlineDate!.Value.ToString("yyyy-MM-dd") + (cleanTime != null ? $" {cleanTime}" : "");
        await _context.CoordinatorTaskFollowUps.AddAsync(new CoordinatorTaskFollowUp
        {
            TaskId = task.Id,
            UpdateType = "EDITED",
            PreviousStatus = task.Status,
            NewStatus = task.Status,
            PreviousProgressPercent = task.ProgressPercent,
            ProgressPercent = task.ProgressPercent,
            Note = $"تم تحديث الموعد النهائي إلى: {dlLabel}",
            UpdatedByUserId = userId == Guid.Empty ? null : userId,
            UpdatedByName = fullName,
            CreatedAt = now
        });

        await _context.SaveChangesAsync();
        return Ok(ApiResponse<CoordinatorTaskDetailDto>.Ok(await BuildTaskDetailDtoAsync(task), "تم تحديث الموعد النهائي بنجاح."));
    }

    /// <summary>
    /// Append a permanent chronological follow-up update and/or update progress percentage (0..100).
    /// Status is ALWAYS automatically derived from progress: 0%=معلقة, 1-99%=جاري التنفيذ, 100%=مكتملة.
    /// Accessible by Coordinator/CEO/IT OR assigned employee.
    /// </summary>
    [HttpPost("tasks/{id:int}/follow-ups")]
    [Authorize]
    public async Task<IActionResult> AddFollowUp(int id, [FromBody] AddCoordinatorFollowUpDto dto, CancellationToken ct)
    {
        if (dto == null) return BadRequest(ApiResponse.Fail("بيانات التحديث غير صالحة."));

        var task = await _context.CoordinatorTasks
            .Include(t => t.Entity)
            .FirstOrDefaultAsync(t => t.Id == id, ct);
        if (task == null) return NotFound(ApiResponse.Fail("المهمة المطلوبة غير موجودة."));

        var access = await CheckTaskAccessAsync(task, ct);
        if (!access.Allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(access.Reason ?? "غير مصرح."));

        var noteText = dto.Note?.Trim();
        var prevProgress = task.ProgressPercent;
        var prevStatus = task.Status;
        var nextProgress = prevProgress;

        if (dto.ProgressPercent.HasValue)
        {
            if (dto.ProgressPercent.Value < 0 || dto.ProgressPercent.Value > 100)
                return BadRequest(ApiResponse.Fail("نسبة الإنجاز يجب أن تكون بين 0% و 100%."));
            nextProgress = dto.ProgressPercent.Value;
        }
        else if (!string.IsNullOrWhiteSpace(dto.Status))
        {
            var reqStatus = CoordinatorTaskStatuses.NormalizeOrNull(dto.Status);
            if (reqStatus == CoordinatorTaskStatuses.Completed && prevProgress < 100)
                return BadRequest(ApiResponse.Fail("لا يمكن تحديد المهمة كمكتملة قبل الوصول إلى نسبة إنجاز 100%."));
            if (reqStatus == CoordinatorTaskStatuses.Suspended) nextProgress = 0;
            else if (reqStatus == CoordinatorTaskStatuses.Processing && prevProgress == 0) nextProgress = 20;
            else if (reqStatus == CoordinatorTaskStatuses.Processing && prevProgress == 100) nextProgress = 80;
        }

        // Strict business rule: block COMPLETED if progress != 100%
        if (!string.IsNullOrWhiteSpace(dto.Status))
        {
            var reqStatus = CoordinatorTaskStatuses.NormalizeOrNull(dto.Status);
            if (reqStatus == CoordinatorTaskStatuses.Completed && nextProgress < 100)
                return BadRequest(ApiResponse.Fail("لا يمكن إغلاق المهمة كمكتملة إلا عند تسجيل نسبة إنجاز 100%."));
        }

        var nextStatus = CoordinatorDeadlineHelper.StatusFromProgress(nextProgress);
        bool progressChanged = nextProgress != prevProgress;
        bool statusChanged = !string.Equals(prevStatus, nextStatus, StringComparison.OrdinalIgnoreCase);
        bool hasNote = !string.IsNullOrWhiteSpace(noteText);

        if (!progressChanged && !statusChanged && !hasNote)
            return BadRequest(ApiResponse.Fail("يرجى تعديل نسبة الإنجاز أو كتابة ملاحظة متابعة."));

        var now = DateTime.UtcNow;
        task.ProgressPercent = nextProgress;
        task.Status = nextStatus;
        task.UpdatedAt = now;

        if (nextStatus == CoordinatorTaskStatuses.Completed)
        {
            if (statusChanged || task.CompletedAt == null) task.CompletedAt = now;
        }
        else if (statusChanged)
        {
            task.CompletedAt = null;
        }

        var autoMsg = progressChanged
            ? $"تم تحديث نسبة الإنجاز من {prevProgress}% إلى {nextProgress}% ({CoordinatorTaskStatuses.GetArabicLabel(nextStatus)})."
            : $"تم تغيير الحالة إلى «{CoordinatorTaskStatuses.GetArabicLabel(nextStatus)}».";

        var followUp = new CoordinatorTaskFollowUp
        {
            TaskId = task.Id,
            UpdateType = (progressChanged || statusChanged) ? "STATUS_CHANGE" : "FOLLOW_UP_NOTE",
            PreviousStatus = prevStatus,
            NewStatus = nextStatus,
            PreviousProgressPercent = prevProgress,
            ProgressPercent = nextProgress,
            Note = hasNote ? noteText : autoMsg,
            UpdatedByUserId = access.User!.Id,
            UpdatedByName = access.User.FullName,
            CreatedAt = now
        };

        await _context.CoordinatorTaskFollowUps.AddAsync(followUp, ct);

        if (task.FolderId.HasValue)
        {
            var folder = await _context.CoordinatorTaskFolders.FirstOrDefaultAsync(f => f.Id == task.FolderId.Value, ct);
            if (folder != null) folder.UpdatedAt = now;
        }

        await _context.SaveChangesAsync(ct);

        var detail = await BuildTaskDetailDtoAsync(task);
        var msg = nextProgress >= 100
            ? "تم تحديث المهمة إلى 100% — مكتملة بنجاح."
            : (progressChanged ? $"تم تحديث نسبة الإنجاز إلى {nextProgress}% بنجاح." : "تم إضافة تحديث المتابعة في السجل بنجاح.");

        return Ok(ApiResponse<CoordinatorTaskDetailDto>.Ok(detail, msg));
    }

    /// <summary>
    /// Upload one or more attachments or completion evidence files (JPG, JPEG, PNG, WEBP, PDF, MP4, MOV, WEBM).
    /// Validates types and sizes server-side, stores safely under App_Data, and cleans up orphaned files on failure.
    /// </summary>
    [HttpPost("tasks/{id:int}/attachments")]
    [Authorize]
    [RequestSizeLimit(105L * 1024L * 1024L)]
    public async Task<IActionResult> UploadTaskAttachments(
        int id,
        [FromForm] List<IFormFile> files,
        [FromForm] string? attachmentKind = null,
        [FromForm] int? followUpId = null,
        CancellationToken ct = default)
    {
        if (files == null || files.Count == 0)
            return BadRequest(ApiResponse.Fail("يرجى اختيار ملف واحد على الأقل للرفع."));

        var task = await _context.CoordinatorTasks
            .Include(t => t.Entity)
            .FirstOrDefaultAsync(t => t.Id == id, ct);
        if (task == null) return NotFound(ApiResponse.Fail("المهمة غير موجودة."));

        var access = await CheckTaskAccessAsync(task, ct);
        if (!access.Allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(access.Reason ?? "غير مصرح برفع مرفقات لهذه المهمة."));

        if (followUpId.HasValue)
        {
            var fuExists = await _context.CoordinatorTaskFollowUps.AnyAsync(f => f.Id == followUpId.Value && f.TaskId == id, ct);
            if (!fuExists) followUpId = null;
        }

        var kind = CoordinatorAttachmentKinds.Normalize(attachmentKind);
        var taskDir = Path.Combine(AttachmentsRootDir, id.ToString());
        Directory.CreateDirectory(taskDir);

        var writtenDiskPaths = new List<string>();
        var createdEntities = new List<CoordinatorTaskAttachment>();

        try
        {
            foreach (var file in files)
            {
                if (file == null || file.Length == 0) continue;

                var originalName = Path.GetFileName(file.FileName);
                var ext = Path.GetExtension(originalName).ToLowerInvariant();
                if (!AllowedExtensions.TryGetValue(ext, out var spec))
                    return BadRequest(ApiResponse.Fail($"صيغة الملف غير مدعومة ({ext}). الصيغ المسموحة: JPG, JPEG, PNG, WEBP, PDF, MP4, MOV, WEBM."));

                if (file.Length > spec.MaxBytes)
                {
                    var maxMb = spec.MaxBytes / (1024 * 1024);
                    return BadRequest(ApiResponse.Fail($"حجم الملف «{originalName}» يتجاوز الحد المسموح ({maxMb} ميجابايت)."));
                }

                var storedName = $"{Guid.NewGuid():N}{ext}";
                var fullPath = Path.Combine(taskDir, storedName);
                var relPath = $"{id}/{storedName}";

                await using (var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    await file.CopyToAsync(fs, ct);
                }
                writtenDiskPaths.Add(fullPath);

                createdEntities.Add(new CoordinatorTaskAttachment
                {
                    TaskId = id,
                    FollowUpId = followUpId,
                    AttachmentKind = kind,
                    OriginalFileName = originalName,
                    StoredFileName = storedName,
                    RelativePath = relPath,
                    ContentType = spec.Mime,
                    FileCategory = spec.Category,
                    FileExtension = ext,
                    FileSizeBytes = file.Length,
                    UploadedByUserId = access.User!.Id,
                    UploadedByName = access.User.FullName,
                    UploadedByRole = access.User.Role,
                    CreatedAt = DateTime.UtcNow
                });
            }

            if (createdEntities.Count == 0)
                return BadRequest(ApiResponse.Fail("لم يتم رفع أي ملف صالح."));

            await _context.CoordinatorTaskAttachments.AddRangeAsync(createdEntities, ct);
            task.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);

            var detail = await BuildTaskDetailDtoAsync(task);
            return Ok(ApiResponse<CoordinatorTaskDetailDto>.Ok(
                detail,
                kind == CoordinatorAttachmentKinds.CompletionEvidence
                    ? $"تم رفع {createdEntities.Count} ملف كإثبات إنجاز بنجاح."
                    : $"تم رفع {createdEntities.Count} مرفق بنجاح."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CoordinatorHub] Attachment upload failed for task {TaskId}.", id);
            foreach (var p in writtenDiskPaths)
            {
                try { if (System.IO.File.Exists(p)) System.IO.File.Delete(p); } catch { }
            }
            return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse.Fail("حدث خطأ أثناء حفظ المرفقات؛ لم تتأثر بيانات المهمة."));
        }
    }

    [HttpGet("tasks/{id:int}/attachments/{attId:int}/view")]
    [Authorize]
    public async Task<IActionResult> ViewTaskAttachment(int id, int attId, CancellationToken ct)
    {
        var att = await _context.CoordinatorTaskAttachments
            .AsNoTracking()
            .Include(a => a.Task)
            .ThenInclude(t => t!.Entity)
            .FirstOrDefaultAsync(a => a.Id == attId && a.TaskId == id, ct);

        if (att == null || att.Task == null)
            return NotFound(ApiResponse.Fail("المرفق غير موجود."));

        var access = await CheckTaskAccessAsync(att.Task, ct);
        if (!access.Allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(access.Reason ?? "غير مصرح."));

        var fullPath = Path.Combine(AttachmentsRootDir, att.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
            return NotFound(ApiResponse.Fail("الملف غير موجود على الخادم."));

        var encodedName = Uri.EscapeDataString(att.OriginalFileName);
        Response.Headers["Content-Disposition"] = $"inline; filename=\"{encodedName}\"; filename*=UTF-8''{encodedName}";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(fullPath, att.ContentType, enableRangeProcessing: true);
    }

    [HttpGet("tasks/{id:int}/attachments/{attId:int}/download")]
    [Authorize]
    public async Task<IActionResult> DownloadTaskAttachment(int id, int attId, CancellationToken ct)
    {
        var att = await _context.CoordinatorTaskAttachments
            .AsNoTracking()
            .Include(a => a.Task)
            .ThenInclude(t => t!.Entity)
            .FirstOrDefaultAsync(a => a.Id == attId && a.TaskId == id, ct);

        if (att == null || att.Task == null)
            return NotFound(ApiResponse.Fail("المرفق غير موجود."));

        var access = await CheckTaskAccessAsync(att.Task, ct);
        if (!access.Allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(access.Reason ?? "غير مصرح."));

        var fullPath = Path.Combine(AttachmentsRootDir, att.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
            return NotFound(ApiResponse.Fail("الملف غير موجود على الخادم."));

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(fullPath, att.ContentType, fileDownloadName: att.OriginalFileName, enableRangeProcessing: true);
    }

    /// <summary>
    /// Retrieve CEO section overview: all task folders with progress + independent separate tasks.
    /// </summary>
    [HttpGet("ceo/overview")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> GetCeoOverview(
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sort = null)
    {
        var folders = await _context.CoordinatorTaskFolders
            .AsNoTracking()
            .Where(f => f.Category == CoordinatorHubCategories.Ceo)
            .OrderByDescending(f => f.UpdatedAt)
            .ThenByDescending(f => f.Id)
            .ToListAsync();

        var allCeoTasks = await _context.CoordinatorTasks
            .AsNoTracking()
            .Where(t => t.Category == CoordinatorHubCategories.Ceo)
            .ToListAsync();

        var tasksByFolder = allCeoTasks
            .Where(t => t.FolderId.HasValue)
            .GroupBy(t => t.FolderId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var folderDtos = folders.Select(f =>
        {
            tasksByFolder.TryGetValue(f.Id, out var ft);
            return MapFolderDto(f, ft ?? new List<CoordinatorTask>());
        }).ToList();

        var sepEntities = allCeoTasks.Where(t => t.FolderId == null).ToList();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            sepEntities = sepEntities.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s))).ToList();
        }

        var sepDtos = ApplyTaskFilterAndSort(await BuildTaskDtosAsync(sepEntities), status, sort);

        return Ok(ApiResponse<CoordinatorCeoOverviewDto>.Ok(new CoordinatorCeoOverviewDto
        {
            FoldersCount = folders.Count,
            SeparateTasksCount = allCeoTasks.Count(t => t.FolderId == null),
            TotalTasks = allCeoTasks.Count,
            SuspendedTasks = allCeoTasks.Count(t => t.Status == CoordinatorTaskStatuses.Suspended),
            ProcessingTasks = allCeoTasks.Count(t => t.Status == CoordinatorTaskStatuses.Processing),
            CompletedTasks = allCeoTasks.Count(t => t.Status == CoordinatorTaskStatuses.Completed),
            Folders = folderDtos,
            SeparateTasks = sepDtos
        }));
    }

    [HttpGet("ceo/folders/{folderId:int}")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> GetCeoFolderById(
        int folderId,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sort = null)
    {
        var folder = await _context.CoordinatorTaskFolders.AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == folderId);
        if (folder == null) return NotFound(ApiResponse.Fail("ملف المهام المطلوب غير موجود."));

        var allFolderTasks = await _context.CoordinatorTasks.AsNoTracking()
            .Where(t => t.FolderId == folderId)
            .ToListAsync();

        var filtered = allFolderTasks;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            filtered = filtered.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s))).ToList();
        }

        return Ok(ApiResponse<CoordinatorFolderDetailDto>.Ok(new CoordinatorFolderDetailDto
        {
            Folder = MapFolderDto(folder, allFolderTasks),
            Tasks = ApplyTaskFilterAndSort(await BuildTaskDtosAsync(filtered), status, sort)
        }));
    }

    [HttpPost("ceo/folders")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> CreateCeoFolder([FromBody] CreateCoordinatorFolderDto dto)
    {
        var name = dto?.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name)) return BadRequest(ApiResponse.Fail("اسم ملف المهام مطلوب."));

        var (userId, fullName, _, _) = GetCurrentUser();
        var now = DateTime.UtcNow;
        var folder = new CoordinatorTaskFolder
        {
            FolderNumber = await GenerateNextFolderNumberAsync(),
            Category = CoordinatorHubCategories.Ceo,
            Name = name,
            Description = string.IsNullOrWhiteSpace(dto!.Description) ? null : dto.Description.Trim(),
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            CreatedByUserId = userId == Guid.Empty ? null : userId,
            CreatedByName = fullName,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _context.CoordinatorTaskFolders.AddAsync(folder);
        await _context.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<CoordinatorFolderDto>.Ok(MapFolderDto(folder, new List<CoordinatorTask>()), "تم إنشاء ملف المهام بنجاح."));
    }

    [HttpPut("ceo/folders/{folderId:int}")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> UpdateCeoFolder(int folderId, [FromBody] UpdateCoordinatorFolderDto dto)
    {
        var folder = await _context.CoordinatorTaskFolders.FirstOrDefaultAsync(f => f.Id == folderId);
        if (folder == null) return NotFound(ApiResponse.Fail("ملف المهام المطلوب غير موجود."));

        var name = dto?.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name)) return BadRequest(ApiResponse.Fail("اسم ملف المهام مطلوب."));

        folder.Name = name;
        folder.Description = string.IsNullOrWhiteSpace(dto!.Description) ? null : dto.Description.Trim();
        folder.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
        folder.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        var folderTasks = await _context.CoordinatorTasks.AsNoTracking()
            .Where(t => t.FolderId == folderId)
            .ToListAsync();

        return Ok(ApiResponse<CoordinatorFolderDto>.Ok(MapFolderDto(folder, folderTasks), "تم تحديث ملف المهام بنجاح."));
    }

    // =========================================================================
    // SUPERVISION (الرقابة) — STRICTLY READ-ONLY GLOBAL TRANSACTION HISTORY
    // =========================================================================

    private async Task<(bool Allowed, string? DenialReason, UserAccount? User)> VerifySupervisionAccessAsync(CancellationToken ct)
    {
        var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(idStr, out var userId) || userId == Guid.Empty)
            return (false, "معرف المستخدم غير صالح.", null);

        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null || !user.IsActive || user.IsSuspended)
            return (false, "الحساب غير نشط أو تم تعليقه.", null);

        if (!AppRoles.HasCoordinationAccess(user.Role))
            return (false, "قسم الرقابة مخصص حصرياً للمنسق والإدارة العليا وتقنية المعلومات.", null);

        return (true, null, user);
    }

    private static void RewriteAttachmentUrlsForSupervision(List<ItTransactionAttachmentDto>? attachments)
    {
        if (attachments == null || attachments.Count == 0) return;
        foreach (var att in attachments)
        {
            var encodedKey = Uri.EscapeDataString(att.Key);
            att.PreviewUrl = $"/api/coordination/hub/supervision/transactions/attachments/{encodedKey}/preview";
            att.DownloadUrl = $"/api/coordination/hub/supervision/transactions/attachments/{encodedKey}/download";
        }
    }

    [HttpGet("supervision/transactions")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> GetSupervisionTransactions([FromQuery] ItTransactionFilterDto filter, CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifySupervisionAccessAsync(ct);
        if (!allowed) return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));
        return Ok(ApiResponse<ItTransactionListResponseDto>.Ok(await _txHistory.GetTransactionsAsync(filter ?? new ItTransactionFilterDto(), ct)));
    }

    [HttpGet("supervision/transactions/{key}")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> GetSupervisionTransactionDetail(string key, CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifySupervisionAccessAsync(ct);
        if (!allowed) return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));
        var detail = await _txHistory.GetTransactionDetailAsync(key, ct);
        if (detail == null) return NotFound(ApiResponse.Fail("العملية المطلوبة غير موجودة."));
        RewriteAttachmentUrlsForSupervision(detail.Attachments);
        return Ok(ApiResponse<ItTransactionDetailDto>.Ok(detail));
    }

    [HttpGet("supervision/transactions/attachments/{attKey}/preview")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> PreviewSupervisionAttachment(string attKey, CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifySupervisionAccessAsync(ct);
        if (!allowed) return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));
        var resolved = await _txHistory.ResolveAttachmentAsync(attKey, ct);
        if (resolved == null) return NotFound(ApiResponse.Fail("المرفق غير موجود أو غير متاح على الخادم."));
        if (!resolved.IsPreviewable) return BadRequest(ApiResponse.Fail("صيغة الملف غير مدعومة للمعاينة المباشرة؛ يمكنك تحميل الملف الأصلي."));

        var encodedName = Uri.EscapeDataString(resolved.OriginalFileName);
        Response.Headers["Content-Disposition"] = $"inline; filename=\"{encodedName}\"; filename*=UTF-8''{encodedName}";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.DiskPath, resolved.ContentType, enableRangeProcessing: true);
    }

    [HttpGet("supervision/transactions/attachments/{attKey}/download")]
    [Authorize(Policy = "CoordinationAccess")]
    public async Task<IActionResult> DownloadSupervisionAttachment(string attKey, CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifySupervisionAccessAsync(ct);
        if (!allowed) return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));
        var resolved = await _txHistory.ResolveAttachmentAsync(attKey, ct);
        if (resolved == null) return NotFound(ApiResponse.Fail("المرفق غير موجود أو غير متاح على الخادم."));

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.DiskPath, resolved.ContentType, fileDownloadName: resolved.OriginalFileName, enableRangeProcessing: true);
    }
}
