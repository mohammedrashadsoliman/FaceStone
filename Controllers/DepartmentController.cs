using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class DepartmentController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<DepartmentController> _logger;

    public DepartmentController(IWebHostEnvironment env, ILogger<DepartmentController> logger)
    {
        _env = env;
        _logger = logger;
    }

    /// <summary>
    /// Retrieve available departments for the current user.
    /// Returns personalized access for authenticated employees or all active departments for guests.
    /// </summary>
    [HttpGet("/api/departments")]
    [HttpGet("/departments/data")]
    [HttpGet("/departments/list")]
    [HttpGet("list")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<DepartmentListResponseDto>), StatusCodes.Status200OK)]
    public IActionResult GetDepartments()
    {
        var isAuth = User.Identity?.IsAuthenticated == true;
        var role = isAuth ? (User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty) : "Guest";
        var hasFinance = !isAuth || AppRoles.HasFinanceAccess(role);
        var hasTransportation = !isAuth || AppRoles.HasTransportationAccess(role);
        var hasStorage = !isAuth || AppRoles.HasStorageAccess(role);
        var hasManagement = !isAuth || AppRoles.HasManagementAccess(role);
        var hasControlMonitoring = !isAuth || AppRoles.HasControlMonitoringAccess(role);
        var hasAttendance = !isAuth || AppRoles.HasAttendanceAccess(role);
        var hasLaboratory = !isAuth || AppRoles.HasLaboratoryAccess(role);
        var hasQoc = !isAuth || AppRoles.HasQocAccess(role);
        var hasProduction = !isAuth || AppRoles.HasProductionAccess(role);
        var hasCoordination = !isAuth || AppRoles.HasCoordinationAccess(role);
        var hasItAdmin = isAuth && AppRoles.IsItAdministrator(role);
        var hasPhysicalLab = !isAuth || AppRoles.HasPhysicalLabAccess(role);
        var hasChemicalLab = !isAuth || AppRoles.HasChemicalLabAccess(role);
        var labRedirectSection = AppRoles.GetDefaultLaboratorySection(role);
        var defaultLabRoute = labRedirectSection == "CHEMICAL" ? "/laboratory/chemical" : "/laboratory/physical";

        var departments = new List<DepartmentSummaryDto>();

        if (hasProduction)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "production",
                Name = "PRODUCTION",
                DisplayName = "Production Department (قسم الإنتاج)",
                Description = "Production requests, batch tracking, in-process testing, output classification, and rework management.",
                Icon = "production",
                IsAvailable = true,
                Route = "/production"
            });
        }

        if (hasQoc)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "qoc",
                Name = "QOC",
                DisplayName = "QOC Employee (موظف ضبط الجودة)",
                Description = "Incoming raw-material supplier selection, shipment registration, batch number generation, and mandatory quality tests.",
                Icon = "qoc",
                IsAvailable = true,
                Route = "/qoc"
            });
        }

        if (hasLaboratory)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "laboratory",
                Name = "LABORATORY",
                DisplayName = "Laboratory Department (قسم المعمل)",
                Description = "Final product testing, conformity certificates, and production orders using accepted warehouse batches.",
                Icon = "laboratory",
                IsAvailable = true,
                Route = defaultLabRoute
            });
        }

        if (hasAttendance)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "attendance",
                Name = "ATTENDANCE",
                DisplayName = "Attendance Department",
                Description = "Employee attendance records, daily attendance sheets, and presence monitoring.",
                Icon = "attendance",
                IsAvailable = true,
                Route = "/attendance"
            });
        }

        if (hasFinance)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "finance",
                Name = "FINANCE",
                DisplayName = "Finance Department",
                Description = "Financial statistics, PO tracking, invoices, and accounting management.",
                Icon = "finance",
                IsAvailable = true,
                Route = "/finance"
            });
        }

        if (hasTransportation)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "transportation",
                Name = "TRANSPORTATION",
                DisplayName = "Transportation Department",
                Description = "Logistics, Vehicles & Fleet Operations. Access restricted to authorized personnel.",
                Icon = "transportation",
                IsAvailable = true,
                Route = "/transportation"
            });
        }

        if (hasStorage)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "storage",
                Name = "STORAGE",
                DisplayName = "Storage Department",
                Description = "Factory input and output materials tracking, stock inventory, and warehouse logistics.",
                Icon = "storage",
                IsAvailable = true,
                Route = "/departments/storage"
            });
        }

        if (hasManagement)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "management",
                Name = "MANAGEMENT",
                DisplayName = "Management Department",
                Description = "Factory management, operations coordination, and production oversight.",
                Icon = "management",
                IsAvailable = true,
                Route = "/management"
            });
        }

        if (hasCoordination)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "coordination",
                Name = "COORDINATION",
                DisplayName = "Coordination Department (إدارة التنسيق والمتابعة)",
                Description = "استلام ومتابعة وإدارة وحل مهام وطلبات واستفسارات الموظفين المرفوعة عبر نظام المحادثات.",
                Icon = "coordination",
                IsAvailable = true,
                Route = "/coordination"
            });
        }

        if (hasItAdmin)
        {
            departments.Add(new DepartmentSummaryDto
            {
                Id = "it-admin",
                Name = "IT_ADMIN",
                DisplayName = "IT Administration & Account Management",
                Description = "إدارة حسابات الموظفين، الصلاحيات، كلمات المرور، الإيقاف والحظر، وسجل الرقابة الأمني.",
                Icon = "it-admin",
                IsAvailable = true,
                Route = "/it-admin"
            });
        }

 // Control & Monitoring department is hidden from interface as per system requirements

        _logger.LogInformation("Departments requested by user with role '{Role}'. Finance: {HasFinance}, Trans: {HasTrans}, Storage: {HasStorage}, Mgmt: {HasMgmt}, Control: {HasControl}, Lab: {HasLab}", role, hasFinance, hasTransportation, hasStorage, hasManagement, hasControlMonitoring, hasLaboratory);

        return Ok(ApiResponse<DepartmentListResponseDto>.Ok(new DepartmentListResponseDto
        {
            UserRole = role,
            HasFinanceAccess = hasFinance,
            HasTransportationAccess = hasTransportation,
            HasStorageAccess = hasStorage,
            HasManagementAccess = hasManagement,
 HasControlMonitoringAccess = false,
            HasAttendanceAccess = hasAttendance,
            HasLaboratoryAccess = hasLaboratory,
            HasQocAccess = hasQoc,
            HasPhysicalLabAccess = hasPhysicalLab,
            HasChemicalLabAccess = hasChemicalLab,
            HasProductionAccess = hasProduction,
            HasCoordinationAccess = hasCoordination,
            HasItAdminAccess = hasItAdmin,
            LaboratorySectionRedirect = labRedirectSection,
            Departments = departments
        }));
    }

    /// <summary>
    /// Backend authorization guard for Transportation department.
    /// Returns 200 OK for CEO, IT, and TRANSPORTATION_MANAGER.
    /// Returns 403 Forbidden for any other authenticated role.
    /// </summary>
    [HttpGet("transportation")]
    [Authorize(Policy = "TransportationAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyTransportationAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
        _logger.LogInformation("Transportation department access verified for role: {Role}", role);
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Transportation Department."));
    }

    /// <summary>
    /// Backend authorization guard for Storage department.
    /// Returns 200 OK for CEO, IT, and STORAGE_MANAGER.
    /// Returns 403 Forbidden for any other authenticated role.
    /// </summary>
    [HttpGet("storage")]
    [Authorize(Policy = "StorageAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyStorageAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
        _logger.LogInformation("Storage department access verified for role: {Role}", role);
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Storage Department."));
    }

    /// <summary>
    /// Backend authorization guard for Management department.
    /// Returns 200 OK for CEO, IT, and FACTORY_MANAGER.
    /// Returns 403 Forbidden for any other authenticated role.
    /// </summary>
    [HttpGet("management")]
    [Authorize(Policy = "ManagementAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyManagementAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
        _logger.LogInformation("Management department access verified for role: {Role}", role);
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Management Department."));
    }

    /// <summary>
    /// Backend authorization guard for Coordination department.
    /// Returns 200 OK for CEO, IT, and Coordinator.
    /// Returns 403 Forbidden for any other authenticated role.
    /// </summary>
    [HttpGet("coordination")]
    [Authorize(Policy = "CoordinationAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyCoordinationAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
        _logger.LogInformation("Coordination department access verified for role: {Role}", role);
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Coordination Department."));
    }

    /// <summary>
    /// Backend authorization guard for Finance department (Redirection & Management).
    /// Returns 200 OK for CEO, IT, and Accountant.
    /// Returns 403 Forbidden for any other authenticated role.
    /// </summary>
    [HttpGet("finance")]
    [Authorize(Policy = "FinanceAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyFinanceAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
        _logger.LogInformation("Finance department access verified for role: {Role}", role);
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Finance Department."));
    }

    /// <summary>
    /// Backend authorization guard for Control & Monitoring department.
    /// Returns 200 OK for CEO, IT, and CONTROL_MONITORING.
    /// Returns 403 Forbidden for any other authenticated role.
    /// </summary>
    [HttpGet("control-monitoring")]
    [Authorize(Policy = "ControlMonitoringAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyControlMonitoringAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
        _logger.LogInformation("Control & Monitoring department access verified for role: {Role}", role);
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Control & Monitoring Department."));
    }

    /// <summary>
    /// Backend authorization guard for Attendance department.
    /// Returns 200 OK for CEO, IT, and ATTENDANCE_EMPLOYEE.
    /// Returns 403 Forbidden for any other authenticated role.
    /// </summary>
    [HttpGet("attendance")]
    [HttpGet("/api/departments/attendance")]
    [Authorize(Policy = "AttendanceAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyAttendanceAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
        _logger.LogInformation("Attendance department access verified for role: {Role}", role);
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Attendance Department."));
    }

    /// <summary>
    /// Direct route protection for /transportation endpoint.
    /// Supports both direct API callers (returns 200 / 403 / 401) and browser navigation.
    /// </summary>
    [HttpGet("/transportation")]
    [HttpGet("/transportation/{*subpath}")]
    [HttpGet("/departments/transportation")]
    public IActionResult HandleTransportationDirect()
    {
        // 1. If this is a browser navigation request for HTML or generic request:
        var acceptsJsonOnly = Request.Headers.Accept.Any(a => a != null && a.Contains("application/json") && !a.Contains("text/html"));
        if (!acceptsJsonOnly || Request.Headers.Accept.Any(a => a != null && a.Contains("text/html")))
        {
            var webRoot = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath ?? Directory.GetCurrentDirectory(), "wwwroot");
            var indexPath = Path.Combine(webRoot, "index.html");
            if (System.IO.File.Exists(indexPath))
            {
                SetNoCacheHeaders();
                return PhysicalFile(indexPath, "text/html");
            }
        }

        // 2. If caller is not authenticated:
        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required to access Transportation."));
        }

        // 3. Check role permission:
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasTransportationAccess(role))
        {
            _logger.LogWarning("Access Denied to /transportation for user role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden, 
                ApiResponse.Fail("Access Denied: Transportation department is restricted to CEO, IT, and Transportation Manager."));
        }

        return Ok(ApiResponse.Ok("Access Granted: Authorized for Transportation Department."));
    }

    /// <summary>
    /// Direct route protection for /storage and /departments/storage endpoints.
    /// Supports both direct API callers (returns 200 / 403 / 401) and browser navigation.
    /// </summary>
    [HttpGet("/storage")]
    [HttpGet("/storage/item-card")]
    [HttpGet("/storage/add-item")]
    [HttpGet("/storage/equipment")]
    [HttpGet("/storage/mechanical")]
    [HttpGet("/storage/electrical")]
    [HttpGet("/storage/motors")]
    [HttpGet("/departments/storage")]
    public IActionResult HandleStorageDirect()
    {
        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        // 2. If caller is not authenticated:
        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required to access Storage."));
        }

        // 3. Check role permission:
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasStorageAccess(role))
        {
            _logger.LogWarning("Access Denied to /storage for user role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden, 
                ApiResponse.Fail("Access Denied: Storage department is restricted to CEO, IT, and Storage Manager."));
        }

        return Ok(ApiResponse.Ok("Access Granted: Authorized for Storage Department."));
    }

    /// <summary>
    /// Direct route protection for /management endpoint.
    /// Supports both direct API callers (returns 200 / 403 / 401) and browser navigation.
    /// </summary>
    [HttpGet("/management")]
    [HttpGet("/management/transportation")]
    [HttpGet("/management/storage")]
    [HttpGet("/management/finance")]
    [HttpGet("/management/employees")]
    [HttpGet("/management/suppliers")]
    [HttpGet("/management/suppliers/{id}")]
    [HttpGet("/management/laboratory")]
    [HttpGet("/management/production")]
    [HttpGet("/management/attendance")]
    [HttpGet("/management/activity")]
    [HttpGet("/management/alerts")]
    [HttpGet("/management/custody")]
    [HttpGet("/management/custody/{*subpath}")]
    public IActionResult HandleManagementDirect()
    {
        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        // 2. If caller is not authenticated:
        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required to access Management."));
        }

        // 3. Check role permission:
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasManagementAccess(role))
        {
            _logger.LogWarning("Access Denied to /management for user role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden, 
                ApiResponse.Fail("Access Denied: Management department is restricted to CEO, IT, and Factory Manager."));
        }

        return Ok(ApiResponse.Ok("Access Granted: Authorized for Management Department."));
    }

    /// <summary>
    /// Direct browser route helper for /departments.
    /// Serves SPA index.html for browser page navigation, or returns the department list for API/JSON callers.
    /// </summary>
    [HttpGet("/departments")]
    public IActionResult HandleDepartmentsDirect()
    {
        if (Request.Headers.Accept.Any(a => a != null && a.Contains("application/json")) ||
            Request.Headers.ContainsKey("Authorization") ||
            Request.Query.ContainsKey("json"))
        {
            return GetDepartments();
        }

        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        return GetDepartments();
    }

    /// <summary>
    /// Direct browser route helper for /finance, /finance/management, /finance/hub, /finance/performance, and /finance/purchase-orders/{poNumber}.
    /// Supports both direct API callers (returns 200 / 403 / 401) and browser navigation.
    /// </summary>
    [HttpGet("/finance")]
    [HttpGet("/finance/management")]
    [HttpGet("/finance/hub")]
    [HttpGet("/finance/performance")]
    [HttpGet("/finance/purchase-orders/{poNumber}")]
    [HttpGet("/finance/history")]
    [HttpGet("/finance/suppliers")]
    [HttpGet("/finance/suppliers/{id}")]
    [HttpGet("/finance/purchase-orders")]
    [HttpGet("/finance/bank")]
    [HttpGet("/finance/expenses")]
    [HttpGet("/finance/employees")]
    [HttpGet("/finance/employees/{id}")]
    public IActionResult HandleFinanceDirect()
    {
        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        // 2. If caller is not authenticated:
        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required to access Finance."));
        }

        // 3. Check role permission:
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasFinanceAccess(role))
        {
            _logger.LogWarning("Access Denied to /finance for user role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden, 
                ApiResponse.Fail("Access Denied: Finance department is restricted to CEO, IT, and Accountants."));
        }

        return Ok(ApiResponse.Ok("FaceStone Finance Department."));
    }

    /// <summary>
    /// Direct route protection for /control-monitoring endpoint.
    /// Supports both direct API callers (returns 200 / 403 / 401) and browser navigation.
    /// </summary>
    [HttpGet("/control-monitoring")]
    [HttpGet("/control-monitoring/{*subpath}")]
    public IActionResult HandleControlMonitoringDirect()
    {
        // Control & Monitoring is hidden; redirect any direct navigation back to home/departments
 return Redirect("/");
 }
    /// <summary>
    /// Direct route protection for /attendance endpoint.
    /// Supports both direct API callers and browser navigation.
    /// </summary>
    [HttpGet("/attendance")]
    [HttpGet("/attendance/{*subpath}")]
    public IActionResult HandleAttendanceDirect()
    {
        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required to access Attendance."));
        }

        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasAttendanceAccess(role))
        {
            _logger.LogWarning("Access Denied to /attendance for user role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden, 
                ApiResponse.Fail("Access Denied: Attendance department is restricted to authorized personnel."));
        }

        return Ok(ApiResponse.Ok("FaceStone Attendance Department."));
    }

    /// <summary>
    /// Backend authorization guard for Laboratory department.
    /// Returns default section redirection ("PHYSICAL", "CHEMICAL", or "ALL").
    /// </summary>
    [HttpGet("laboratory")]
    [HttpGet("/api/departments/laboratory")]
    [Authorize(Policy = "LaboratoryAccess")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyLaboratoryAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        var section = AppRoles.GetDefaultLaboratorySection(role);
        var defaultRoute = section == "CHEMICAL" ? "/laboratory/chemical" : "/laboratory/physical";
        return Ok(ApiResponse<object>.Ok(new
        {
            role = role,
            defaultSection = section,
            laboratorySectionRedirect = defaultRoute,
            hasLaboratoryAccess = true,
            hasPhysicalLabAccess = AppRoles.HasPhysicalLabAccess(role),
            hasChemicalLabAccess = AppRoles.HasChemicalLabAccess(role)
        }, "Access Granted: Authorized for Laboratory Department."));
    }

    /// <summary>
    /// Guard for Physical Laboratory section.
    /// </summary>
    [HttpGet("laboratory/physical")]
    [HttpGet("/api/departments/laboratory/physical")]
    [Authorize(Policy = "PhysicalLabAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public IActionResult VerifyPhysicalLabAccess()
    {
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Physical Laboratory."));
    }

    /// <summary>
    /// Guard for Chemical Laboratory section.
    /// </summary>
    [HttpGet("laboratory/chemical")]
    [HttpGet("/api/departments/laboratory/chemical")]
    [Authorize(Policy = "ChemicalLabAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public IActionResult VerifyChemicalLabAccess()
    {
        return Ok(ApiResponse.Ok("Access Granted: Authorized for Chemical Laboratory."));
    }

    /// <summary>
    /// Direct route protection for /laboratory, /laboratory/physical, /laboratory/chemical, /physical, and /chemical.
    /// Supports both direct API callers and SPA browser navigation.
    /// </summary>
    [HttpGet("/laboratory")]
    [HttpGet("/laboratory/{*subpath}")]
    [HttpGet("/physical")]
    [HttpGet("/chemical")]
    public IActionResult HandleLaboratoryDirect(string? subpath = null)
    {
        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required to access Laboratory."));
        }

        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasLaboratoryAccess(role))
        {
            _logger.LogWarning("Access Denied to /laboratory for user role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("Access Denied: Laboratory department is restricted to authorized laboratory personnel, IT, and CEO."));
        }

        var requestPath = Request.Path.Value?.Trim().ToLowerInvariant() ?? string.Empty;
        var normalizedSub = (subpath ?? string.Empty).Trim().ToLowerInvariant();
        if ((requestPath == "/physical" || normalizedSub.StartsWith("physical")) && !AppRoles.HasPhysicalLabAccess(role))
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("Access Denied: Physical Laboratory is restricted to Physical Laboratory personnel, IT, and CEO."));
        }

        if ((requestPath == "/chemical" || normalizedSub.StartsWith("chemical")) && !AppRoles.HasChemicalLabAccess(role))
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("Access Denied: Chemical Laboratory is restricted to Chemical Laboratory personnel, IT, and CEO."));
        }

        return Ok(ApiResponse.Ok("FaceStone Laboratory Department."));
    }

    /// <summary>
    /// Backend authorization guard for QOC Employee department.
    /// Returns 200 OK for CEO, IT, and QOC_EMPLOYEE.
    /// </summary>
    [HttpGet("qoc")]
    [HttpGet("/api/departments/qoc")]
    [Authorize(Policy = "QocAccess")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public IActionResult VerifyQocAccess()
    {
        return Ok(ApiResponse.Ok(new
        {
            hasQocAccess = true,
            department = "QOC"
        }, "Access Granted: Authorized for QOC Department."));
    }

    /// <summary>
    /// Direct SPA route handler for /qoc and /qoc/{*subpath}.
    /// </summary>
    [HttpGet("/qoc")]
    [HttpGet("/qoc/{*subpath}")]
    public IActionResult HandleQocDirect(string? subpath = null)
    {
        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required to access QOC."));
        }

        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasQocAccess(role))
        {
            _logger.LogWarning("Access Denied to /qoc for user role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("Access Denied: QOC department is restricted to QOC Employee, IT, and CEO."));
        }

        return Ok(ApiResponse.Ok("FaceStone QOC Department."));
    }

    /// <summary>
    /// Check whether the current user is authorized to access the Production Department.
    /// Returns 200 OK for CEO, IT, PRODUCTION_MANAGER, and PRODUCTION_EMPLOYEE.
    /// Returns 403 Forbidden for unauthorized roles.
    /// </summary>
    [HttpGet("/api/departments/production")]
    [HttpGet("production")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public IActionResult CheckProductionAccess()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasProductionAccess(role))
        {
            _logger.LogWarning("Access Denied to Production Department for user with role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("Access Denied: Production department is restricted to Production Manager, Production Employees, IT, and CEO."));
        }

        var isManager = AppRoles.IsProductionManager(role);
        return Ok(ApiResponse<object>.Ok(new
        {
            hasProductionAccess = true,
            isProductionManager = isManager,
            role = role,
            department = "Production"
        }, "Access Granted: Authorized for Production Department."));
    }

    /// <summary>
    /// Direct route protection for /production.
    /// Supports both direct API callers and SPA browser navigation.
    /// </summary>
    [HttpGet("/production")]
    [HttpGet("/production/{*subpath}")]
    public IActionResult HandleProductionDirect(string? subpath = null)
    {
        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required to access Production."));
        }

        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.HasProductionAccess(role))
        {
            _logger.LogWarning("Access Denied to /production for user role: {Role}", role);
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("Access Denied: Production department is restricted to Production Manager, Production Employees, IT, and CEO."));
        }

        return Ok(ApiResponse.Ok("FaceStone Production Department."));
    }

    /// <summary>
    /// Backend authorization guard for IT Administration / Account Management.
    /// Restricted strictly to IT Administrator role.
    /// </summary>
    [HttpGet("it-admin")]
    [HttpGet("/api/departments/it-admin")]
    [Authorize(Roles = "IT")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public IActionResult VerifyItAdminAccess()
    {
        return Ok(ApiResponse.Ok("Access Granted: Authorized for IT Administration."));
    }

    [HttpGet("/login")]
    [AllowAnonymous]
    public IActionResult HandleLoginDirect()
    {
        return ServeSpaIndex();
    }

    [HttpGet("/it-admin")]
    [HttpGet("/it-admin/{*subpath}")]
    public IActionResult HandleItAdminDirect()
    {
        if (ShouldServeSpaHtml())
        {
            return ServeSpaIndex();
        }

        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Unauthorized(ApiResponse.Fail("Authentication required."));
        }

        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        if (!AppRoles.IsItAdministrator(role))
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("Access Denied: Restricted exclusively to the IT Administrator."));
        }

        return Ok(ApiResponse.Ok("FaceStone IT Administration."));
    }

    private IActionResult ServeSpaIndex()
    {
        var candidatePaths = new List<string>();

        if (!string.IsNullOrWhiteSpace(_env.WebRootPath))
            candidatePaths.Add(Path.Combine(_env.WebRootPath, "index.html"));

        if (!string.IsNullOrWhiteSpace(_env.ContentRootPath))
            candidatePaths.Add(Path.Combine(_env.ContentRootPath, "wwwroot", "index.html"));

        candidatePaths.Add(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "index.html"));

        try
        {
            var baseDir = AppContext.BaseDirectory;
            candidatePaths.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "wwwroot", "index.html")));
            candidatePaths.Add(Path.GetFullPath(Path.Combine(baseDir, "wwwroot", "index.html")));
        }
        catch { }

        foreach (var path in candidatePaths)
        {
            if (!string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path))
            {
                SetNoCacheHeaders();
                return PhysicalFile(path, "text/html");
            }
        }

        _logger.LogWarning("ServeSpaIndex: index.html not found in candidate paths. Checked: {Paths}", string.Join("; ", candidatePaths));
        return NotFound("FaceStone UI index.html not found.");
    }

    private bool ShouldServeSpaHtml()
    {
        var acceptsJsonOnly = Request.Headers.Accept.Any(a => a != null && a.Contains("application/json") && !a.Contains("text/html"));
        return !acceptsJsonOnly || Request.Headers.Accept.Any(a => a != null && a.Contains("text/html"));
    }

    private void SetNoCacheHeaders()
    {
        Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Expires"] = "0";
    }
}
