using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;
using FaceStone.Web.Services;

namespace FaceStone.Web.Controllers;

[ApiController]
[Route("api/coordination/hub")]
[Authorize(Policy = "CoordinationAccess")]
[Produces("application/json")]
public class CoordinatorHubController : ControllerBase
{
    private readonly FaceStoneDbContext _context;
    private readonly IItTransactionHistoryService _txHistory;
    private readonly ILogger<CoordinatorHubController> _logger;

    public CoordinatorHubController(
        FaceStoneDbContext context,
        IItTransactionHistoryService txHistory,
        ILogger<CoordinatorHubController> logger)
    {
        _context = context;
        _txHistory = txHistory;
        _logger = logger;
    }

    private (Guid UserId, string FullName, string Username, string Role) GetCurrentUser()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        Guid.TryParse(idClaim, out var userId);
        var fullName = User.FindFirst(ClaimTypes.Name)?.Value ?? "المنسق";
        var username = User.FindFirst("username")?.Value ?? "coordinator";
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? AppRoles.Coordinator;
        return (userId, fullName, username, role);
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

    private static CoordinatorTaskDto MapTaskDto(
        CoordinatorTask t,
        CoordinatorEntity? entity,
        CoordinatorTaskFolder? folder,
        int followUpsCount,
        CoordinatorTaskFollowUp? latestFollowUp)
    {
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
            CreatedByName = t.CreatedByName,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            CompletedAt = t.CompletedAt,
            FollowUpsCount = followUpsCount,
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

        return tasks.Select(t =>
        {
            entities.TryGetValue(t.EntityId ?? 0, out var en);
            folders.TryGetValue(t.FolderId ?? 0, out var fl);
            fuCounts.TryGetValue(t.Id, out var cnt);
            latestFu.TryGetValue(t.Id, out var lfu);
            return MapTaskDto(t, en, fl, cnt, lfu);
        }).ToList();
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
        var progress = total == 0 ? 0 : (int)Math.Round((double)completed * 100.0 / total);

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

    /// <summary>
    /// Summary statistics for the 5 main Coordinator Hub cards.
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorHubSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary()
    {
        var (userId, _, _, _) = GetCurrentUser();

        var entityCounts = await _context.CoordinatorEntities
            .AsNoTracking()
            .Where(e => e.IsActive)
            .GroupBy(e => e.Category)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Category, x => x.Count);

        var allTasks = await _context.CoordinatorTasks
            .AsNoTracking()
            .Select(t => new { t.Category, t.Status, t.FolderId })
            .ToListAsync();

        var ceoFoldersCount = await _context.CoordinatorTaskFolders
            .AsNoTracking()
            .CountAsync(f => f.Category == CoordinatorHubCategories.Ceo);

        var legacyChatTasksCount = await _context.CoordinationTasks.AsNoTracking().CountAsync();
        var unreadNotifs = await _context.CoordinationNotifications
            .AsNoTracking()
            .CountAsync(n => (n.RecipientUserId == userId || n.RecipientUserId == Guid.Empty) && !n.IsRead);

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

        var dto = new CoordinatorHubSummaryDto
        {
            TotalTasks = allTasks.Count,
            SuspendedTasks = allTasks.Count(t => t.Status == CoordinatorTaskStatuses.Suspended),
            ProcessingTasks = allTasks.Count(t => t.Status == CoordinatorTaskStatuses.Processing),
            CompletedTasks = allTasks.Count(t => t.Status == CoordinatorTaskStatuses.Completed),
            LegacyChatTasksCount = legacyChatTasksCount,
            UnreadNotificationsCount = unreadNotifs,
            Categories = categories
        };

        return Ok(ApiResponse<CoordinatorHubSummaryDto>.Ok(dto));
    }

