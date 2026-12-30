using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FaceStone.Web.Controllers;

[ApiController]
[Route("api/storage/stores")]
[Authorize(Policy = "StorageAccess")]
[Produces("application/json")]
public class WarehouseStoresController : ControllerBase
{
    public const string StoreMechanical = "MECHANICAL";
    public const string StoreElectrical = "ELECTRICAL";
    public const string StoreMotors = "MOTORS";
    public const string ConditionWorking = "WORKING";
    public const string ConditionBroken = "BROKEN";
    public const string ConditionMaintenance = "MAINTENANCE";
    public const string IssueTypeBorrow = "BORROW";
    public const string IssueTypePermanent = "PERMANENT";

    private readonly FaceStoneDbContext _db;
    private readonly ILogger<WarehouseStoresController> _logger;

    public WarehouseStoresController(FaceStoneDbContext db, ILogger<WarehouseStoresController> logger)
    {
        _db = db;
        _logger = logger;
    }

    private (bool IsManager, Guid? UserId, string UserName) GetCurrentActor()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value
            ?? User.FindFirst("role")?.Value
            ?? string.Empty;
        var isManager = role.Equals(AppRoles.StorageManager, StringComparison.OrdinalIgnoreCase) ||
                        role.Equals(AppRoles.StorageManagerCode, StringComparison.OrdinalIgnoreCase) ||
                        role.Equals(AppRoles.StorageManagerDisplay, StringComparison.OrdinalIgnoreCase);

