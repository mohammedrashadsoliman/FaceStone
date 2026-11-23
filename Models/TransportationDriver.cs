using System;
using System.Collections.Generic;
using System.Linq;

namespace FaceStone.Web.Models;

/// <summary>
/// Predefined drivers for the Transportation & Logistics department.
/// Exact official drivers and their designated courier company shipping responsibles (مسؤول شركة الشحن).
/// </summary>
public enum TransportationDriverEnum
{
    YasserMousa = 1,
    AmrEsmat = 2,
    KhaledAlMizan = 3,
    AhmedRefaat = 4,
    MohamedAlSayed = 5,
    Reda = 6,
    Mokhles = 7
}

public class PredefinedDriverInfo
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameArabic { get; set; } = string.Empty;
    public string ShippingResponsible { get; set; } = string.Empty;
    public string DisplayText => Name;
}

public static class DriverShippingResponsibleMapping
{
    public static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        { "ياسر موسى", "محمد جبيلي" },
        { "عمرو عصمت", "عمرو" },
        { "خالد الميزان", "محمود زياد" },
        { "أحمد رفعت", "م/ علاء" },
        { "محمد السيد", "أحمد مصطفى" },
        { "رضا", "أحمد مصطفى" },
        { "مخلص", "مخلص" }
    };

    public static string GetShippingResponsible(string? driverName)
    {
        if (string.IsNullOrWhiteSpace(driverName)) return string.Empty;
        var trimmed = driverName.Trim();
        return Map.TryGetValue(trimmed, out var resp) ? resp : string.Empty;
    }
}

public static class PredefinedDrivers
{
    public static readonly IReadOnlyList<PredefinedDriverInfo> List = new List<PredefinedDriverInfo>
    {
        new() { Id = 1, Name = "ياسر موسى", NameArabic = "ياسر موسى", ShippingResponsible = "محمد جبيلي" },
        new() { Id = 2, Name = "عمرو عصمت", NameArabic = "عمرو عصمت", ShippingResponsible = "عمرو" },
        new() { Id = 3, Name = "خالد الميزان", NameArabic = "خالد الميزان", ShippingResponsible = "محمود زياد" },
        new() { Id = 4, Name = "أحمد رفعت", NameArabic = "أحمد رفعت", ShippingResponsible = "م/ علاء" },
        new() { Id = 5, Name = "محمد السيد", NameArabic = "محمد السيد", ShippingResponsible = "أحمد مصطفى" },
        new() { Id = 6, Name = "رضا", NameArabic = "رضا", ShippingResponsible = "أحمد مصطفى" },
        new() { Id = 7, Name = "مخلص", NameArabic = "مخلص", ShippingResponsible = "مخلص" }
    };

    public static readonly IReadOnlyList<string> Names = List.Select(d => d.Name).ToList();

    public static bool IsValidDriver(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var trimmed = name.Trim();
        return List.Any(d =>
            string.Equals(d.Name, trimmed, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(d.NameArabic, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public static string NormalizeDriverName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var trimmed = name.Trim();
        var match = List.FirstOrDefault(d =>
            string.Equals(d.Name, trimmed, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(d.NameArabic, trimmed, StringComparison.OrdinalIgnoreCase));

        return match != null ? match.Name : trimmed;
    }
}
