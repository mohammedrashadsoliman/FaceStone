namespace FaceStone.Web.Models;

public static class AppRoles
{
    public const string CEO = "CEO";
    public const string IT = "IT";
    public const string TransportationManager = "TRANSPORTATION_MANAGER";
    public const string TransportationManagerDisplay = "Transportation Manager";
    public const string StorageManager = "STORAGE_MANAGER";
    public const string StorageManagerCode = "StorageManager";
    public const string StorageManagerDisplay = "Storage Manager";
    public const string Accountant = "Accountant";
    public const string Employee = "Employee";
    public const string SeniorStructuralEngineer = "Senior Structural Engineer";
    public const string Contractor = "Contractor";
    public const string FactoryManager = "FACTORY_MANAGER";
    public const string FactoryManagerDisplay = "Factory Manager";
    public const string ManagementEmployee = "MANAGEMENT_EMPLOYEE";
    public const string ManagementEmployeeDisplay = "Management Employee";
    public const string FinanceDirector = "FINANCE_DIRECTOR";
    public const string FinanceDirectorDisplay = "Finance Director";
    public const string FinanceManager = "FINANCE_MANAGER";
    public const string FinanceManagerDisplay = "Finance Manager";
    public const string CFO = "CFO";
    public const string ControlMonitoring = "CONTROL_MONITORING";
    public const string ControlMonitoringDisplay = "Control & Monitoring Employee";

    // =========================================================================
    // COORDINATION DEPARTMENT & ROLE (إدارة التنسيق والمتابعة - منسق)
    // =========================================================================
    public const string Coordinator = "COORDINATOR";
    public const string CoordinatorDisplay = "Coordinator";
    public const string CoordinatorArabic = "منسق";

    // =========================================================================
    // QOC DEPARTMENT & ROLE (ضبط الجودة - موظف ضبط الجودة)
    // =========================================================================
    public const string QocEmployee = "QOC_EMPLOYEE";
    public const string QocEmployeeDisplay = "QOC Employee";
    public const string QocEmployeeArabic = "موظف ضبط الجودة";

    public static readonly string[] QocAllowedRoles =
    {
        CEO,
        IT,
        QocEmployee,
        QocEmployeeDisplay
    };

    public static bool HasQocAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in QocAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static readonly string[] CoordinationAllowedRoles =
    {
        CEO,
        IT,
        Coordinator,
        CoordinatorDisplay
    };

    public static readonly string[] ControlMonitoringAllowedRoles =
    {
        CEO,
        IT,
        ControlMonitoring,
        ControlMonitoringDisplay
    };

    public static readonly string[] TransportationAllowedRoles = 
    { 
        CEO, 
        IT, 
        TransportationManager, 
        TransportationManagerDisplay 
    };

    public static readonly string[] StorageAllowedRoles = 
    { 
        CEO, 
        IT, 
        StorageManager, 
        StorageManagerCode,
        StorageManagerDisplay 
    };

    public static readonly string[] ManagementAllowedRoles = 
    { 
        CEO, 
        IT, 
        FactoryManager,
        FactoryManagerDisplay,
        ManagementEmployee,
        ManagementEmployeeDisplay
    };

    public static readonly string[] FinanceAllowedRoles = 
    { 
        CEO, 
        IT, 
        Accountant,
        FinanceDirector,
        FinanceDirectorDisplay,
        FinanceManager,
        FinanceManagerDisplay,
        CFO
    };

    public static readonly string[] FinanceDirectorAllowedRoles = 
    { 
        CEO, 
        IT, 
        FinanceDirector, 
        FinanceDirectorDisplay, 
        FinanceManager, 
        FinanceManagerDisplay, 
        CFO 
    };