        Guid? userId = null;
        if (Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var parsedId))
        {
            userId = parsedId;
        }

        var userName = User.Identity?.Name ?? User.FindFirst(ClaimTypes.Name)?.Value ?? "مدير المستودع";
        return (isManager, userId, userName);
    }

    private IActionResult? EnsureWarehouseManagerWriteAccess(out Guid? actorUserId, out string actorName)
    {
        var (isManager, uid, name) = GetCurrentActor();
        actorUserId = uid;
        actorName = name;
        if (!isManager)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("غير مصرح: هذه العمليات متاحة فقط لمدير المستودع."));
        }
        return null;
    }

    private static string? NormalizeStoreType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Trim().ToUpperInvariant() switch
        {
            "MECHANICAL" or "MECH" => StoreMechanical,
            "ELECTRICAL" or "ELEC" => StoreElectrical,
            "MOTORS" or "MOTOR" or "ENGINE" => StoreMotors,
            _ => null
        };
    }

    private static string? NormalizeConditionStatus(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return ConditionWorking;
        return raw.Trim().ToUpperInvariant() switch
        {
            "WORKING" or "GOOD" or "OK" or "سليم" or "سليمة" => ConditionWorking,
            "BROKEN" or "DAMAGED" or "BURNT" or "عطلان" or "عطلانة" or "محروق" => ConditionBroken,
            "MAINTENANCE" or "REPAIR" or "صيانة" => ConditionMaintenance,
            _ => null
        };
    }

    private static string ConditionToArabic(string? condition) => (condition ?? ConditionWorking).Trim().ToUpperInvariant() switch
    {
        ConditionWorking => "سليم",
        ConditionBroken => "عطلان",
        ConditionMaintenance => "صيانة",
        _ => "سليم"
    };

    private static bool IsWorkingCondition(string? condition) =>
        string.Equals(string.IsNullOrWhiteSpace(condition) ? ConditionWorking : condition.Trim(), ConditionWorking, StringComparison.OrdinalIgnoreCase);

    private static string? NormalizeIssueType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return IssueTypePermanent;
        return raw.Trim().ToUpperInvariant() switch
        {
            "BORROW" or "TEMPORARY" or "TEMP" or "TEMPORARY_BORROWING" => IssueTypeBorrow,
            "PERMANENT" or "PERM" or "PERMANENT_USE" or "PERMANENTLY_ISSUED" => IssueTypePermanent,
            _ => null
        };
    }

    private static string? NormalizeAdjustmentType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Trim().ToUpperInvariant() switch
        {
            "ADDITIONAL_STOCK" or "ADDITION" or "ADD" => "ADDITIONAL_STOCK",
            "DAMAGED" => "DAMAGED",
            "LOST" => "LOST",
            "PHYSICAL_CORRECTION" or "CORRECTION" => "PHYSICAL_CORRECTION",
            _ => null
        };
    }

    private static string AdjustmentTypeArabic(string type) => type switch
    {
        "ADDITIONAL_STOCK" => "إضافة رصيد وارد",
        "DAMAGED" => "خصم تالف / هالك",
        "LOST" => "خصم مفقود",
        "PHYSICAL_CORRECTION" => "تصحيح جرد فعلي",
        _ => type
    };

    private static string StatusToArabic(string status) => status switch
    {
        "BORROWED" => "مستعار",
        "PARTIALLY_RETURNED" => "تم إرجاع جزء",
        "RETURNED" => "تم الإرجاع",
        "OVERDUE" => "متأخر في الإرجاع",
        "PERMANENTLY_ISSUED" => "صرف نهائي",
        _ => status
    };

    private static string ComputeEffectiveStatus(WarehouseStoreIssueRecord r, DateTime today, out decimal remaining, out bool isOverdue)
    {
        if (string.Equals(r.IssueType, IssueTypePermanent, StringComparison.OrdinalIgnoreCase))
        {
            remaining = 0m;
            isOverdue = false;
            return "PERMANENTLY_ISSUED";
        }

        remaining = Math.Max(0m, r.QuantityIssued - r.ReturnedQuantity);
        if (remaining <= 0m)
        {
            isOverdue = false;
            return "RETURNED";
        }

        isOverdue = r.ExpectedReturnDate.HasValue && r.ExpectedReturnDate.Value.Date < today;
        if (isOverdue)
        {
            return "OVERDUE";
        }

        return r.ReturnedQuantity > 0m ? "PARTIALLY_RETURNED" : "BORROWED";
    }

    private static WarehouseStoreItemDto MapItemDto(WarehouseStoreItem x)
    {
        var cond = string.IsNullOrWhiteSpace(x.ConditionStatus) ? ConditionWorking : x.ConditionStatus.Trim().ToUpperInvariant();
        var isWorking = IsWorkingCondition(cond);
        return new WarehouseStoreItemDto
        {
            Id = x.Id,
            StoreType = x.StoreType,
            ItemName = x.ItemName,
            Description = x.Description,
            TotalQuantity = x.TotalQuantity,
            AvailableQuantity = isWorking ? (x.TotalQuantity - x.BorrowedQuantity - x.IssuedQuantity) : 0m,
            BorrowedQuantity = x.BorrowedQuantity,
            IssuedQuantity = x.IssuedQuantity,
            Unit = string.IsNullOrWhiteSpace(x.Unit) ? "قطعة" : x.Unit,
            Notes = x.Notes,
            ConditionStatus = cond,
            ConditionStatusAr = ConditionToArabic(cond),
            ConditionDetails = x.ConditionDetails,
            ConditionUpdatedAt = x.ConditionUpdatedAt,
            ConditionUpdatedBy = x.ConditionUpdatedBy,
            IsInitialSeed = x.IsInitialSeed,
            CreatedBy = x.CreatedBy,
            CreatedAt = x.CreatedAt,
            UpdatedAt = x.UpdatedAt
        };
    }

    private static WarehouseStoreIssueDto MapIssueDto(WarehouseStoreIssueRecord r, DateTime today)
    {
        var effStatus = ComputeEffectiveStatus(r, today, out var remaining, out var isOverdue);
        var isBorrow = string.Equals(r.IssueType, IssueTypeBorrow, StringComparison.OrdinalIgnoreCase);

        return new WarehouseStoreIssueDto
        {
            Id = r.Id,
            StoreItemId = r.StoreItemId,
            StoreType = r.StoreType,
            IssueType = isBorrow ? IssueTypeBorrow : IssueTypePermanent,
            IssueTypeAr = isBorrow ? "استعارة مؤقتة" : "استخدام / صرف نهائي",
            ItemName = r.ItemNameSnapshot,
            Unit = r.UnitSnapshot,
            EmployeeUserId = r.EmployeeUserId,
            StoreEmployeeId = r.StoreEmployeeId,
            EmployeeName = r.EmployeeName,
            EmployeeDepartment = r.EmployeeDepartment,
            QuantityIssued = r.QuantityIssued,
            ReturnedQuantity = r.ReturnedQuantity,
            RemainingBorrowedQuantity = remaining,
            IssuedAt = r.IssuedAt,
            ExpectedReturnDate = r.ExpectedReturnDate,
            ActualReturnAt = r.ActualReturnAt,
            ReturnNotes = r.ReturnNotes,
            Status = effStatus,
            StatusAr = StatusToArabic(effStatus),
            IsOverdue = isOverdue,
            CanReturn = isBorrow && remaining > 0m,
            Purpose = r.Purpose,
            Notes = r.Notes,
            IssuedBy = r.IssuedBy,
            CreatedAt = r.CreatedAt
        };
    }

    [HttpGet("permissions")]
    public IActionResult GetPermissions()
    {
        var (isManager, _, userName) = GetCurrentActor();
        return Ok(ApiResponse<object>.Ok(new
        {
            canManage = isManager,
            actorName = userName
        }));
    }

    /// <summary>
    /// Returns all eligible employees for Mechanical & Electrical Store lending/issuance:
    /// all active records from the dedicated WarehouseStoreEmployees directory (28 names, no login accounts created),
    /// plus any active login-account Users not already linked to a directory record (zero duplicates, zero hidden roles).
    /// </summary>
    [HttpGet("employees")]
    [ProducesResponseType(typeof(ApiResponse<List<WarehouseStoreEmployeeOptionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStoreEligibleEmployees()
    {
        var directoryRows = await _db.WarehouseStoreEmployees
            .AsNoTracking()
            .Where(e => e.IsActive)
            .OrderBy(e => e.DisplayOrder)
            .ThenBy(e => e.FullName)
            .ToListAsync();

        var activeUsers = await _db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && !u.IsSuspended)
            .OrderBy(u => u.FullName)
            .ToListAsync();

        var activeUsersById = activeUsers.ToDictionary(u => u.Id, u => u);
        var linkedUserIds = new HashSet<Guid>();
        var result = new List<WarehouseStoreEmployeeOptionDto>();

        foreach (var emp in directoryRows)
        {
            string? dept = emp.Department;
            string? role = null;
            bool hasLogin = false;

            if (emp.LinkedUserId.HasValue)
            {
                linkedUserIds.Add(emp.LinkedUserId.Value);
                if (activeUsersById.TryGetValue(emp.LinkedUserId.Value, out var matchedUser))
                {
                    hasLogin = true;
                    role = matchedUser.Role;
                    if (string.IsNullOrWhiteSpace(dept))
                    {
                        dept = string.IsNullOrWhiteSpace(matchedUser.Department)
                            ? AppRoles.GetDefaultDepartmentForRole(matchedUser.Role)
                            : matchedUser.Department;
                    }
                }
            }

            result.Add(new WarehouseStoreEmployeeOptionDto
            {
                SelectionKey = $"emp:{emp.Id}",
                StoreEmployeeId = emp.Id,
                UserId = emp.LinkedUserId,
                FullName = emp.FullName,
                Department = dept,
                Role = role,
                Source = "DIRECTORY",
                DisplayOrder = emp.DisplayOrder,
                HasLoginAccount = hasLogin
            });
        }

        var nextOrder = 1000;
        foreach (var u in activeUsers)
        {
            if (linkedUserIds.Contains(u.Id)) continue;

            var dept = string.IsNullOrWhiteSpace(u.Department)
                ? AppRoles.GetDefaultDepartmentForRole(u.Role)
                : u.Department;

            result.Add(new WarehouseStoreEmployeeOptionDto
            {
                SelectionKey = $"usr:{u.Id}",
                StoreEmployeeId = null,
                UserId = u.Id,
                FullName = u.FullName,
                Department = dept,
                Role = u.Role,
                Source = "USER",
                DisplayOrder = nextOrder++,
                HasLoginAccount = true
            });
        }

        return Ok(ApiResponse<List<WarehouseStoreEmployeeOptionDto>>.Ok(result));
    }

    [HttpGet("overview")]
    [ProducesResponseType(typeof(ApiResponse<WarehouseStoresOverviewDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview()
    {
        var today = DateTime.Now.Date;
        var items = await _db.WarehouseStoreItems.AsNoTracking().ToListAsync();
        var issueRecords = await _db.WarehouseStoreIssueRecords.AsNoTracking()
            .Select(r => new { r.StoreType, r.IssueType, r.QuantityIssued, r.ReturnedQuantity, r.ExpectedReturnDate })
            .ToListAsync();
        var adjCounts = await _db.WarehouseStoreAdjustmentRecords.AsNoTracking()
            .GroupBy(r => r.StoreType)
            .Select(g => new { StoreType = g.Key, Cnt = g.Count() })
            .ToListAsync();

        WarehouseStoreSummaryDto BuildSummary(string storeType)
        {
            var storeItems = items.Where(i => i.StoreType == storeType).ToList();
            var workingItems = storeItems.Where(i => IsWorkingCondition(i.ConditionStatus)).ToList();
            var brokenItems = storeItems.Where(i => !IsWorkingCondition(i.ConditionStatus)).ToList();
            var storeIssues = issueRecords.Where(r => r.StoreType == storeType).ToList();
            var overdueCnt = storeIssues.Count(r =>
                r.IssueType == IssueTypeBorrow &&
                (r.QuantityIssued - r.ReturnedQuantity) > 0m &&
                r.ExpectedReturnDate.HasValue &&
                r.ExpectedReturnDate.Value.Date < today);

            return new WarehouseStoreSummaryDto
            {
                StoreType = storeType,
                ItemsCount = storeItems.Count,
                WorkingItemsCount = workingItems.Count,
                BrokenItemsCount = brokenItems.Count,
                SumTotalQuantity = storeItems.Sum(i => i.TotalQuantity),
                SumWorkingTotalQuantity = workingItems.Sum(i => i.TotalQuantity),
                SumBrokenQuantity = brokenItems.Sum(i => i.TotalQuantity),
                SumAvailableQuantity = workingItems.Sum(i => i.TotalQuantity - i.BorrowedQuantity - i.IssuedQuantity),
                SumBorrowedQuantity = storeItems.Sum(i => i.BorrowedQuantity),
                SumIssuedQuantity = storeItems.Sum(i => i.IssuedQuantity),
                OutOfStockCount = workingItems.Count(i => (i.TotalQuantity - i.BorrowedQuantity - i.IssuedQuantity) <= 0),
                OverdueBorrowsCount = overdueCnt,
                IssuesCount = storeIssues.Count,
                AdjustmentsCount = adjCounts.FirstOrDefault(x => x.StoreType == storeType)?.Cnt ?? 0
            };
        }

        return Ok(ApiResponse<WarehouseStoresOverviewDto>.Ok(new WarehouseStoresOverviewDto
        {
            Mechanical = BuildSummary(StoreMechanical),
            Electrical = BuildSummary(StoreElectrical),
            Motors = BuildSummary(StoreMotors)
        }));
    }

    [HttpGet("{storeType}/items")]
    [ProducesResponseType(typeof(ApiResponse<List<WarehouseStoreItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetStoreItems(
        string storeType,
        [FromQuery] string? search = null,
        [FromQuery] string? stockFilter = null,
        [FromQuery] string? conditionFilter = null)
    {
        var normalizedStore = NormalizeStoreType(storeType);
        if (normalizedStore == null)
        {
            return BadRequest(ApiResponse.Fail("نوع المخزن غير صالح. يجب أن يكون MECHANICAL أو ELECTRICAL أو MOTORS."));
        }

        var query = _db.WarehouseStoreItems
            .AsNoTracking()
            .Where(i => i.StoreType == normalizedStore)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(conditionFilter) && !conditionFilter.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var cf = conditionFilter.Trim().ToUpperInvariant();
            if (cf == "NOT_WORKING")
            {
                query = query.Where(i => i.ConditionStatus != ConditionWorking);
            }
            else
            {
                var normCond = NormalizeConditionStatus(cf);
                if (normCond != null)
                {
                    query = query.Where(i => i.ConditionStatus == normCond);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(stockFilter) && !stockFilter.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var sf = stockFilter.Trim().ToUpperInvariant();
            if (sf == "AVAILABLE")
            {
                query = query.Where(i => i.ConditionStatus == ConditionWorking && (i.TotalQuantity - i.BorrowedQuantity - i.IssuedQuantity) > 0);
            }
            else if (sf == "OUT")
            {
                query = query.Where(i => i.ConditionStatus == ConditionWorking && (i.TotalQuantity - i.BorrowedQuantity - i.IssuedQuantity) <= 0);
            }
            else if (sf == "BORROWED")
            {
                query = query.Where(i => i.BorrowedQuantity > 0);
            }
            else if (sf == "ISSUED")
            {
                query = query.Where(i => i.IssuedQuantity > 0);
            }
            else if (sf == "WORKING")
            {
                query = query.Where(i => i.ConditionStatus == ConditionWorking);
            }
            else if (sf == "BROKEN")
            {
                query = query.Where(i => i.ConditionStatus != ConditionWorking);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.ItemName.ToLower().Contains(s) ||
                (i.Description != null && i.Description.ToLower().Contains(s)) ||
                (i.ConditionDetails != null && i.ConditionDetails.ToLower().Contains(s)) ||
                (i.Notes != null && i.Notes.ToLower().Contains(s)) ||
                i.Unit.ToLower().Contains(s));
        }

        var list = await query.OrderBy(i => i.Id).ToListAsync();
        return Ok(ApiResponse<List<WarehouseStoreItemDto>>.Ok(list.Select(MapItemDto).ToList()));
    }

    [HttpPost("items")]
    [ProducesResponseType(typeof(ApiResponse<WarehouseStoreItemDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateStoreItem([FromBody] CreateWarehouseStoreItemDto dto)
    {
        var deny = EnsureWarehouseManagerWriteAccess(out var actorUserId, out var actorName);
        if (deny != null) return deny;

        if (dto == null || string.IsNullOrWhiteSpace(dto.ItemName))
        {
            return BadRequest(ApiResponse.Fail("اسم الأداة / المعدة مطلوب."));
        }

        var normalizedStore = NormalizeStoreType(dto.StoreType);
        if (normalizedStore == null)
        {
            return BadRequest(ApiResponse.Fail("المخزن المحدد غير صالح."));
        }

        if (dto.InitialQuantity < 0)
        {
            return BadRequest(ApiResponse.Fail("الكمية الابتدائية يجب أن تكون صفر أو أكبر."));
        }

        var clientRequestId = string.IsNullOrWhiteSpace(dto.ClientRequestId) ? null : dto.ClientRequestId.Trim();
        if (clientRequestId != null && clientRequestId.Length > 64)
        {
            clientRequestId = clientRequestId.Substring(0, 64);
        }

        if (clientRequestId != null)
        {
            var existingByReq = await _db.WarehouseStoreItems
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.ClientRequestId == clientRequestId);
            if (existingByReq != null)
            {
                return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(MapItemDto(existingByReq), "تم حفظ الصنف مسبقاً."));
            }
        }

        var cleanName = dto.ItemName.Trim();
        var normalizedName = cleanName.ToLowerInvariant();
        var duplicate = await _db.WarehouseStoreItems
            .AsNoTracking()
            .AnyAsync(i => i.StoreType == normalizedStore && i.NormalizedItemName == normalizedName);

        if (duplicate)
        {
            return Conflict(ApiResponse.Fail($"الصنف \"{cleanName}\" موجود بالفعل في هذا المخزن. يمكنك تعديل رصيده عبر تسوية المخزون."));
        }

        var condStatus = NormalizeConditionStatus(dto.ConditionStatus);
        if (condStatus == null)
        {
            return BadRequest(ApiResponse.Fail("حالة الصنف غير صالحة. القيم المسموحة: سليم / عطلان / صيانة."));
        }
        var condDetails = string.IsNullOrWhiteSpace(dto.ConditionDetails) ? null : dto.ConditionDetails.Trim();

        var item = new WarehouseStoreItem
        {
            StoreType = normalizedStore,
            ImportKey = null,
            ItemName = cleanName,
            NormalizedItemName = normalizedName,
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            TotalQuantity = decimal.Round(dto.InitialQuantity, 2, MidpointRounding.AwayFromZero),
            BorrowedQuantity = 0m,
            IssuedQuantity = 0m,
            Unit = string.IsNullOrWhiteSpace(dto.Unit) ? (normalizedStore == StoreMotors ? "ماتور" : "قطعة") : dto.Unit.Trim(),
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            ConditionStatus = condStatus,
            ConditionDetails = condDetails,
            ConditionUpdatedAt = DateTime.UtcNow,
            ConditionUpdatedBy = actorName,
            ClientRequestId = clientRequestId,
            IsInitialSeed = false,
            CreatedBy = actorName,
            CreatedByUserId = actorUserId,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            _db.WarehouseStoreItems.Add(item);
            await _db.SaveChangesAsync();

            if (normalizedStore == StoreMotors)
            {
                _db.WarehouseStoreConditionHistory.Add(new WarehouseStoreConditionHistoryRecord
                {
                    StoreItemId = item.Id,
                    StoreType = item.StoreType,
                    ItemNameSnapshot = item.ItemName,
                    PreviousCondition = condStatus,
                    NewCondition = condStatus,
                    ConditionDetails = condDetails,
                    Notes = "تسجيل أولي عند إضافة الماتور",
                    ChangedBy = actorName,
                    ChangedByUserId = actorUserId,
                    ChangedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
            }
        }
        catch (DbUpdateException) when (clientRequestId != null)
        {
            var raced = await _db.WarehouseStoreItems.AsNoTracking().FirstOrDefaultAsync(i => i.ClientRequestId == clientRequestId);
            if (raced != null)
            {
                return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(MapItemDto(raced), "تم حفظ الصنف."));
            }
            throw;
        }

        return CreatedAtAction(nameof(GetStoreItems), new { storeType = item.StoreType },
            ApiResponse<WarehouseStoreItemDto>.Ok(MapItemDto(item), $"تم إضافة الصنف \"{item.ItemName}\" بنجاح."));
    }

    [HttpPut("items/{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<WarehouseStoreItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStoreItem(int id, [FromBody] UpdateWarehouseStoreItemDto dto)
    {
        var deny = EnsureWarehouseManagerWriteAccess(out _, out var actorName);
        if (deny != null) return deny;

        if (dto == null || string.IsNullOrWhiteSpace(dto.ItemName))
        {
            return BadRequest(ApiResponse.Fail("اسم الصنف / الماتور مطلوب."));
        }

        var item = await _db.WarehouseStoreItems.FirstOrDefaultAsync(i => i.Id == id);
        if (item == null)
        {
            return NotFound(ApiResponse.Fail("الصنف المطلوب غير موجود."));
        }

        var cleanName = dto.ItemName.Trim();
        var normName = cleanName.ToLowerInvariant();
        var duplicate = await _db.WarehouseStoreItems.AsNoTracking()
            .AnyAsync(i => i.Id != id && i.StoreType == item.StoreType && i.NormalizedItemName == normName);
        if (duplicate)
        {
            return Conflict(ApiResponse.Fail($"يوجد صنف آخر بنفس الاسم \"{cleanName}\" في هذا المخزن."));
        }

        item.ItemName = cleanName;
        item.NormalizedItemName = normName;
        item.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        item.Unit = string.IsNullOrWhiteSpace(dto.Unit) ? item.Unit : dto.Unit.Trim();
        item.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedBy = actorName;

        await _db.SaveChangesAsync();
        return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(MapItemDto(item), $"تم تحديث بيانات \"{item.ItemName}\" بنجاح."));
    }

    [HttpPost("items/{id:int}/condition")]
    [ProducesResponseType(typeof(ApiResponse<WarehouseStoreItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStoreItemCondition(int id, [FromBody] UpdateWarehouseStoreItemConditionDto dto)
    {
        var deny = EnsureWarehouseManagerWriteAccess(out var actorUserId, out var actorName);
        if (deny != null) return deny;

        if (dto == null)
        {
            return BadRequest(ApiResponse.Fail("بيانات تحديث الحالة مطلوبة."));
        }

        var newCond = NormalizeConditionStatus(dto.ConditionStatus);
        if (newCond == null)
        {
            return BadRequest(ApiResponse.Fail("الحالة المحددة غير صالحة. القيم المسموحة: سليم / عطلان / صيانة."));
        }

        var clientRequestId = string.IsNullOrWhiteSpace(dto.ClientRequestId) ? null : dto.ClientRequestId.Trim();
        if (clientRequestId != null && clientRequestId.Length > 64)
        {
            clientRequestId = clientRequestId.Substring(0, 64);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (clientRequestId != null)
            {
                var existingHist = await _db.WarehouseStoreConditionHistory.AsNoTracking()
                    .FirstOrDefaultAsync(h => h.ClientRequestId == clientRequestId);
                if (existingHist != null)
                {
                    var existingItem = await _db.WarehouseStoreItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == existingHist.StoreItemId);
                    await tx.RollbackAsync();
                    return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(
                        existingItem != null ? MapItemDto(existingItem) : new WarehouseStoreItemDto { Id = id },
                        "تم تحديث الحالة مسبقاً."));
                }
            }

            var item = await _db.WarehouseStoreItems.FirstOrDefaultAsync(i => i.Id == id);
            if (item == null)
            {
                await tx.RollbackAsync();
                return NotFound(ApiResponse.Fail("الصنف المطلوب غير موجود."));
            }

            var prevCond = string.IsNullOrWhiteSpace(item.ConditionStatus) ? ConditionWorking : item.ConditionStatus.Trim().ToUpperInvariant();
            if (!IsWorkingCondition(newCond) && item.BorrowedQuantity > 0m)
            {
                await tx.RollbackAsync();
                return BadRequest(ApiResponse.Fail($"لا يمكن تحويل \"{item.ItemName}\" إلى {ConditionToArabic(newCond)} بينما توجد كمية مستعارة ({item.BorrowedQuantity} {item.Unit}). يرجى تسجيل الإرجاع أولاً."));
            }

            var nowUtc = DateTime.UtcNow;
            var details = string.IsNullOrWhiteSpace(dto.ConditionDetails) ? null : dto.ConditionDetails.Trim();
            var notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();

            item.ConditionStatus = newCond;
            item.ConditionDetails = details;
            item.ConditionUpdatedAt = nowUtc;
            item.ConditionUpdatedBy = actorName;
            item.UpdatedAt = nowUtc;
            item.UpdatedBy = actorName;

            _db.WarehouseStoreConditionHistory.Add(new WarehouseStoreConditionHistoryRecord
            {
                StoreItemId = item.Id,
                StoreType = item.StoreType,
                ItemNameSnapshot = item.ItemName,
                PreviousCondition = prevCond,
                NewCondition = newCond,
                ConditionDetails = details,
                Notes = notes,
                ClientRequestId = clientRequestId,
                ChangedBy = actorName,
                ChangedByUserId = actorUserId,
                ChangedAt = nowUtc
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(
                MapItemDto(item),
                $"تم تحديث حالة \"{item.ItemName}\" من ({ConditionToArabic(prevCond)}) إلى ({ConditionToArabic(newCond)}) بنجاح."));
        }
        catch (DbUpdateException) when (clientRequestId != null)
        {
            await tx.RollbackAsync();
            var existingItem = await _db.WarehouseStoreItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
            if (existingItem != null)
            {
                return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(MapItemDto(existingItem), "تم تحديث الحالة مسبقاً."));
            }
            throw;
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Error updating condition for WarehouseStoreItem #{ItemId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse.Fail("حدث خطأ أثناء تحديث الحالة."));
        }
    }

    [HttpGet("{storeType}/condition-history")]
    [ProducesResponseType(typeof(ApiResponse<List<WarehouseStoreConditionHistoryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStoreConditionHistory(
        string storeType,
        [FromQuery] int? itemId = null,
        [FromQuery] string? search = null)
    {
        var normalizedStore = NormalizeStoreType(storeType);
        if (normalizedStore == null)
        {
            return BadRequest(ApiResponse.Fail("نوع المخزن غير صالح."));
        }

        var query = _db.WarehouseStoreConditionHistory
            .AsNoTracking()
            .Where(h => h.StoreType == normalizedStore)
            .AsQueryable();

        if (itemId.HasValue && itemId.Value > 0)
        {
            query = query.Where(h => h.StoreItemId == itemId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(h =>
                h.ItemNameSnapshot.ToLower().Contains(s) ||
                h.ChangedBy.ToLower().Contains(s) ||
                (h.ConditionDetails != null && h.ConditionDetails.ToLower().Contains(s)) ||
                (h.Notes != null && h.Notes.ToLower().Contains(s)));
        }

        var rows = await query
            .OrderByDescending(h => h.ChangedAt)
            .ThenByDescending(h => h.Id)
            .Take(500)
            .ToListAsync();

        var dtos = rows.Select(h => new WarehouseStoreConditionHistoryDto
        {
            Id = h.Id,
            StoreItemId = h.StoreItemId,
            StoreType = h.StoreType,
            ItemName = h.ItemNameSnapshot,
            PreviousCondition = h.PreviousCondition,
            PreviousConditionAr = ConditionToArabic(h.PreviousCondition),
            NewCondition = h.NewCondition,
            NewConditionAr = ConditionToArabic(h.NewCondition),
            ConditionDetails = h.ConditionDetails,
            Notes = h.Notes,
            ChangedBy = h.ChangedBy,
            ChangedAt = h.ChangedAt
        }).ToList();

        return Ok(ApiResponse<List<WarehouseStoreConditionHistoryDto>>.Ok(dtos));
    }

    [HttpPost("items/{id:int}/issue")]
    [ProducesResponseType(typeof(ApiResponse<WarehouseStoreItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> IssueStoreItem(int id, [FromBody] IssueWarehouseStoreItemDto dto)
    {
        var deny = EnsureWarehouseManagerWriteAccess(out var actorUserId, out var actorName);
        if (deny != null) return deny;

        if (dto == null)
        {
            return BadRequest(ApiResponse.Fail("بيانات الطلب مطلوبة."));
        }

        var hasStoreEmpId = dto.StoreEmployeeId.HasValue && dto.StoreEmployeeId.Value > 0;
        var hasEmpId = dto.EmployeeUserId.HasValue && dto.EmployeeUserId.Value != Guid.Empty;
        var manualEmpName = string.IsNullOrWhiteSpace(dto.EmployeeName) ? null : dto.EmployeeName.Trim();
        if (!hasStoreEmpId && !hasEmpId && manualEmpName == null)
        {
            return BadRequest(ApiResponse.Fail("يرجى اختيار الموظف أو إدخال اسمه."));
        }
        if (dto.Quantity <= 0m)
        {
            return BadRequest(ApiResponse.Fail("الكمية يجب أن تكون أكبر من صفر."));
        }

        var issueType = NormalizeIssueType(dto.IssueType);
        if (issueType == null)
        {
            return BadRequest(ApiResponse.Fail("نوع الحركة غير صالح. اختر استعارة مؤقتة أو استخدام / صرف نهائي."));
        }

        var qty = decimal.Round(dto.Quantity, 2, MidpointRounding.AwayFromZero);
        var clientRequestId = string.IsNullOrWhiteSpace(dto.ClientRequestId) ? null : dto.ClientRequestId.Trim();
        if (clientRequestId != null && clientRequestId.Length > 64)
        {
            clientRequestId = clientRequestId.Substring(0, 64);
        }

        int? resolvedStoreEmpId = null;
        Guid resolvedEmpId = Guid.Empty;
        string resolvedEmpName = manualEmpName ?? string.Empty;
        string? resolvedEmpUsername = null;
        string? resolvedEmpDept = null;

        if (hasStoreEmpId)
        {
            var storeEmp = await _db.WarehouseStoreEmployees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == dto.StoreEmployeeId!.Value && e.IsActive);
            if (storeEmp == null)
            {
                return BadRequest(ApiResponse.Fail("الموظف المحدد غير موجود أو غير نشط في دليل المعدات."));
            }

            resolvedStoreEmpId = storeEmp.Id;
            resolvedEmpName = storeEmp.FullName;
            resolvedEmpDept = storeEmp.Department;

            if (storeEmp.LinkedUserId.HasValue)
            {
                resolvedEmpId = storeEmp.LinkedUserId.Value;
                var linkedUser = await _db.Users.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Id == storeEmp.LinkedUserId.Value);
                if (linkedUser != null)
                {
                    resolvedEmpUsername = linkedUser.Username;
                    if (string.IsNullOrWhiteSpace(resolvedEmpDept))
                    {
                        resolvedEmpDept = string.IsNullOrWhiteSpace(linkedUser.Department)
                            ? AppRoles.GetDefaultDepartmentForRole(linkedUser.Role)
                            : linkedUser.Department;
                    }
                }
            }
        }
        else if (hasEmpId)
        {
            var employee = await _db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == dto.EmployeeUserId!.Value && u.IsActive && !u.IsSuspended);
            if (employee == null)
            {
                return BadRequest(ApiResponse.Fail("الموظف المحدد غير موجود أو غير نشط."));
            }
            resolvedEmpId = employee.Id;
            resolvedEmpName = employee.FullName;
            resolvedEmpUsername = employee.Username;
            resolvedEmpDept = string.IsNullOrWhiteSpace(employee.Department)
                ? AppRoles.GetDefaultDepartmentForRole(employee.Role)
                : employee.Department;

            var linkedDir = await _db.WarehouseStoreEmployees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.LinkedUserId == employee.Id && e.IsActive);
            if (linkedDir != null)
            {
                resolvedStoreEmpId = linkedDir.Id;
                resolvedEmpName = linkedDir.FullName;
            }
        }
        else if (manualEmpName != null)
        {
            var normManual = DbInitializer.NormalizeStoreEmployeeName(manualEmpName);
            var existingDir = await _db.WarehouseStoreEmployees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.NormalizedFullName == normManual && e.IsActive);
            if (existingDir != null)
            {
                resolvedStoreEmpId = existingDir.Id;
                resolvedEmpName = existingDir.FullName;
                resolvedEmpDept = existingDir.Department;
                if (existingDir.LinkedUserId.HasValue)
                {
                    resolvedEmpId = existingDir.LinkedUserId.Value;
                }
            }
        }

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (clientRequestId != null)
            {
                var existingIssue = await _db.WarehouseStoreIssueRecords
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.ClientRequestId == clientRequestId);
                if (existingIssue != null)
                {
                    var existingItem = await _db.WarehouseStoreItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == existingIssue.StoreItemId);
                    await tx.RollbackAsync();
                    return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(
                        existingItem != null ? MapItemDto(existingItem) : new WarehouseStoreItemDto { Id = id },
                        "تم تسجيل العملية مسبقاً."));
                }
            }

            var item = await _db.WarehouseStoreItems.FirstOrDefaultAsync(i => i.Id == id);
            if (item == null)
            {
                await tx.RollbackAsync();
                return NotFound(ApiResponse.Fail("الصنف المطلوب غير موجود."));
            }

            if (!IsWorkingCondition(item.ConditionStatus))
            {
                await tx.RollbackAsync();
                return BadRequest(ApiResponse.Fail($"لا يمكن استعارة أو صرف \"{item.ItemName}\" لأن حالته الحالية ({ConditionToArabic(item.ConditionStatus)}). يرجى تحديث حالته إلى (سليم) بعد الإصلاح أولاً."));
            }

            var available = item.TotalQuantity - item.BorrowedQuantity - item.IssuedQuantity;
            if (qty > available)
            {
                await tx.RollbackAsync();
                return BadRequest(ApiResponse.Fail($"الكمية المطلوبة ({qty}) أكبر من الرصيد المتاح حالياً ({available} {item.Unit})."));
            }

            var issuedAt = dto.IssuedAt ?? DateTime.Now;
            var isBorrow = issueType == IssueTypeBorrow;
            var issueRecord = new WarehouseStoreIssueRecord
            {
                StoreItemId = item.Id,
                StoreType = item.StoreType,
                IssueType = issueType,
                ItemNameSnapshot = item.ItemName,
                UnitSnapshot = item.Unit,
                EmployeeUserId = resolvedEmpId,
                StoreEmployeeId = resolvedStoreEmpId,
                EmployeeName = resolvedEmpName,
                EmployeeUsername = resolvedEmpUsername,
                EmployeeDepartment = resolvedEmpDept,
                QuantityIssued = qty,
                ReturnedQuantity = 0m,
                IssuedAt = issuedAt,
                ExpectedReturnDate = (isBorrow && dto.ExpectedReturnDate.HasValue) ? dto.ExpectedReturnDate.Value.Date : null,
                ActualReturnAt = null,
                ReturnNotes = null,
                Status = isBorrow ? "BORROWED" : "PERMANENTLY_ISSUED",
                Purpose = string.IsNullOrWhiteSpace(dto.Purpose) ? string.Empty : dto.Purpose.Trim(),
                Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
                ClientRequestId = clientRequestId,
                IssuedBy = actorName,
                IssuedByUserId = actorUserId,
                CreatedAt = DateTime.UtcNow
            };

            if (isBorrow)
            {
                item.BorrowedQuantity = decimal.Round(item.BorrowedQuantity + qty, 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                item.IssuedQuantity = decimal.Round(item.IssuedQuantity + qty, 2, MidpointRounding.AwayFromZero);
            }
            item.UpdatedAt = DateTime.UtcNow;
            item.UpdatedBy = actorName;

            _db.WarehouseStoreIssueRecords.Add(issueRecord);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            var msg = isBorrow
                ? $"تم تسجيل استعارة {qty} {item.Unit} من \"{item.ItemName}\" للموظف {resolvedEmpName} بنجاح."
                : $"تم الصرف النهائي لكمية {qty} {item.Unit} من \"{item.ItemName}\" للموظف {resolvedEmpName} بنجاح.";

            return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(MapItemDto(item), msg));
        }
        catch (DbUpdateException) when (clientRequestId != null)
        {
            await tx.RollbackAsync();
            var existingItem = await _db.WarehouseStoreItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
            if (existingItem != null)
            {
                return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(MapItemDto(existingItem), "تم تسجيل العملية مسبقاً."));
            }
            throw;
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Error issuing/borrowing WarehouseStoreItem #{ItemId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse.Fail("حدث خطأ أثناء تنفيذ العملية."));
        }
    }

    [HttpPost("issues/{issueId:int}/return")]
    [ProducesResponseType(typeof(ApiResponse<WarehouseStoreIssueDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ReturnBorrowedItem(int issueId, [FromBody] ReturnWarehouseStoreItemDto dto)
    {
        var deny = EnsureWarehouseManagerWriteAccess(out var actorUserId, out var actorName);
        if (deny != null) return deny;

        if (dto == null || dto.ReturnedQuantity <= 0m)
        {
            return BadRequest(ApiResponse.Fail("الكمية المرتجعة يجب أن تكون أكبر من صفر."));
        }

        var returnQty = decimal.Round(dto.ReturnedQuantity, 2, MidpointRounding.AwayFromZero);
        var clientRequestId = string.IsNullOrWhiteSpace(dto.ClientRequestId) ? null : dto.ClientRequestId.Trim();
        if (clientRequestId != null && clientRequestId.Length > 64)
        {
            clientRequestId = clientRequestId.Substring(0, 64);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (clientRequestId != null)
            {
                var existingRet = await _db.WarehouseStoreReturnRecords
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.ClientRequestId == clientRequestId);
                if (existingRet != null)
                {
                    var rec = await _db.WarehouseStoreIssueRecords.AsNoTracking().FirstOrDefaultAsync(r => r.Id == existingRet.IssueRecordId);
                    await tx.RollbackAsync();
                    return Ok(ApiResponse<WarehouseStoreIssueDto>.Ok(
                        rec != null ? MapIssueDto(rec, DateTime.Now.Date) : new WarehouseStoreIssueDto { Id = issueId },
                        "تم تسجيل الإرجاع مسبقاً."));
                }
            }

            var issueRecord = await _db.WarehouseStoreIssueRecords.FirstOrDefaultAsync(r => r.Id == issueId);
            if (issueRecord == null)
            {
                await tx.RollbackAsync();
                return NotFound(ApiResponse.Fail("سجل الاستعارة المطلوب غير موجود."));
            }

            if (!string.Equals(issueRecord.IssueType, IssueTypeBorrow, StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync();
                return BadRequest(ApiResponse.Fail("هذا السجل صرف نهائي دائم ولا يقبل الإرجاع."));
            }

            var remaining = issueRecord.QuantityIssued - issueRecord.ReturnedQuantity;
            if (remaining <= 0m)
            {
                await tx.RollbackAsync();
                return BadRequest(ApiResponse.Fail("تم إرجاع كامل الكمية المستعارة مسبقاً."));
            }

            if (returnQty > remaining)
            {
                await tx.RollbackAsync();
                return BadRequest(ApiResponse.Fail($"الكمية المرتجعة ({returnQty}) أكبر من المتبقي لدى الموظف ({remaining} {issueRecord.UnitSnapshot})."));
            }

            var item = await _db.WarehouseStoreItems.FirstOrDefaultAsync(i => i.Id == issueRecord.StoreItemId);
            if (item == null)
            {
                await tx.RollbackAsync();
                return NotFound(ApiResponse.Fail("الصنف المرتبط بالسجل غير موجود."));
            }

            var returnedAt = dto.ReturnedAt ?? DateTime.Now;
            var newReturnedTotal = decimal.Round(issueRecord.ReturnedQuantity + returnQty, 2, MidpointRounding.AwayFromZero);
            var cleanNotes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();

            issueRecord.ReturnedQuantity = newReturnedTotal;
            issueRecord.ActualReturnAt = returnedAt;
            if (cleanNotes != null)
            {
                issueRecord.ReturnNotes = string.IsNullOrWhiteSpace(issueRecord.ReturnNotes)
                    ? cleanNotes
                    : $"{issueRecord.ReturnNotes} | {cleanNotes}";
            }
            issueRecord.Status = (issueRecord.QuantityIssued - newReturnedTotal) <= 0m
                ? "RETURNED"
                : "PARTIALLY_RETURNED";

            item.BorrowedQuantity = Math.Max(0m, decimal.Round(item.BorrowedQuantity - returnQty, 2, MidpointRounding.AwayFromZero));
            item.UpdatedAt = DateTime.UtcNow;
            item.UpdatedBy = actorName;

            var retRecord = new WarehouseStoreReturnRecord
            {
                IssueRecordId = issueRecord.Id,
                StoreItemId = item.Id,
                StoreType = item.StoreType,
                ReturnedQuantity = returnQty,
                ReturnedAt = returnedAt,
                Notes = cleanNotes,
                ClientRequestId = clientRequestId,
                RecordedBy = actorName,
                RecordedByUserId = actorUserId,
                CreatedAt = DateTime.UtcNow
            };

            _db.WarehouseStoreReturnRecords.Add(retRecord);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return Ok(ApiResponse<WarehouseStoreIssueDto>.Ok(
                MapIssueDto(issueRecord, DateTime.Now.Date),
                issueRecord.Status == "RETURNED"
                    ? $"تم إرجاع كامل الكمية ({returnQty} {issueRecord.UnitSnapshot}) وإعادتها للمتاح."
                    : $"تم تسجيل إرجاع جزئي ({returnQty} {issueRecord.UnitSnapshot}) وتبقى {issueRecord.QuantityIssued - newReturnedTotal} {issueRecord.UnitSnapshot} مستعارة."));
        }
        catch (DbUpdateException) when (clientRequestId != null)
        {
            await tx.RollbackAsync();
            var rec = await _db.WarehouseStoreIssueRecords.AsNoTracking().FirstOrDefaultAsync(r => r.Id == issueId);
            if (rec != null)
            {
                return Ok(ApiResponse<WarehouseStoreIssueDto>.Ok(MapIssueDto(rec, DateTime.Now.Date), "تم تسجيل الإرجاع مسبقاً."));
            }
            throw;
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Error returning borrowed WarehouseStoreIssueRecord #{IssueId}", issueId);
            return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse.Fail("حدث خطأ أثناء تسجيل إرجاع المعدة."));
        }
    }

    [HttpPost("items/{id:int}/adjust")]
    [ProducesResponseType(typeof(ApiResponse<WarehouseStoreItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AdjustStoreItem(int id, [FromBody] AdjustWarehouseStoreItemDto dto)
    {
        var deny = EnsureWarehouseManagerWriteAccess(out var actorUserId, out var actorName);
        if (deny != null) return deny;

        if (dto == null || dto.Quantity <= 0m)
        {
            return BadRequest(ApiResponse.Fail("الكمية يجب أن تكون أكبر من صفر."));
        }

        var adjType = NormalizeAdjustmentType(dto.AdjustmentType);
        if (adjType == null)
        {
            return BadRequest(ApiResponse.Fail("نوع التسوية غير صالح."));
        }

        if (string.IsNullOrWhiteSpace(dto.Reason))
        {
            return BadRequest(ApiResponse.Fail("سبب التسوية / التعديل مطلوب."));
        }

        var qty = decimal.Round(dto.Quantity, 2, MidpointRounding.AwayFromZero);
        var clientRequestId = string.IsNullOrWhiteSpace(dto.ClientRequestId) ? null : dto.ClientRequestId.Trim();
        if (clientRequestId != null && clientRequestId.Length > 64)
        {
            clientRequestId = clientRequestId.Substring(0, 64);
        }

        string responsibleName = string.IsNullOrWhiteSpace(dto.ResponsibleEmployeeName) ? actorName : dto.ResponsibleEmployeeName.Trim();
        Guid? responsibleUid = dto.ResponsibleEmployeeUserId;
        if (dto.ResponsibleEmployeeUserId.HasValue && dto.ResponsibleEmployeeUserId.Value != Guid.Empty)
        {
            var respEmp = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == dto.ResponsibleEmployeeUserId.Value);
            if (respEmp != null)
            {
                responsibleName = respEmp.FullName;
                responsibleUid = respEmp.Id;
            }
        }

        if (string.IsNullOrWhiteSpace(responsibleName))
        {
            return BadRequest(ApiResponse.Fail("اسم الموظف المسؤول عن التسوية مطلوب."));
        }

        decimal delta = adjType switch
        {
            "ADDITIONAL_STOCK" => qty,
            "DAMAGED" => -qty,
            "LOST" => -qty,
            "PHYSICAL_CORRECTION" => string.Equals(dto.CorrectionDirection, "DECREASE", StringComparison.OrdinalIgnoreCase) ? -qty : qty,
            _ => 0m
        };

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (clientRequestId != null)
            {
                var existingAdj = await _db.WarehouseStoreAdjustmentRecords
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.ClientRequestId == clientRequestId);
                if (existingAdj != null)
                {
                    var existingItem = await _db.WarehouseStoreItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == existingAdj.StoreItemId);
                    await tx.RollbackAsync();
                    return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(
                        existingItem != null ? MapItemDto(existingItem) : new WarehouseStoreItemDto { Id = id },
                        "تم تسجيل التسوية مسبقاً."));
                }
            }

            var item = await _db.WarehouseStoreItems.FirstOrDefaultAsync(i => i.Id == id);
            if (item == null)
            {
                await tx.RollbackAsync();
                return NotFound(ApiResponse.Fail("الصنف المطلوب غير موجود."));
            }

            var prevTotal = item.TotalQuantity;
            var newTotal = decimal.Round(prevTotal + delta, 2, MidpointRounding.AwayFromZero);

            if (newTotal < 0m)
            {
                await tx.RollbackAsync();
                return BadRequest(ApiResponse.Fail($"لا يمكن أن يصبح إجمالي الكمية سالباً (الرصيد الإجمالي الحالي: {prevTotal} {item.Unit})."));
            }

            var committedStock = item.IssuedQuantity + item.BorrowedQuantity;
            if (newTotal < committedStock)
            {
                await tx.RollbackAsync();
                return BadRequest(ApiResponse.Fail($"لا يمكن تخفيض إجمالي الرصيد ({newTotal}) إلى أقل من مجموع المستعار والمصروف نهائياً ({committedStock} {item.Unit})."));
            }

            item.TotalQuantity = newTotal;
            item.UpdatedAt = DateTime.UtcNow;
            item.UpdatedBy = actorName;

            var record = new WarehouseStoreAdjustmentRecord
            {
                StoreItemId = item.Id,
                StoreType = item.StoreType,
                ItemNameSnapshot = item.ItemName,
                UnitSnapshot = item.Unit,
                AdjustmentType = adjType,
                Quantity = qty,
                QuantityDelta = delta,
                PreviousTotalQuantity = prevTotal,
                NewTotalQuantity = newTotal,
                AdjustmentAt = dto.AdjustmentAt ?? DateTime.Now,
                Reason = dto.Reason.Trim(),
                ResponsibleEmployeeUserId = responsibleUid,
                ResponsibleEmployeeName = responsibleName,
                ClientRequestId = clientRequestId,
                RecordedBy = actorName,
                RecordedByUserId = actorUserId,
                CreatedAt = DateTime.UtcNow
            };

            _db.WarehouseStoreAdjustmentRecords.Add(record);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(
                MapItemDto(item),
                $"تم تسجيل التسوية ({AdjustmentTypeArabic(adjType)}) لصنف \"{item.ItemName}\" بنجاح."));
        }
        catch (DbUpdateException) when (clientRequestId != null)
        {
            await tx.RollbackAsync();
            var existingItem = await _db.WarehouseStoreItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
            if (existingItem != null)
            {
                return Ok(ApiResponse<WarehouseStoreItemDto>.Ok(MapItemDto(existingItem), "تم تسجيل التسوية مسبقاً."));
            }
            throw;
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Error adjusting WarehouseStoreItem #{ItemId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse.Fail("حدث خطأ أثناء تسجيل التسوية."));
        }
    }

    [HttpGet("{storeType}/issues")]
    [ProducesResponseType(typeof(ApiResponse<List<WarehouseStoreIssueDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStoreIssueHistory(
        string storeType,
        [FromQuery] int? itemId = null,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] int? storeEmployeeId = null,
        [FromQuery] string? issueType = null,
        [FromQuery] string? status = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? search = null)
    {
        var normalizedStore = NormalizeStoreType(storeType);
        if (normalizedStore == null)
        {
            return BadRequest(ApiResponse.Fail("نوع المخزن غير صالح."));
        }

        var query = _db.WarehouseStoreIssueRecords
            .AsNoTracking()
            .Where(r => r.StoreType == normalizedStore)
            .AsQueryable();

        if (itemId.HasValue && itemId.Value > 0)
        {
            query = query.Where(r => r.StoreItemId == itemId.Value);
        }

        if (storeEmployeeId.HasValue && storeEmployeeId.Value > 0)
        {
            var linkedUid = await _db.WarehouseStoreEmployees.AsNoTracking()
                .Where(e => e.Id == storeEmployeeId.Value)
                .Select(e => e.LinkedUserId)
                .FirstOrDefaultAsync();
            if (linkedUid.HasValue && linkedUid.Value != Guid.Empty)
            {
                query = query.Where(r => r.StoreEmployeeId == storeEmployeeId.Value ||
                                         (r.StoreEmployeeId == null && r.EmployeeUserId == linkedUid.Value));
            }
            else
            {
                query = query.Where(r => r.StoreEmployeeId == storeEmployeeId.Value);
            }
        }
        else if (employeeId.HasValue && employeeId.Value != Guid.Empty)
        {
            query = query.Where(r => r.EmployeeUserId == employeeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(issueType) && !issueType.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normIssueType = NormalizeIssueType(issueType);
            if (normIssueType != null)
            {
                query = query.Where(r => r.IssueType == normIssueType);
            }
        }

        if (fromDate.HasValue)
        {
            var f = fromDate.Value.Date;
            query = query.Where(r => r.IssuedAt >= f);
        }

        if (toDate.HasValue)
        {
            var t = toDate.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(r => r.IssuedAt <= t);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(r =>
                r.ItemNameSnapshot.ToLower().Contains(s) ||
                r.EmployeeName.ToLower().Contains(s) ||
                r.Purpose.ToLower().Contains(s) ||
                (r.Notes != null && r.Notes.ToLower().Contains(s)) ||
                (r.ReturnNotes != null && r.ReturnNotes.ToLower().Contains(s)));
        }

        var rows = await query
            .OrderByDescending(r => r.IssuedAt)
            .ThenByDescending(r => r.Id)
            .Take(500)
            .ToListAsync();

        var today = DateTime.Now.Date;
        var mapped = rows.Select(r => MapIssueDto(r, today)).ToList();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var stNorm = status.Trim().ToUpperInvariant();
            mapped = mapped.Where(x => x.Status == stNorm).ToList();
        }

        return Ok(ApiResponse<List<WarehouseStoreIssueDto>>.Ok(mapped));
    }

    [HttpGet("{storeType}/employee-borrows")]
    [ProducesResponseType(typeof(ApiResponse<List<EmployeeBorrowedStoreItemDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEmployeeBorrowings(
        string storeType,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] int? storeEmployeeId = null,
        [FromQuery] string? search = null)
    {
        var normalizedStore = NormalizeStoreType(storeType);
        if (normalizedStore == null)
        {
            return BadRequest(ApiResponse.Fail("نوع المخزن غير صالح."));
        }

        var query = _db.WarehouseStoreIssueRecords
            .AsNoTracking()
            .Where(r => r.StoreType == normalizedStore &&
                        r.IssueType == IssueTypeBorrow &&
                        r.QuantityIssued > r.ReturnedQuantity)
            .AsQueryable();

        if (storeEmployeeId.HasValue && storeEmployeeId.Value > 0)
        {
            var linkedUid = await _db.WarehouseStoreEmployees.AsNoTracking()
                .Where(e => e.Id == storeEmployeeId.Value)
                .Select(e => e.LinkedUserId)
                .FirstOrDefaultAsync();
            if (linkedUid.HasValue && linkedUid.Value != Guid.Empty)
            {
                query = query.Where(r => r.StoreEmployeeId == storeEmployeeId.Value ||
                                         (r.StoreEmployeeId == null && r.EmployeeUserId == linkedUid.Value));
            }
            else
            {
                query = query.Where(r => r.StoreEmployeeId == storeEmployeeId.Value);
            }
        }
        else if (employeeId.HasValue && employeeId.Value != Guid.Empty)
        {
            query = query.Where(r => r.EmployeeUserId == employeeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(r =>
                r.EmployeeName.ToLower().Contains(s) ||
                r.ItemNameSnapshot.ToLower().Contains(s) ||
                r.Purpose.ToLower().Contains(s));
        }

        var activeBorrows = await query
            .OrderBy(r => r.EmployeeName)
            .ThenByDescending(r => r.IssuedAt)
            .ToListAsync();

        var today = DateTime.Now.Date;
        var dtos = activeBorrows.Select(r =>
        {
            var effStatus = ComputeEffectiveStatus(r, today, out var remaining, out var isOverdue);
            return new EmployeeBorrowedStoreItemDto
            {
                IssueRecordId = r.Id,
                StoreItemId = r.StoreItemId,
                StoreType = r.StoreType,
                EmployeeUserId = r.EmployeeUserId,
                StoreEmployeeId = r.StoreEmployeeId,
                EmployeeName = r.EmployeeName,
                EmployeeDepartment = r.EmployeeDepartment,
                ItemName = r.ItemNameSnapshot,
                Unit = r.UnitSnapshot,
                OriginalBorrowedQuantity = r.QuantityIssued,
                ReturnedQuantity = r.ReturnedQuantity,
                RemainingBorrowedQuantity = remaining,
                IssuedAt = r.IssuedAt,
                ExpectedReturnDate = r.ExpectedReturnDate,
                Status = effStatus,
                StatusAr = StatusToArabic(effStatus),
                IsOverdue = isOverdue,
                Purpose = r.Purpose
            };
        }).ToList();

        return Ok(ApiResponse<List<EmployeeBorrowedStoreItemDto>>.Ok(dtos));
    }

    [HttpGet("{storeType}/adjustments")]
    [ProducesResponseType(typeof(ApiResponse<List<WarehouseStoreAdjustmentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStoreAdjustmentHistory(
        string storeType,
        [FromQuery] int? itemId = null,
        [FromQuery] string? type = null,
        [FromQuery] string? search = null)
    {
        var normalizedStore = NormalizeStoreType(storeType);
        if (normalizedStore == null)
        {
            return BadRequest(ApiResponse.Fail("نوع المخزن غير صالح."));
        }

        var query = _db.WarehouseStoreAdjustmentRecords
            .AsNoTracking()
            .Where(a => a.StoreType == normalizedStore)
            .AsQueryable();

        if (itemId.HasValue && itemId.Value > 0)
        {
            query = query.Where(a => a.StoreItemId == itemId.Value);
        }

        if (!string.IsNullOrWhiteSpace(type) && !type.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normType = NormalizeAdjustmentType(type);
            if (normType != null)
            {
                query = query.Where(a => a.AdjustmentType == normType);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(a =>
                a.ItemNameSnapshot.ToLower().Contains(s) ||
                a.Reason.ToLower().Contains(s) ||
                a.ResponsibleEmployeeName.ToLower().Contains(s));
        }

        var rows = await query
            .OrderByDescending(a => a.AdjustmentAt)
            .ThenByDescending(a => a.Id)
            .Take(500)
            .ToListAsync();

        var dtos = rows.Select(a => new WarehouseStoreAdjustmentDto
        {
            Id = a.Id,
            StoreItemId = a.StoreItemId,
            StoreType = a.StoreType,
            ItemName = a.ItemNameSnapshot,
            Unit = a.UnitSnapshot,
            AdjustmentType = a.AdjustmentType,
            AdjustmentTypeAr = AdjustmentTypeArabic(a.AdjustmentType),
            Quantity = a.Quantity,
            QuantityDelta = a.QuantityDelta,
            PreviousTotalQuantity = a.PreviousTotalQuantity,
            NewTotalQuantity = a.NewTotalQuantity,
            AdjustmentAt = a.AdjustmentAt,
            Reason = a.Reason,
            ResponsibleEmployeeUserId = a.ResponsibleEmployeeUserId,
            ResponsibleEmployeeName = a.ResponsibleEmployeeName,
            RecordedBy = a.RecordedBy,
            CreatedAt = a.CreatedAt
        }).ToList();

        return Ok(ApiResponse<List<WarehouseStoreAdjustmentDto>>.Ok(dtos));
    }
}