    /// <summary>
    /// Retrieve active cards (employees, suppliers, or clients) for a specific category.
    /// </summary>
    [HttpGet("entities")]
    [ProducesResponseType(typeof(ApiResponse<List<CoordinatorEntityDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEntities([FromQuery] string category, [FromQuery] string? search = null)
    {
        var normCat = CoordinatorHubCategories.Normalize(category);
        if (!CoordinatorHubCategories.EntityCategories.Contains(normCat))
        {
            return BadRequest(ApiResponse.Fail("تصنيف غير صالح. التصنيفات المتاحة: COMPANY, FACTORY, SUPPLIERS, CLIENTS."));
        }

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

        var entities = await query
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.Id)
            .ToListAsync();

        var dtos = await BuildEntityDtosAsync(entities);
        return Ok(ApiResponse<List<CoordinatorEntityDto>>.Ok(dtos));
    }

    /// <summary>
    /// Retrieve a single entity card with all its previous tasks and live status counters.
    /// </summary>
    [HttpGet("entities/{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorEntityDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEntityById(int id, [FromQuery] string? status = null, [FromQuery] string? search = null)
    {
        var entity = await _context.CoordinatorEntities
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.IsActive);

        if (entity == null)
        {
            return NotFound(ApiResponse.Fail("السجل المطلوب غير موجود."));
        }

        var entityDto = (await BuildEntityDtosAsync(new List<CoordinatorEntity> { entity })).First();

        var taskQuery = _context.CoordinatorTasks
            .AsNoTracking()
            .Where(t => t.EntityId == id);

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normSt = CoordinatorTaskStatuses.NormalizeOrNull(status);
            if (normSt != null)
            {
                taskQuery = taskQuery.Where(t => t.Status == normSt);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            taskQuery = taskQuery.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s)) ||
                (t.Notes != null && t.Notes.ToLower().Contains(s)));
        }

        var tasks = await taskQuery
            .OrderByDescending(t => t.UpdatedAt)
            .ThenByDescending(t => t.Id)
            .ToListAsync();

        var detail = new CoordinatorEntityDetailDto
        {
            Entity = entityDto,
            Tasks = await BuildTaskDtosAsync(tasks)
        };

        return Ok(ApiResponse<CoordinatorEntityDetailDto>.Ok(detail));
    }

    /// <summary>
    /// Add a new employee to COMPANY/FACTORY or a new client to CLIENTS.
    /// Suppliers are imported directly from the master database to prevent duplicates.
    /// </summary>
    [HttpPost("entities")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorEntityDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateEntity([FromBody] CreateCoordinatorEntityDto dto)
    {
        if (dto == null)
        {
            return BadRequest(ApiResponse.Fail("بيانات الإدخال غير صالحة."));
        }

        var normCat = CoordinatorHubCategories.Normalize(dto.Category);
        if (normCat != CoordinatorHubCategories.Company &&
            normCat != CoordinatorHubCategories.Factory &&
            normCat != CoordinatorHubCategories.Clients)
        {
            return BadRequest(ApiResponse.Fail("لا يمكن الإضافة يدوياً إلا ضمن أقسام: الشركة، المصنع، أو العملاء."));
        }

        var nameAr = dto.NameAr?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nameAr))
        {
            return BadRequest(ApiResponse.Fail(normCat == CoordinatorHubCategories.Clients
                ? "اسم العميل مطلوب."
                : "اسم الموظف مطلوب."));
        }

        var exists = await _context.CoordinatorEntities
            .AnyAsync(e => e.Category == normCat && e.IsActive && e.NameAr.ToLower() == nameAr.ToLower());
        if (exists)
        {
            return BadRequest(ApiResponse.Fail(normCat == CoordinatorHubCategories.Clients
                ? "يوجد عميل مسجل بهذا الاسم مسبقاً."
                : "يوجد موظف مسجل بهذا الاسم مسبقاً في هذا القسم."));
        }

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
        var msg = normCat == CoordinatorHubCategories.Clients
            ? "تم إضافة العميل بنجاح."
            : "تم إضافة الموظف بنجاح.";

