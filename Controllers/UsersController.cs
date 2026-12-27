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
/// IT Administrator Account Management Controller.
/// All endpoints are strictly enforced on the backend for the IT Administrator role only.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "IT")]
[Produces("application/json")]
public class UsersController : ControllerBase
{
    private readonly FaceStoneDbContext _context;
    private readonly IAuthService _authService;
    private readonly ILogger<UsersController> _logger;

    private static readonly List<RoleOptionDto> RoleCatalog = new()
    {
        new() { Value = AppRoles.CEO, LabelAr = "الرئيس التنفيذي (CEO)", LabelEn = "CEO", DefaultDepartment = "Management" },
        new() { Value = AppRoles.IT, LabelAr = "مسؤول تقنية المعلومات والحسابات (IT)", LabelEn = "IT Administrator", DefaultDepartment = "IT / Admin" },
        new() { Value = AppRoles.ManagementEmployee, LabelAr = "موظف إدارة عامة", LabelEn = "Management Employee", DefaultDepartment = "Management" },
        new() { Value = AppRoles.FactoryManager, LabelAr = "مدير عام المصنع", LabelEn = "Factory Manager", DefaultDepartment = "Management" },
        new() { Value = AppRoles.TransportationManager, LabelAr = "مدير النقل واللوجستيات", LabelEn = "Transportation & Logistics Manager", DefaultDepartment = "Transportation & Logistics" },
        new() { Value = AppRoles.StorageManager, LabelAr = "مدير المستودعات والمخازن", LabelEn = "Warehouse Manager", DefaultDepartment = "Warehouse" },
        new() { Value = AppRoles.QocEmployee, LabelAr = "موظف ضبط الجودة (QOC)", LabelEn = "QOC Employee", DefaultDepartment = "QOC" },
        new() { Value = AppRoles.LaboratoryManager, LabelAr = "مدير المعمل الفيزيائي والكيميائي", LabelEn = "Physical & Chemical Laboratory Manager", DefaultDepartment = "Laboratory" },
        new() { Value = AppRoles.PhysicalLabEmployee, LabelAr = "أخصائي المعمل الفيزيائي", LabelEn = "Physical Laboratory Employee", DefaultDepartment = "Laboratory" },
        new() { Value = AppRoles.ChemicalLabEmployee, LabelAr = "أخصائي المعمل الكيميائي", LabelEn = "Chemical Laboratory Employee", DefaultDepartment = "Laboratory" },
        new() { Value = AppRoles.ProductionManager, LabelAr = "مدير الإنتاج والتشغيل", LabelEn = "Production Manager", DefaultDepartment = "Production" },
        new() { Value = AppRoles.ProductionEmployee, LabelAr = "موظف خط الإنتاج", LabelEn = "Production Employee", DefaultDepartment = "Production" },
        new() { Value = AppRoles.FinanceDirector, LabelAr = "مدير الإدارة المالية", LabelEn = "Finance Director", DefaultDepartment = "Finance" },
        new() { Value = AppRoles.FinanceManager, LabelAr = "مدير الحسابات والموردين", LabelEn = "Finance Manager", DefaultDepartment = "Finance" },
        new() { Value = AppRoles.Accountant, LabelAr = "محاسب مالي", LabelEn = "Accountant", DefaultDepartment = "Finance" },
        new() { Value = AppRoles.AttendanceEmployee, LabelAr = "مسؤول الحضور والانصراف", LabelEn = "Attendance Employee", DefaultDepartment = "Attendance" },
        new() { Value = AppRoles.Coordinator, LabelAr = "منسق العمليات والمهام", LabelEn = "Coordinator", DefaultDepartment = "Coordination" },
        new() { Value = AppRoles.ControlMonitoring, LabelAr = "مراقب ومراجع العمليات", LabelEn = "Control & Monitoring", DefaultDepartment = "Control & Monitoring" },
        new() { Value = AppRoles.Employee, LabelAr = "موظف عام", LabelEn = "Employee", DefaultDepartment = "General" }
    };

    private static readonly List<string> DepartmentCatalog = new()
    {
        "Management",
        "IT / Admin",
        "Transportation & Logistics",
        "Warehouse",
        "QOC",
        "Laboratory",
        "Production",
        "Finance",
        "Attendance",
        "Coordination",
        "Control & Monitoring",
        "General"
    };

