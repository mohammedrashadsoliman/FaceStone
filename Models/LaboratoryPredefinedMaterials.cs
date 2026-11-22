using System;
using System.Collections.Generic;
using System.Linq;

namespace FaceStone.Web.Models;

/// <summary>
/// المواد المعيارية الأربعة المحددة رسمياً لقسم المعمل
/// Predefined Materials for Laboratory Department Sample Form
/// </summary>
public static class LaboratoryPredefinedMaterials
{
    public sealed record PredefinedMaterialItem
    {
        public string Code { get; init; } = string.Empty;
        public string NameAr { get; init; } = string.Empty;
        public string NameEn { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string Classification { get; init; } = "MECHANICAL";
        public string DefaultDescription { get; init; } = string.Empty;
    }

    public static readonly PredefinedMaterialItem MicroSilicaPowder = new()
    {
        Code = "MICRO_SILICA_POWDER",
        NameAr = "ميكرو سيليكا باودر",
        NameEn = "F.C.S 1500-1.2/P – Engineered High Amorphous Micro Silica",
        DisplayName = "ميكرو سيليكا باودر / F.C.S 1500-1.2/P – Engineered High Amorphous Micro Silica",
        Classification = "MECHANICAL",
        DefaultDescription = "بودرة رمادية دقيقة عالية النشاط البوزولاني"
    };

    public static readonly PredefinedMaterialItem MicroSilicaLiquid = new()
    {
        Code = "MICRO_SILICA_LIQUID",
        NameAr = "ميكرو سيليكا سائل",
        NameEn = "Silica Fluid F.C.S 1500-2.5/S Engineered",
        DisplayName = "ميكرو سيليكا سائل / Silica Fluid F.C.S 1500-2.5/S Engineered",
        Classification = "CHEMICAL",
        DefaultDescription = "معلق سيليكا سائل فائق الأداء"
    };

    public static readonly PredefinedMaterialItem MetaKaolin = new()
    {
        Code = "META_KAOLIN",
        NameAr = "ميتاكاولين",
        NameEn = "Meta Kaolinite",
        DisplayName = "ميتاكاولين / Meta Kaolinite",
        Classification = "MECHANICAL",
        DefaultDescription = "مسحوق كاولين معالج حرارياً عالي النقاوة"
    };

    public static readonly PredefinedMaterialItem Limestone = new()
    {
        Code = "LIMESTONE",
        NameAr = "بيكربونات الصوديوم",
        NameEn = "Limestone",
        DisplayName = "بيكربونات الصوديوم / Limestone",
        Classification = "MECHANICAL",
        DefaultDescription = "بودرة كربونات حجر جيري نقية"
    };

    public static readonly IReadOnlyList<PredefinedMaterialItem> All = new[]
    {
        MicroSilicaPowder,
        MicroSilicaLiquid,
        MetaKaolin,
        Limestone
    };

    public static PredefinedMaterialItem? FindByNameOrCode(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        var q = query.Trim().ToLowerInvariant();

        return All.FirstOrDefault(m =>
            m.Code.ToLowerInvariant() == q ||
            m.NameAr.ToLowerInvariant() == q ||
            m.NameEn.ToLowerInvariant() == q ||
            m.DisplayName.ToLowerInvariant() == q ||
            q.Contains(m.NameAr.ToLowerInvariant()) ||
            m.DisplayName.ToLowerInvariant().Contains(q) ||
            m.NameEn.ToLowerInvariant().Contains(q)
        );
    }
}
