using System;

namespace FaceStone.Web.Models;

/// <summary>
/// Centralized measurement unit standard and normalization helpers for FaceStone.
/// All internal material, product, weighbridge, inventory, and pricing quantities use Kilograms (كجم).
/// </summary>
public static class MeasurementUnit
{
    public const string KilogramAr = "كجم";
    public const string KilogramDisplay = "كجم (KG)";
    public const decimal KilogramsPerTon = 1000m;

    /// <summary>
    /// Warehouse weighbridge discrepancy threshold in kilograms (equivalent to 0.05 tons).
    /// </summary>
    public const decimal WarehouseDiscrepancyThresholdKg = 50m;

    /// <summary>
    /// Management low-stock and critical-stock thresholds in kilograms (equivalent to 50 and 10 tons).
    /// </summary>
    public const decimal LowStockBatchThresholdKg = 50000m;
    public const decimal CriticalStockBatchThresholdKg = 10000m;

    public static bool IsKilogram(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit)) return false;
        var u = unit.Trim();
        return u == "كجم"
            || u == "كيلو"
            || u == "كيلوجرام"
            || string.Equals(u, "kg", StringComparison.OrdinalIgnoreCase)
            || string.Equals(u, "kgs", StringComparison.OrdinalIgnoreCase)
            || string.Equals(u, "kilogram", StringComparison.OrdinalIgnoreCase)
            || string.Equals(u, "kilograms", StringComparison.OrdinalIgnoreCase)
            || string.Equals(u, "KG – كجم", StringComparison.OrdinalIgnoreCase)
            || string.Equals(u, "كجم (KG)", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsTon(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit)) return false;
        var u = unit.Trim();
        return u == "طن"
            || u == "أطنان"
            || string.Equals(u, "ton", StringComparison.OrdinalIgnoreCase)
            || string.Equals(u, "tons", StringComparison.OrdinalIgnoreCase)
            || string.Equals(u, "t", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Normalizes a measurement unit string to canonical "كجم".
    /// </summary>
    public static string NormalizeToStandard(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit) || IsKilogram(unit))
            return KilogramAr;
        return unit.Trim();
    }

    /// <summary>
    /// Converts a value expressed in the supplied unit into Kilograms (for boundary conversions if needed).
    /// </summary>
    public static decimal ToKilograms(decimal quantity, string? unit)
    {
        return IsTon(unit) ? Math.Round(quantity * KilogramsPerTon, 3) : Math.Round(quantity, 3);
    }
}