    public static bool HasTransportationAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in TransportationAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool HasStorageAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in StorageAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool HasManagementAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in ManagementAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool HasFinanceAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in FinanceAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsFinanceDirector(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in FinanceDirectorAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool HasControlMonitoringAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in ControlMonitoringAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public const string AttendanceEmployee = "ATTENDANCE_EMPLOYEE";
    public const string AttendanceEmployeeDisplay = "Attendance Employee";

    public static readonly string[] AttendanceAllowedRoles =
    {
        CEO,
        IT,
        AttendanceEmployee,
        AttendanceEmployeeDisplay
    };

    public static bool HasAttendanceAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in AttendanceAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool CanSubmitAttendance(string? role)
    {
        return HasAttendanceAccess(role);
    }

    // =========================================================================
    // LABORATORY DEPARTMENT ROLES (المعمل الفيزيائي والمعمل الكيميائي)
    // =========================================================================
    public const string LaboratoryManager = "LABORATORY_MANAGER";
    public const string LaboratoryManagerDisplay = "Laboratory Manager";
    public const string PhysicalLabEmployee = "PHYSICAL_LAB_EMPLOYEE";
    public const string PhysicalLabEmployeeDisplay = "Physical Laboratory Employee";
    public const string ChemicalLabEmployee = "CHEMICAL_LAB_EMPLOYEE";
    public const string ChemicalLabEmployeeDisplay = "Chemical Laboratory Employee";

    public static readonly string[] PhysicalLabAllowedRoles =
    {
        CEO,
        IT,
        LaboratoryManager,
        LaboratoryManagerDisplay,
        PhysicalLabEmployee,
        PhysicalLabEmployeeDisplay
    };

    public static readonly string[] ChemicalLabAllowedRoles =
    {
        CEO,
        IT,
        LaboratoryManager,
        LaboratoryManagerDisplay,
        ChemicalLabEmployee,
        ChemicalLabEmployeeDisplay
    };

    public static readonly string[] LaboratoryAllowedRoles =
    {
        CEO,
        IT,
        LaboratoryManager,
        LaboratoryManagerDisplay,
        PhysicalLabEmployee,
        PhysicalLabEmployeeDisplay,
        ChemicalLabEmployee,
        ChemicalLabEmployeeDisplay
    };

    public static bool HasLaboratoryAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in LaboratoryAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool HasPhysicalLabAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in PhysicalLabAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool HasChemicalLabAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in ChemicalLabAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static string GetDefaultLaboratorySection(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return string.Empty;
        var r = role.Trim();
        if (r.Equals(PhysicalLabEmployee, StringComparison.OrdinalIgnoreCase) ||
            r.Equals(PhysicalLabEmployeeDisplay, StringComparison.OrdinalIgnoreCase))
            return "PHYSICAL";
        if (r.Equals(ChemicalLabEmployee, StringComparison.OrdinalIgnoreCase) ||
            r.Equals(ChemicalLabEmployeeDisplay, StringComparison.OrdinalIgnoreCase))
            return "CHEMICAL";
        if (r.Equals(CEO, StringComparison.OrdinalIgnoreCase) ||
            r.Equals(IT, StringComparison.OrdinalIgnoreCase) ||
            r.Equals(LaboratoryManager, StringComparison.OrdinalIgnoreCase) ||
            r.Equals(LaboratoryManagerDisplay, StringComparison.OrdinalIgnoreCase))
            return "ALL";
        return string.Empty;
    }

    // =========================================================================
    // PRODUCTION DEPARTMENT ROLES (قسم الإنتاج)
    // =========================================================================
    public const string ProductionManager = "PRODUCTION_MANAGER";
    public const string ProductionManagerDisplay = "Production Manager";
    public const string ProductionEmployee = "PRODUCTION_EMPLOYEE";
    public const string ProductionEmployeeDisplay = "Production Employee";

    public static readonly string[] ProductionAllowedRoles =
    {
        CEO,
        IT,
        ProductionManager,
        ProductionManagerDisplay,
        ProductionEmployee,
        ProductionEmployeeDisplay
    };

    public static readonly string[] ProductionManagerAllowedRoles =
    {
        CEO,
        IT,
        ProductionManager,
        ProductionManagerDisplay
    };

    public static bool HasProductionAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in ProductionAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsProductionManager(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in ProductionManagerAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool HasCoordinationAccess(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        foreach (var allowed in CoordinationAllowedRoles)
        {
            if (r.Equals(allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsCoordinator(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var r = role.Trim();
        return r.Equals(Coordinator, StringComparison.OrdinalIgnoreCase) ||
               r.Equals(CoordinatorDisplay, StringComparison.OrdinalIgnoreCase) ||
               r.Equals(CoordinatorArabic, StringComparison.OrdinalIgnoreCase);
    }

    public static string GetDepartmentNameForRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return "الموظفين";
        var r = role.Trim().ToUpperInvariant();

        if (r.Contains("PROD") || r.Contains("PRODUCTION")) return "الإنتاج";
        if (r.Contains("QOC")) return "ضبط الجودة (QOC)";
        if (r.Contains("LAB") || r.Contains("PHYSICAL") || r.Contains("CHEMICAL")) return "المعمل";
        if (r.Contains("STORAGE")) return "المستودعات";
        if (r.Contains("TRANSPORT")) return "النقل واللوجستيات";
        if (r.Contains("FINANCE") || r.Contains("ACCOUNT")) return "المالية";
        if (r.Contains("ATTENDANCE")) return "الحضور والانصراف";
        if (r.Contains("CONTROL")) return "التحكم والمراقبة";
        if (r.Contains("FACTORY") || r.Contains("MANAGEMENT")) return "الإدارة العامة";
        if (r.Contains("CEO")) return "الإدارة العليا";
        if (r.Contains("IT")) return "تكنولوجيا المعلومات";
        if (r.Contains("COORD")) return "التنسيق والمتابعة";

        return "الموظفين";
    }

    public static bool IsItAdministrator(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        return role.Trim().Equals(IT, StringComparison.OrdinalIgnoreCase);
    }

    public static string GetDefaultDepartmentForRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return "General";
        var r = role.Trim().ToUpperInvariant();

        if (r == CEO || r == FACTORY_MANAGER_NORM || r == "FACTORY MANAGER" || r == MANAGEMENT_EMPLOYEE_NORM || r == "MANAGEMENT EMPLOYEE")
            return "Management";
        if (r == IT) return "IT / Admin";
        if (r.Contains("TRANSPORT")) return "Transportation & Logistics";
        if (r.Contains("STORAGE")) return "Warehouse";
        if (r.Contains("QOC")) return "QOC";
        if (r.Contains("LAB") || r.Contains("PHYSICAL") || r.Contains("CHEMICAL")) return "Laboratory";
        if (r.Contains("PROD")) return "Production";
        if (r.Contains("FINANCE") || r.Contains("ACCOUNT") || r == CFO) return "Finance";
        if (r.Contains("ATTENDANCE")) return "Attendance";
        if (r.Contains("COORD")) return "Coordination";
        if (r.Contains("CONTROL")) return "Control & Monitoring";
        return "General";
    }

    private const string FACTORY_MANAGER_NORM = "FACTORY_MANAGER";
    private const string MANAGEMENT_EMPLOYEE_NORM = "MANAGEMENT_EMPLOYEE";
}