        return StatusCode(StatusCodes.Status201Created, ApiResponse<CoordinatorEntityDto>.Ok(resultDto, msg));
    }

    /// <summary>
    /// Update metadata of an existing employee or client card.
    /// </summary>
    [HttpPut("entities/{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorEntityDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateEntity(int id, [FromBody] UpdateCoordinatorEntityDto dto)
    {
        var entity = await _context.CoordinatorEntities.FirstOrDefaultAsync(e => e.Id == id && e.IsActive);
        if (entity == null)
        {
            return NotFound(ApiResponse.Fail("السجل غير موجود."));
        }

        if (entity.Category == CoordinatorHubCategories.Suppliers)
        {
            return BadRequest(ApiResponse.Fail("بيانات الموردين مرتبطة بسجل الموردين الأساسي ولا يمكن تعديلها من هنا."));
        }

        var nameAr = dto?.NameAr?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nameAr))
        {
            return BadRequest(ApiResponse.Fail("الاسم مطلوب."));
        }

        var duplicate = await _context.CoordinatorEntities
            .AnyAsync(e => e.Id != id && e.Category == entity.Category && e.IsActive && e.NameAr.ToLower() == nameAr.ToLower());
        if (duplicate)
        {
            return BadRequest(ApiResponse.Fail("يوجد سجل آخر مسجل بنفس الاسم."));
        }

        entity.NameAr = nameAr;
        entity.NameEn = string.IsNullOrWhiteSpace(dto!.NameEn) ? null : dto.NameEn.Trim();
        entity.TitleOrRole = string.IsNullOrWhiteSpace(dto.TitleOrRole) ? entity.TitleOrRole : dto.TitleOrRole.Trim();
        entity.Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        entity.Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
        entity.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var resultDto = (await BuildEntityDtosAsync(new List<CoordinatorEntity> { entity })).First();
        return Ok(ApiResponse<CoordinatorEntityDto>.Ok(resultDto, "تم تحديث البيانات بنجاح."));
    }

    /// <summary>
    /// Retrieve tasks filtered by category, entity, folder, status, or search text.
    /// </summary>
    [HttpGet("tasks")]
    [ProducesResponseType(typeof(ApiResponse<List<CoordinatorTaskDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTasks(
        [FromQuery] string? category = null,
        [FromQuery] int? entityId = null,
        [FromQuery] int? folderId = null,
        [FromQuery] bool separateOnly = false,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null)
    {
        var query = _context.CoordinatorTasks.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(category) && !category.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normCat = CoordinatorHubCategories.Normalize(category);
            query = query.Where(t => t.Category == normCat);
        }

        if (entityId.HasValue && entityId.Value > 0)
        {
            query = query.Where(t => t.EntityId == entityId.Value);
        }

        if (folderId.HasValue && folderId.Value > 0)
        {
            query = query.Where(t => t.FolderId == folderId.Value);
        }
        else if (separateOnly)
        {
            query = query.Where(t => t.FolderId == null);
        }

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normSt = CoordinatorTaskStatuses.NormalizeOrNull(status);
            if (normSt != null)
            {
                query = query.Where(t => t.Status == normSt);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s)) ||
                (t.Notes != null && t.Notes.ToLower().Contains(s)));
        }

        var tasks = await query
            .OrderByDescending(t => t.UpdatedAt)
            .ThenByDescending(t => t.Id)
            .ToListAsync();

        return Ok(ApiResponse<List<CoordinatorTaskDto>>.Ok(await BuildTaskDtosAsync(tasks)));
    }

    /// <summary>
    /// Retrieve a single task with its complete chronological follow-up history.
    /// </summary>
    [HttpGet("tasks/{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorTaskDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTaskById(int id)
    {
        var task = await _context.CoordinatorTasks
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task == null)
        {
            return NotFound(ApiResponse.Fail("المهمة المطلوبة غير موجودة."));
        }

        var taskDto = (await BuildTaskDtosAsync(new List<CoordinatorTask> { task })).First();

        var followUps = await _context.CoordinatorTaskFollowUps
            .AsNoTracking()
            .Where(fu => fu.TaskId == id)
            .OrderByDescending(fu => fu.CreatedAt)
            .ThenByDescending(fu => fu.Id)
            .Select(fu => new CoordinatorTaskFollowUpDto
            {
                Id = fu.Id,
                TaskId = fu.TaskId,
                UpdateType = fu.UpdateType,
                PreviousStatus = fu.PreviousStatus,
                PreviousStatusLabel = fu.PreviousStatus == null ? null : CoordinatorTaskStatuses.GetArabicLabel(fu.PreviousStatus),
                NewStatus = fu.NewStatus,
                NewStatusLabel = CoordinatorTaskStatuses.GetArabicLabel(fu.NewStatus),
                Note = fu.Note,
                UpdatedByUserId = fu.UpdatedByUserId,
                UpdatedByName = fu.UpdatedByName,
                CreatedAt = fu.CreatedAt
            })
            .ToListAsync();

        return Ok(ApiResponse<CoordinatorTaskDetailDto>.Ok(new CoordinatorTaskDetailDto
        {
            Task = taskDto,
            FollowUps = followUps
        }));
    }

    /// <summary>
    /// Create a new task under COMPANY, FACTORY, SUPPLIERS, CLIENTS, or CEO (folder or separate).
    /// </summary>
    [HttpPost("tasks")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorTaskDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateTask([FromBody] CreateCoordinatorTaskDto dto)
    {
        if (dto == null)
        {
            return BadRequest(ApiResponse.Fail("بيانات المهمة غير صالحة."));
        }

        var title = dto.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title))
        {
            return BadRequest(ApiResponse.Fail("عنوان المهمة مطلوب."));
        }

        var normCat = CoordinatorHubCategories.Normalize(dto.Category);
        if (!CoordinatorHubCategories.IsValid(normCat))
        {
            return BadRequest(ApiResponse.Fail("تصنيف المهمة غير صالح."));
        }

        CoordinatorEntity? entity = null;
        CoordinatorTaskFolder? folder = null;

        if (normCat == CoordinatorHubCategories.Ceo)
        {
            if (dto.FolderId.HasValue && dto.FolderId.Value > 0)
            {
                folder = await _context.CoordinatorTaskFolders
                    .FirstOrDefaultAsync(f => f.Id == dto.FolderId.Value);
                if (folder == null)
                {
                    return BadRequest(ApiResponse.Fail("ملف المهام المحدد غير موجود."));
                }
            }
        }
        else
        {
            if (!dto.EntityId.HasValue || dto.EntityId.Value <= 0)
            {
                return BadRequest(ApiResponse.Fail("يرجى اختيار الشخص أو الجهة المسند إليها المهمة."));
            }

            entity = await _context.CoordinatorEntities
                .FirstOrDefaultAsync(e => e.Id == dto.EntityId.Value && e.IsActive);

            if (entity == null)
            {
                return BadRequest(ApiResponse.Fail("السجل المحدد غير موجود."));
            }

            normCat = entity.Category;
        }

        var status = string.IsNullOrWhiteSpace(dto.Status)
            ? CoordinatorTaskStatuses.Suspended
            : CoordinatorTaskStatuses.NormalizeOrNull(dto.Status);

        if (status == null)
        {
            return BadRequest(ApiResponse.Fail("حالة المهمة غير صالحة. الحالات المتاحة: معلقة، جاري التنفيذ، مكتملة."));
        }

        var (userId, fullName, _, _) = GetCurrentUser();
        var now = DateTime.UtcNow;
        var taskNumber = await GenerateNextTaskNumberAsync();

        var task = new CoordinatorTask
        {
            TaskNumber = taskNumber,
            Category = normCat,
            EntityId = entity?.Id,
            FolderId = folder?.Id,
            Title = title,
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            Status = status,
            CreatedByUserId = userId == Guid.Empty ? null : userId,
            CreatedByName = fullName,
            CreatedAt = now,
            UpdatedAt = now,
            CompletedAt = status == CoordinatorTaskStatuses.Completed ? now : null
        };

        await _context.CoordinatorTasks.AddAsync(task);
        await _context.SaveChangesAsync();

        var initialNote = !string.IsNullOrWhiteSpace(task.Notes)
            ? $"تم إنشاء المهمة — ملاحظات: {task.Notes}"
            : "تم إنشاء المهمة.";

        var followUp = new CoordinatorTaskFollowUp
        {
            TaskId = task.Id,
            UpdateType = "CREATED",
            PreviousStatus = null,
            NewStatus = status,
            Note = initialNote,
            UpdatedByUserId = userId == Guid.Empty ? null : userId,
            UpdatedByName = fullName,
            CreatedAt = now
        };

        await _context.CoordinatorTaskFollowUps.AddAsync(followUp);

        if (folder != null)
        {
            folder.UpdatedAt = now;
        }

        await _context.SaveChangesAsync();

        var resultDto = MapTaskDto(task, entity, folder, 1, followUp);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<CoordinatorTaskDto>.Ok(resultDto, "تم إنشاء المهمة بنجاح."));
    }

    /// <summary>
    /// Append a chronological follow-up update and/or change task status.
    /// Previous follow-up history is NEVER overwritten.
    /// </summary>
    [HttpPost("tasks/{id:int}/follow-ups")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorTaskDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddFollowUp(int id, [FromBody] AddCoordinatorFollowUpDto dto)
    {
        if (dto == null)
        {
            return BadRequest(ApiResponse.Fail("بيانات التحديث غير صالحة."));
        }

        var task = await _context.CoordinatorTasks.FirstOrDefaultAsync(t => t.Id == id);
        if (task == null)
        {
            return NotFound(ApiResponse.Fail("المهمة المطلوبة غير موجودة."));
        }

        var noteText = dto.Note?.Trim();
        var prevStatus = task.Status;
        var nextStatus = prevStatus;

        if (!string.IsNullOrWhiteSpace(dto.Status))
        {
            var normalized = CoordinatorTaskStatuses.NormalizeOrNull(dto.Status);
            if (normalized == null)
            {
                return BadRequest(ApiResponse.Fail("حالة غير صالحة. الحالات المتاحة: معلقة، جاري التنفيذ، مكتملة."));
            }
            nextStatus = normalized;
        }

        bool statusChanged = !string.Equals(prevStatus, nextStatus, StringComparison.OrdinalIgnoreCase);
        bool hasNote = !string.IsNullOrWhiteSpace(noteText);

        if (!statusChanged && !hasNote)
        {
            return BadRequest(ApiResponse.Fail("يرجى تغيير الحالة أو إدخال ملاحظة متابعة."));
        }

        var (userId, fullName, _, _) = GetCurrentUser();
        var now = DateTime.UtcNow;

        task.Status = nextStatus;
        task.UpdatedAt = now;

        if (nextStatus == CoordinatorTaskStatuses.Completed)
        {
            if (statusChanged || task.CompletedAt == null)
            {
                task.CompletedAt = now;
            }
        }
        else if (statusChanged)
        {
            task.CompletedAt = null;
        }

        var followUp = new CoordinatorTaskFollowUp
        {
            TaskId = task.Id,
            UpdateType = statusChanged ? "STATUS_CHANGE" : "FOLLOW_UP_NOTE",
            PreviousStatus = prevStatus,
            NewStatus = nextStatus,
            Note = hasNote
                ? noteText
                : $"تم تغيير الحالة من «{CoordinatorTaskStatuses.GetArabicLabel(prevStatus)}» إلى «{CoordinatorTaskStatuses.GetArabicLabel(nextStatus)}».",
            UpdatedByUserId = userId == Guid.Empty ? null : userId,
            UpdatedByName = fullName,
            CreatedAt = now
        };

        await _context.CoordinatorTaskFollowUps.AddAsync(followUp);

        if (task.FolderId.HasValue)
        {
            var folder = await _context.CoordinatorTaskFolders.FirstOrDefaultAsync(f => f.Id == task.FolderId.Value);
            if (folder != null) folder.UpdatedAt = now;
        }

        await _context.SaveChangesAsync();

        var refreshedDto = (await BuildTaskDtosAsync(new List<CoordinatorTask> { task })).First();
        var followUps = await _context.CoordinatorTaskFollowUps
            .AsNoTracking()
            .Where(fu => fu.TaskId == id)
            .OrderByDescending(fu => fu.CreatedAt)
            .ThenByDescending(fu => fu.Id)
            .Select(fu => new CoordinatorTaskFollowUpDto
            {
                Id = fu.Id,
                TaskId = fu.TaskId,
                UpdateType = fu.UpdateType,
                PreviousStatus = fu.PreviousStatus,
                PreviousStatusLabel = fu.PreviousStatus == null ? null : CoordinatorTaskStatuses.GetArabicLabel(fu.PreviousStatus),
                NewStatus = fu.NewStatus,
                NewStatusLabel = CoordinatorTaskStatuses.GetArabicLabel(fu.NewStatus),
                Note = fu.Note,
                UpdatedByUserId = fu.UpdatedByUserId,
                UpdatedByName = fu.UpdatedByName,
                CreatedAt = fu.CreatedAt
            })
            .ToListAsync();

        return Ok(ApiResponse<CoordinatorTaskDetailDto>.Ok(
            new CoordinatorTaskDetailDto { Task = refreshedDto, FollowUps = followUps },
            statusChanged ? "تم تحديث حالة المهمة وحفظ سجل المتابعة بنجاح." : "تم إضافة تحديث المتابعة بنجاح."));
    }

    /// <summary>
    /// Retrieve CEO section overview: all task folders with progress + independent separate tasks.
    /// </summary>
    [HttpGet("ceo/overview")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorCeoOverviewDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCeoOverview([FromQuery] string? status = null, [FromQuery] string? search = null)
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
            .OrderByDescending(t => t.UpdatedAt)
            .ThenByDescending(t => t.Id)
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

        var separateQuery = allCeoTasks.Where(t => t.FolderId == null);
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normSt = CoordinatorTaskStatuses.NormalizeOrNull(status);
            if (normSt != null) separateQuery = separateQuery.Where(t => t.Status == normSt);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            separateQuery = separateQuery.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s)));
        }

        var separateDtos = await BuildTaskDtosAsync(separateQuery.ToList());

        var overview = new CoordinatorCeoOverviewDto
        {
            FoldersCount = folders.Count,
            SeparateTasksCount = allCeoTasks.Count(t => t.FolderId == null),
            TotalTasks = allCeoTasks.Count,
            SuspendedTasks = allCeoTasks.Count(t => t.Status == CoordinatorTaskStatuses.Suspended),
            ProcessingTasks = allCeoTasks.Count(t => t.Status == CoordinatorTaskStatuses.Processing),
            CompletedTasks = allCeoTasks.Count(t => t.Status == CoordinatorTaskStatuses.Completed),
            Folders = folderDtos,
            SeparateTasks = separateDtos
        };

        return Ok(ApiResponse<CoordinatorCeoOverviewDto>.Ok(overview));
    }

    /// <summary>
    /// Retrieve single CEO task folder with full progress metrics and all tasks inside it.
    /// </summary>
    [HttpGet("ceo/folders/{folderId:int}")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorFolderDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCeoFolderById(int folderId, [FromQuery] string? status = null, [FromQuery] string? search = null)
    {
        var folder = await _context.CoordinatorTaskFolders
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == folderId);

        if (folder == null)
        {
            return NotFound(ApiResponse.Fail("ملف المهام المطلوب غير موجود."));
        }

        var allFolderTasks = await _context.CoordinatorTasks
            .AsNoTracking()
            .Where(t => t.FolderId == folderId)
            .OrderByDescending(t => t.UpdatedAt)
            .ThenByDescending(t => t.Id)
            .ToListAsync();

        var filtered = allFolderTasks.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normSt = CoordinatorTaskStatuses.NormalizeOrNull(status);
            if (normSt != null) filtered = filtered.Where(t => t.Status == normSt);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            filtered = filtered.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                (t.Description != null && t.Description.ToLower().Contains(s)));
        }

        var detail = new CoordinatorFolderDetailDto
        {
            Folder = MapFolderDto(folder, allFolderTasks),
            Tasks = await BuildTaskDtosAsync(filtered.ToList())
        };

        return Ok(ApiResponse<CoordinatorFolderDetailDto>.Ok(detail));
    }

    /// <summary>
    /// Create a new CEO task folder.
    /// </summary>
    [HttpPost("ceo/folders")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorFolderDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateCeoFolder([FromBody] CreateCoordinatorFolderDto dto)
    {
        var name = dto?.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest(ApiResponse.Fail("اسم ملف المهام مطلوب."));
        }

        var (userId, fullName, _, _) = GetCurrentUser();
        var now = DateTime.UtcNow;
        var folderNumber = await GenerateNextFolderNumberAsync();

        var folder = new CoordinatorTaskFolder
        {
            FolderNumber = folderNumber,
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

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<CoordinatorFolderDto>.Ok(MapFolderDto(folder, new List<CoordinatorTask>()), "تم إنشاء ملف المهام بنجاح."));
    }

    /// <summary>
    /// Update an existing CEO task folder metadata.
    /// </summary>
    [HttpPut("ceo/folders/{folderId:int}")]
    [ProducesResponseType(typeof(ApiResponse<CoordinatorFolderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateCeoFolder(int folderId, [FromBody] UpdateCoordinatorFolderDto dto)
    {
        var folder = await _context.CoordinatorTaskFolders.FirstOrDefaultAsync(f => f.Id == folderId);
        if (folder == null)
        {
            return NotFound(ApiResponse.Fail("ملف المهام المطلوب غير موجود."));
        }

        var name = dto?.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest(ApiResponse.Fail("اسم ملف المهام مطلوب."));
        }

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
    // Reuses IItTransactionHistoryService directly (zero data duplication).
    // ZERO write/edit/approve/reject/delete endpoints exist under /supervision/.
    // =========================================================================

    private async Task<(bool Allowed, string? DenialReason, UserAccount? User)> VerifySupervisionAccessAsync(CancellationToken ct)
    {
        var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(idStr, out var userId) || userId == Guid.Empty)
        {
            return (false, "معرف المستخدم غير صالح.", null);
        }

        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user == null || !user.IsActive || user.IsSuspended)
        {
            return (false, "الحساب غير نشط أو تم تعليقه.", null);
        }

        if (!AppRoles.HasCoordinationAccess(user.Role))
        {
            _logger.LogWarning("Blocked Coordinator Supervision access attempt by unauthorized user {Username} ({Role}).",
                user.Username, user.Role);
            return (false, "قسم الرقابة مخصص حصرياً للمنسق والإدارة العليا وتقنية المعلومات.", null);
        }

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

    /// <summary>
    /// Read-only paginated global transaction history across all FaceStone departments.
    /// </summary>
    [HttpGet("supervision/transactions")]
    [ProducesResponseType(typeof(ApiResponse<ItTransactionListResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetSupervisionTransactions(
        [FromQuery] ItTransactionFilterDto filter,
        CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifySupervisionAccessAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var result = await _txHistory.GetTransactionsAsync(filter ?? new ItTransactionFilterDto(), ct);
        return Ok(ApiResponse<ItTransactionListResponseDto>.Ok(result));
    }

    /// <summary>
    /// Read-only detailed view of a single transaction with related records and attachments.
    /// </summary>
    [HttpGet("supervision/transactions/{key}")]
    [ProducesResponseType(typeof(ApiResponse<ItTransactionDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSupervisionTransactionDetail(string key, CancellationToken ct)
    {
        var (allowed, reason, _) = await VerifySupervisionAccessAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var detail = await _txHistory.GetTransactionDetailAsync(key, ct);
        if (detail == null)
            return NotFound(ApiResponse.Fail("العملية المطلوبة غير موجودة."));

        RewriteAttachmentUrlsForSupervision(detail.Attachments);
        return Ok(ApiResponse<ItTransactionDetailDto>.Ok(detail));
    }

    /// <summary>
    /// Read-only inline preview of a supported transaction attachment (PDF, JPG, JPEG, PNG).
    /// </summary>
    [HttpGet("supervision/transactions/attachments/{attKey}/preview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PreviewSupervisionAttachment(string attKey, CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifySupervisionAccessAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var resolved = await _txHistory.ResolveAttachmentAsync(attKey, ct);
        if (resolved == null)
            return NotFound(ApiResponse.Fail("المرفق غير موجود أو غير متاح على الخادم."));

        if (!resolved.IsPreviewable)
            return BadRequest(ApiResponse.Fail("صيغة الملف غير مدعومة للمعاينة المباشرة؛ يمكنك تحميل الملف الأصلي."));

        _logger.LogInformation("Coordinator Supervision ({Username}, {Role}) previewing attachment {FileName}.",
            user!.Username, user.Role, resolved.OriginalFileName);

        var encodedName = Uri.EscapeDataString(resolved.OriginalFileName);
        Response.Headers["Content-Disposition"] = $"inline; filename=\"{encodedName}\"; filename*=UTF-8''{encodedName}";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.DiskPath, resolved.ContentType, enableRangeProcessing: true);
    }

    /// <summary>
    /// Read-only download of an original transaction attachment preserving original bytes and name.
    /// </summary>
    [HttpGet("supervision/transactions/attachments/{attKey}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadSupervisionAttachment(string attKey, CancellationToken ct)
    {
        var (allowed, reason, user) = await VerifySupervisionAccessAsync(ct);
        if (!allowed)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail(reason ?? "غير مصرح بالوصول."));

        var resolved = await _txHistory.ResolveAttachmentAsync(attKey, ct);
        if (resolved == null)
            return NotFound(ApiResponse.Fail("المرفق غير موجود أو غير متاح على الخادم."));

        _logger.LogInformation("Coordinator Supervision ({Username}, {Role}) downloading attachment {FileName}.",
            user!.Username, user.Role, resolved.OriginalFileName);

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(resolved.DiskPath, resolved.ContentType,
            fileDownloadName: resolved.OriginalFileName, enableRangeProcessing: true);
    }
}