    public UsersController(
        FaceStoneDbContext context,
        IAuthService authService,
        ILogger<UsersController> logger)
    {
        _context = context;
        _authService = authService;
        _logger = logger;
    }

    private (Guid ActorId, string ActorUsername, string ActorName) GetActorInfo()
    {
        var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        Guid.TryParse(idStr, out var actorId);
        var username = User.FindFirst("username")?.Value ?? User.Identity?.Name ?? "it_admin";
        var fullName = User.FindFirst(ClaimTypes.Name)?.Value ?? username;
        return (actorId, username, fullName);
    }

    private async Task RecordAuditAsync(
        string action,
        UserAccount target,
        string details,
        CancellationToken ct = default)
    {
        var (actorId, actorUsername, actorName) = GetActorInfo();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        await _context.AccountAuditLogs.AddAsync(new AccountAuditLog
        {
            ActorUserId = actorId == Guid.Empty ? null : actorId,
            ActorUsername = actorUsername,
            ActorName = actorName,
            TargetUserId = target.Id,
            TargetUsername = target.Username,
            TargetName = target.FullName,
            Action = action,
            Details = details,
            IpAddress = ip,
            Timestamp = DateTime.UtcNow
        }, ct);
    }

    private async Task<bool> IsLastActiveItAdminAsync(Guid userId)
    {
        var target = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (target == null || !AppRoles.IsItAdministrator(target.Role))
        {
            return false;
        }

        var otherActiveItCount = await _context.Users
            .AsNoTracking()
            .CountAsync(u => u.Id != userId &&
                             u.Role.ToUpper() == AppRoles.IT &&
                             u.IsActive &&
                             !u.IsSuspended);

        return otherActiveItCount == 0;
    }

