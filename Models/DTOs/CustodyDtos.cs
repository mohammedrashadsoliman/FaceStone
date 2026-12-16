using System.ComponentModel.DataAnnotations;

namespace FaceStone.Web.Models.DTOs;

public class CustodySectionSummaryDto
{
    public string SectionType { get; set; } = string.Empty;
    public string TitleAr { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public int AccountsCount { get; set; }
    public int TotalTransactions { get; set; }
    public decimal TotalAmountSpent { get; set; }
    public DateTime? LatestTransactionAt { get; set; }
}

public class CustodyOverviewDto
{
    public CustodySectionSummaryDto Factory { get; set; } = new();
    public CustodySectionSummaryDto CompanyPersonal { get; set; } = new();
    public decimal GrandTotalSpent { get; set; }
    public int GrandTotalTransactions { get; set; }
}

public class CustodyAccountCardDto
{
    public int Id { get; set; }
    public string SectionType { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public bool IsSystemDefault { get; set; }
    public int TotalTransactions { get; set; }
    public decimal TotalAmountSpent { get; set; }
    public DateTime? LatestTransactionAt { get; set; }
    public int ActiveDaysCount { get; set; }
}

public class CreateCustodyAccountDto
{
    [Required(ErrorMessage = "القسم المالي مطلوب.")]
    public string SectionType { get; set; } = "FACTORY";

    [Required(ErrorMessage = "اسم الموظف مطلوب.")]
    [MaxLength(150, ErrorMessage = "يجب ألا يتجاوز اسم الموظف 150 حرفاً.")]
    public string OwnerName { get; set; } = string.Empty;
}

public class CustodyTransactionDto
{
    public int Id { get; set; }
    public int CustodyAccountId { get; set; }
    public string SectionType { get; set; } = string.Empty;
    public DateTime TransactionDateTime { get; set; }
    public string DateKey { get; set; } = string.Empty; // yyyy-MM-dd
    public string? RecipientNumber { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public string Beneficiary { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public string PaymentMethodAr { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class CustodyDailyTableDto
{
    public string DateKey { get; set; } = string.Empty; // yyyy-MM-dd
    public string DisplayDate { get; set; } = string.Empty; // dd/MM/yyyy
    public string DayNameAr { get; set; } = string.Empty;
    public int TransactionsCount { get; set; }
    public decimal DailyTotal { get; set; }
    public string Currency { get; set; } = "EGP";
    public List<CustodyTransactionDto> Transactions { get; set; } = new();
}

public class CustodyAccountSheetDto
{
    public CustodyAccountCardDto Account { get; set; } = new();
    public int OverallTotalTransactions { get; set; }
    public decimal OverallTotalSpent { get; set; }
    public DateTime? LatestTransactionDate { get; set; }
    public int AvailableDatesCount { get; set; }
    public List<string> AvailableDates { get; set; } = new(); // yyyy-MM-dd descending
    public int FilteredTransactionsCount { get; set; }
    public decimal FilteredTotalSpent { get; set; }
    public List<CustodyDailyTableDto> DailyTables { get; set; } = new();
}

public class SaveCustodyTransactionDto
{
    [Required(ErrorMessage = "تاريخ ووقت الحركة مطلوب.")]
    public DateTime TransactionDateTime { get; set; }

    [MaxLength(100)]
    public string? RecipientNumber { get; set; }

    [Required(ErrorMessage = "البيان / وصف الحركة مطلوب.")]
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, 999999999.99, ErrorMessage = "يجب أن يكون المبلغ أكبر من صفر.")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "اسم الجهة / المستفيد مطلوب.")]
    [MaxLength(200)]
    public string Beneficiary { get; set; } = string.Empty;

    [Required(ErrorMessage = "يرجى اختيار طريقة الدفع.")]
    public string PaymentMethod { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(64)]
    public string? ClientRequestId { get; set; }
}
