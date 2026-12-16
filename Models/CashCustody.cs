using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FaceStone.Web.Models;

/// <summary>
/// Financial section & account owner for Rana's Cash Custody tracking (العهدة).
/// Sections are strictly separated: "FACTORY" (عهدة المصنع) and "COMPANY_PERSONAL" (عهدة الشركة والمصروفات الشخصية).
/// </summary>
public class CustodyAccount
{
    public int Id { get; set; }

    /// <summary>
    /// Strictly "FACTORY" or "COMPANY_PERSONAL"
    /// </summary>
    [Required]
    [MaxLength(40)]
    public string SectionType { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string OwnerName { get; set; } = string.Empty;

    /// <summary>
    /// Trimmed lowercased canonical key used with SectionType unique index to prevent duplicate accounts.
    /// </summary>
    [Required]
    [MaxLength(150)]
    public string NormalizedOwnerName { get; set; } = string.Empty;

    public bool IsSystemDefault { get; set; }

    [MaxLength(150)]
    public string CreatedBy { get; set; } = string.Empty;

    public Guid? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<CustodyTransaction> Transactions { get; set; } = new List<CustodyTransaction>();
}

/// <summary>
/// Individual cash custody expense/transaction belonging to a single CustodyAccount.
/// Currency is fixed to EGP and PaymentMethod is restricted to InstaPay, Cash, or Vodafone Cash.
/// </summary>
public class CustodyTransaction
{
    public int Id { get; set; }

    public int CustodyAccountId { get; set; }

    public CustodyAccount? CustodyAccount { get; set; }

    /// <summary>
    /// Denormalized section guard ("FACTORY" or "COMPANY_PERSONAL") matching parent CustodyAccount.
    /// </summary>
    [Required]
    [MaxLength(40)]
    public string SectionType { get; set; } = string.Empty;

    public DateTime TransactionDateTime { get; set; }

    [MaxLength(100)]
    public string? RecipientNumber { get; set; }

    [Required]
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [Required]
    [MaxLength(10)]
    public string Currency { get; set; } = "EGP";

    [Required]
    [MaxLength(200)]
    public string Beneficiary { get; set; } = string.Empty;

    /// <summary>
    /// Strictly "InstaPay", "Cash", or "Vodafone Cash"
    /// </summary>
    [Required]
    [MaxLength(40)]
    public string PaymentMethod { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Client-generated idempotency key preventing duplicate submissions.
    /// </summary>
    [MaxLength(64)]
    public string? ClientRequestId { get; set; }

    [Required]
    [MaxLength(150)]
    public string CreatedBy { get; set; } = string.Empty;

    public Guid? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(150)]
    public string? UpdatedBy { get; set; }

    public Guid? UpdatedByUserId { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
