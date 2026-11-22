using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FaceStone.Web.Models;

/// <summary>
/// الربط الرسمي بين المورد والمواد الخام المعتمدة لتوريدها
/// Supplier-to-Material Assignment Entity
/// </summary>
public class SupplierMaterial
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int SupplierId { get; set; }
    [ForeignKey(nameof(SupplierId))]
    public virtual Supplier Supplier { get; set; } = null!;

    [Required]
    public int RawMaterialId { get; set; }
    [ForeignKey(nameof(RawMaterialId))]
    public virtual RawMaterial RawMaterial { get; set; } = null!;

    /// <summary>
    /// كود المادة المعياري (MICRO_SILICA_POWDER, MICRO_SILICA_LIQUID, META_KAOLIN, LIMESTONE)
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string MaterialCode { get; set; } = string.Empty;

    /// <summary>
    /// الاسم العربي للمادة
    /// </summary>
    [Required]
    [MaxLength(250)]
    public string MaterialNameAr { get; set; } = string.Empty;

    /// <summary>
    /// الاسم الإنجليزي للمادة
    /// </summary>
    [Required]
    [MaxLength(250)]
    public string MaterialNameEn { get; set; } = string.Empty;

    /// <summary>
    /// الاسم الكامل المشترك المعروض (عربي / إنجليزي)
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// التصنيف المعملي: MECHANICAL | CHEMICAL
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string MaterialClassification { get; set; } = "MECHANICAL";

    /// <summary>
    /// مسمى التوريد المخصص للمورد (مثال: شيبست / جير، سيليكا، شيبست)
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string SuppliedCategoryAlias { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
