using System;
using System.Collections.Generic;
using System.Linq;

namespace FaceStone.Web.Models;

/// <summary>
/// الموردين الرسميين المعتمدين لقسم المعمل
/// Predefined Suppliers for Laboratory Department
/// </summary>
public static class LaboratoryPredefinedSuppliers
{
    public sealed record PredefinedSupplierItem
    {
        public int Id { get; init; }
        public string SupplierCode { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
    }

    public static readonly IReadOnlyList<PredefinedSupplierItem> All = new[]
    {
        new PredefinedSupplierItem { Id = 1, SupplierCode = "SUP-0001", Name = "م/ علاء" },
        new PredefinedSupplierItem { Id = 2, SupplierCode = "SUP-0002", Name = "م/ محمود جمال" },
        new PredefinedSupplierItem { Id = 3, SupplierCode = "SUP-0003", Name = "م/ احمد مصطفي" },
        new PredefinedSupplierItem { Id = 4, SupplierCode = "SUP-0004", Name = "أ/اسلام مكاوي" }
    };

    public static readonly IReadOnlyList<string> Names = new[]
    {
        "م/ علاء",
        "م/ محمود جمال",
        "م/ احمد مصطفي",
        "أ/اسلام مكاوي"
    };

    private static string NormalizeArabic(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        return text.Trim()
            .Replace("أ", "ا")
            .Replace("إ", "ا")
            .Replace("آ", "ا")
            .Replace("ى", "ي")
            .Replace("ة", "ه")
            .Replace("  ", " ");
    }

    public static bool IsValid(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var q = NormalizeArabic(name);
        return Names.Any(n => NormalizeArabic(n).Equals(q, StringComparison.OrdinalIgnoreCase));
    }

    public static string Normalize(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var q = NormalizeArabic(name);
        var match = Names.FirstOrDefault(n => NormalizeArabic(n).Equals(q, StringComparison.OrdinalIgnoreCase));
        return match ?? name.Trim();
    }
}