    private static string? ValidatePasswordPolicy(string password, string username, string fullName, string role)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            return "يجب أن تتكون كلمة المرور من 8 أحرف على الأقل.";
        if (password.Equals(username, StringComparison.OrdinalIgnoreCase) ||
            password.Equals(fullName, StringComparison.OrdinalIgnoreCase) ||
            password.Equals(role, StringComparison.OrdinalIgnoreCase))
            return "لا يجوز أن تكون كلمة المرور مطابقة لاسم المستخدم أو الاسم أو الصلاحية وحدها.";
        return null;
    }

    /// <summary>
    /// Returns role and department metadata catalogs for IT Account Management forms and filters.
    /// </summary>
    [HttpGet("metadata")]
    [ProducesResponseType(typeof(ApiResponse<ItAccountsMetadataDto>), StatusCodes.Status200OK)]
    public IActionResult GetMetadata()
    {
        return Ok(ApiResponse<ItAccountsMetadataDto>.Ok(new ItAccountsMetadataDto
        {
            Roles = RoleCatalog,
            Departments = DepartmentCatalog
        }));
    }

    /// <summary>
    /// Retrieve list of all employee accounts with optional filtering by role, department, status, or search term.
    /// Never returns passwords or password hashes.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<UserDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers(
        [FromQuery] string? role,
        [FromQuery] string? department,
        [FromQuery] string? status,
        [FromQuery] string? search)
    {
        var query = _context.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(role))
        {
            var r = role.Trim().ToLower();
            query = query.Where(u => u.Role.ToLower() == r);
        }

        if (!string.IsNullOrWhiteSpace(department))
        {
            var d = department.Trim().ToLower();
            query = query.Where(u => u.Department.ToLower() == d);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = status.Trim().ToLower();
            if (st == "active")
            {
                query = query.Where(u => u.IsActive && !u.IsSuspended);
            }
            else if (st == "suspended" || st == "banned")
            {
                query = query.Where(u => u.IsSuspended || u.Status.ToLower() == "suspended");
            }
            else if (st == "inactive")
            {
                query = query.Where(u => !u.IsActive && !u.IsSuspended);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(s) ||
                u.Username.ToLower().Contains(s) ||
                u.Email.ToLower().Contains(s) ||
                u.Department.ToLower().Contains(s) ||
                u.Role.ToLower().Contains(s) ||
                u.PhoneNumber.Contains(s));
        }

        var users = await query
            .OrderBy(u => u.FullName)
            .ToListAsync();

        var dtos = users.Select(u => _authService.MapToUserDto(u)).ToList();
        return Ok(ApiResponse<List<UserDto>>.Ok(dtos));
    }

    /// <summary>
    /// Retrieve single employee account details by ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserById(Guid id)
    {
        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("حساب الموظف غير موجود."));
        }

        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user)));
    }

    /// <summary>
    /// Create a new employee account (IT Administrator only).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserAccountDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.FullName) ||
            string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Email) ||
            string.IsNullOrWhiteSpace(dto.Password))
        {
            return BadRequest(ApiResponse.Fail("يرجى استكمال الاسم الكامل واسم المستخدم والبريد الإلكتروني وكلمة المرور."));
        }

        var username = dto.Username.Trim();
        var email = dto.Email.Trim();
        var fullName = dto.FullName.Trim();
        var role = string.IsNullOrWhiteSpace(dto.Role) ? AppRoles.Employee : dto.Role.Trim();
        var department = string.IsNullOrWhiteSpace(dto.Department)
            ? AppRoles.GetDefaultDepartmentForRole(role)
            : dto.Department.Trim();

        var pwdError = ValidatePasswordPolicy(dto.Password, username, fullName, role);
        if (pwdError != null)
        {
            return BadRequest(ApiResponse.Fail(pwdError));
        }

        var usernameExists = await _context.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower());
        if (usernameExists)
        {
            return BadRequest(ApiResponse.Fail("اسم المستخدم مستخدم بالفعل."));
        }

        var emailExists = await _context.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower());
        if (emailExists)
        {
            return BadRequest(ApiResponse.Fail("البريد الإلكتروني مسجل بالفعل."));
        }

        var (_, actorUsername, _) = GetActorInfo();
        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            FullName = fullName,
            Username = username,
            Email = email,
            CountryCode = string.IsNullOrWhiteSpace(dto.CountryCode) ? "+20" : dto.CountryCode.Trim(),
            PhoneNumber = (dto.PhoneNumber ?? string.Empty).Trim(),
            Role = role,
            Department = department,
            Status = "Active",
            IsActive = true,
            IsSuspended = false,
            MustChangePassword = dto.MustChangePassword,
            PasswordHash = _authService.HashPassword(dto.Password),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = actorUsername
        };

        await _context.Users.AddAsync(user);
        await RecordAuditAsync("CREATE_ACCOUNT", user, $"Created account with Role='{role}', Department='{department}', MustChangePassword={user.MustChangePassword}.");
        await _context.SaveChangesAsync();

        _logger.LogInformation("[IT ADMIN] Account '{Username}' ({Role}) created by {Actor}.", user.Username, user.Role, actorUsername);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user), "تم إنشاء حساب الموظف بنجاح."));
    }

    /// <summary>
    /// Update an employee's account details, role, and department (IT Administrator only).
    /// Prevents removing the IT Administrator role from the last active IT account.
    /// </summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUser(Guid id, [FromBody] UpdateUserAccountDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.FullName) ||
            string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Email))
        {
            return BadRequest(ApiResponse.Fail("الاسم الكامل واسم المستخدم والبريد الإلكتروني حقول مطلوبة."));
        }

        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("حساب الموظف غير موجود."));
        }

        var newUsername = dto.Username.Trim();
        var newEmail = dto.Email.Trim();
        var newRole = string.IsNullOrWhiteSpace(dto.Role) ? user.Role : dto.Role.Trim();
        var newDept = string.IsNullOrWhiteSpace(dto.Department)
            ? AppRoles.GetDefaultDepartmentForRole(newRole)
            : dto.Department.Trim();

        if (!AppRoles.IsItAdministrator(newRole) && await IsLastActiveItAdminAsync(id))
        {
            return BadRequest(ApiResponse.Fail("لا يمكن سحب صلاحية مسؤول تقنية المعلومات (IT) من آخر حساب IT نشط في النظام."));
        }

        var usernameConflict = await _context.Users.AnyAsync(u => u.Id != id && u.Username.ToLower() == newUsername.ToLower());
        if (usernameConflict)
        {
            return BadRequest(ApiResponse.Fail("اسم المستخدم مستخدم من قبل موظف آخر."));
        }

        var emailConflict = await _context.Users.AnyAsync(u => u.Id != id && u.Email.ToLower() == newEmail.ToLower());
        if (emailConflict)
        {
            return BadRequest(ApiResponse.Fail("البريد الإلكتروني مسجل لموظف آخر."));
        }

        var oldRole = user.Role;
        var oldDept = user.Department;
        var (_, actorUsername, _) = GetActorInfo();

        user.FullName = dto.FullName.Trim();
        user.Username = newUsername;
        user.Email = newEmail;
        user.CountryCode = string.IsNullOrWhiteSpace(dto.CountryCode) ? user.CountryCode : dto.CountryCode.Trim();
        user.PhoneNumber = (dto.PhoneNumber ?? string.Empty).Trim();
        user.Role = newRole;
        user.Department = newDept;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = actorUsername;

        await RecordAuditAsync("UPDATE_ACCOUNT", user, $"Updated account info. Role: '{oldRole}' -> '{newRole}', Department: '{oldDept}' -> '{newDept}'.");
        await _context.SaveChangesAsync();

        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user), "تم تحديث بيانات الحساب بنجاح."));
    }

    /// <summary>
    /// Assign or change a user's role and department (IT Administrator only).
    /// </summary>
    [HttpPut("{id:guid}/role")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignRole(Guid id, [FromBody] AssignRoleDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Role))
        {
            return BadRequest(ApiResponse.Fail("يرجى تحديد الصلاحية المطلوبة."));
        }

        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("المستخدم غير موجود."));
        }

        var newRole = dto.Role.Trim();
        if (!AppRoles.IsItAdministrator(newRole) && await IsLastActiveItAdminAsync(id))
        {
            return BadRequest(ApiResponse.Fail("لا يمكن سحب صلاحية مسؤول تقنية المعلومات (IT) من آخر حساب IT نشط."));
        }

        var oldRole = user.Role;
        var oldDept = user.Department;
        var (_, actorUsername, _) = GetActorInfo();

        user.Role = newRole;
        user.Department = string.IsNullOrWhiteSpace(dto.Department)
            ? AppRoles.GetDefaultDepartmentForRole(newRole)
            : dto.Department.Trim();
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = actorUsername;

        await RecordAuditAsync("ASSIGN_ROLE_DEPARTMENT", user, $"Role '{oldRole}' -> '{user.Role}', Department '{oldDept}' -> '{user.Department}'.");
        await _context.SaveChangesAsync();

        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user), "تم تحديث الصلاحية والقسم بنجاح."));
    }

    /// <summary>
    /// Securely reset or change an employee's password without exposing existing password (IT Administrator only).
    /// </summary>
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] AdminResetPasswordDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.NewPassword))
        {
            return BadRequest(ApiResponse.Fail("يرجى إدخال كلمة المرور الجديدة."));
        }

        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("حساب الموظف غير موجود."));
        }

        var pwdError = ValidatePasswordPolicy(dto.NewPassword, user.Username, user.FullName, user.Role);
        if (pwdError != null)
        {
            return BadRequest(ApiResponse.Fail(pwdError));
        }

        var (_, actorUsername, _) = GetActorInfo();
        user.PasswordHash = _authService.HashPassword(dto.NewPassword);
        user.MustChangePassword = dto.RequireChangeOnNextLogin;
        user.PasswordChangedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = actorUsername;

        await RecordAuditAsync("RESET_PASSWORD", user, $"IT Administrator reset password (RequireChangeOnNextLogin={user.MustChangePassword}).");
        await _context.SaveChangesAsync();

        _logger.LogInformation("[IT ADMIN] Password reset for '{Username}' by {Actor}.", user.Username, actorUsername);
        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user), "تم إعادة تعيين كلمة المرور بنجاح."));
    }

    /// <summary>
    /// Suspend/Ban an employee account immediately (IT Administrator only).
    /// </summary>
    [HttpPost("{id:guid}/suspend")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SuspendUser(Guid id, [FromBody] SuspendUserDto? dto)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("حساب الموظف غير موجود."));
        }

        var (actorId, actorUsername, _) = GetActorInfo();
        if (user.Id == actorId)
        {
            return BadRequest(ApiResponse.Fail("لا يمكنك حظر أو تعليق حسابك الشخصي أثناء تسجيل الدخول."));
        }

        if (await IsLastActiveItAdminAsync(id))
        {
            return BadRequest(ApiResponse.Fail("لا يمكن حظر أو تعليق آخر حساب مسؤول تقنية معلومات (IT) نشط في النظام."));
        }

        var reason = dto?.Reason?.Trim();
        user.IsSuspended = true;
        user.IsActive = false;
        user.Status = "Suspended";
        user.SuspensionReason = string.IsNullOrWhiteSpace(reason) ? null : reason;
        user.SuspendedAt = DateTime.UtcNow;
        user.SuspendedBy = actorUsername;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = actorUsername;

        await RecordAuditAsync("SUSPEND_ACCOUNT", user, $"Account suspended/banned. Reason: {reason ?? "Not specified"}.");
        await _context.SaveChangesAsync();

        _logger.LogWarning("[IT ADMIN] Account '{Username}' suspended by {Actor}.", user.Username, actorUsername);
        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user), "تم تعليق / حظر الحساب بنجاح."));
    }

    /// <summary>
    /// Reactivate a suspended or inactive employee account immediately (IT Administrator only).
    /// </summary>
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActivateUser(Guid id)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("حساب الموظف غير موجود."));
        }

        var (_, actorUsername, _) = GetActorInfo();
        user.IsSuspended = false;
        user.IsActive = true;
        user.Status = "Active";
        user.SuspensionReason = null;
        user.SuspendedAt = null;
        user.SuspendedBy = null;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = actorUsername;

        await RecordAuditAsync("REACTIVATE_ACCOUNT", user, "Account reactivated and suspension cleared.");
        await _context.SaveChangesAsync();

        _logger.LogInformation("[IT ADMIN] Account '{Username}' reactivated by {Actor}.", user.Username, actorUsername);
        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user), "تم تفعيل الحساب بنجاح."));
    }

    /// <summary>
    /// Delete an employee account while preserving operational/business history (IT Administrator only).
    /// Blocks deleting self or the last active IT Administrator account.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUser(Guid id)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("حساب الموظف غير موجود."));
        }

        var (actorId, actorUsername, _) = GetActorInfo();
        if (user.Id == actorId)
        {
            return BadRequest(ApiResponse.Fail("لا يمكنك حذف حسابك الشخصي أثناء تسجيل الدخول."));
        }

        if (await IsLastActiveItAdminAsync(id))
        {
            return BadRequest(ApiResponse.Fail("لا يمكن حذف آخر حساب مسؤول تقنية معلومات (IT) نشط في النظام."));
        }

        await RecordAuditAsync("DELETE_ACCOUNT", user, $"Deleted user account '{user.Username}' (Role='{user.Role}', Department='{user.Department}'). Historical operational records preserved.");
        _context.Users.Remove(user);
        await _context.SaveChangesAsync();

        _logger.LogWarning("[IT ADMIN] Account '{Username}' deleted by {Actor}.", user.Username, actorUsername);
        return Ok(ApiResponse.Ok("تم حذف حساب الموظف بنجاح مع الحفاظ على السجلات التشغيلية."));
    }

    /// <summary>
    /// Retrieve recent IT account-management and security audit logs (IT Administrator only).
    /// </summary>
    [HttpGet("audit-logs")]
    [ProducesResponseType(typeof(ApiResponse<List<AccountAuditLogDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuditLogs([FromQuery] int limit = 50, [FromQuery] string? action = null)
    {
        var take = Math.Clamp(limit, 1, 200);
        var query = _context.AccountAuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(action))
        {
            var act = action.Trim().ToUpper();
            query = query.Where(a => a.Action.ToUpper() == act);
        }

        var logs = await query
            .OrderByDescending(a => a.Timestamp)
            .ThenByDescending(a => a.Id)
            .Take(take)
            .Select(a => new AccountAuditLogDto
            {
                Id = a.Id,
                ActorUsername = a.ActorUsername,
                ActorName = a.ActorName,
                TargetUsername = a.TargetUsername,
                TargetName = a.TargetName,
                Action = a.Action,
                Details = a.Details,
                Timestamp = a.Timestamp
            })
            .ToListAsync();

        return Ok(ApiResponse<List<AccountAuditLogDto>>.Ok(logs));
    }
}
