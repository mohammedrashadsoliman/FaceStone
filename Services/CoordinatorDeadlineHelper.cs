using FaceStone.Web.Models;

namespace FaceStone.Web.Services;

public static class CoordinatorDeadlineHelper
{
    public const double ApproachingWindowHours = 48.0;

    private static TimeZoneInfo GetLocalZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");
        }
        catch
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
            }
            catch
            {
                return TimeZoneInfo.CreateCustomTimeZone("EET", TimeSpan.FromHours(2), "Egypt Time", "Egypt Time");
            }
        }
    }

    public static DateTime GetLocalToday()
    {
        var tz = GetLocalZone();
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).Date;
    }

    public static string StatusFromProgress(int progress)
    {
        if (progress <= 0) return CoordinatorTaskStatuses.Suspended;
        if (progress >= 100) return CoordinatorTaskStatuses.Completed;
        return CoordinatorTaskStatuses.Processing;
    }

    public static bool TryComputeDeadlineUtc(string? dateStr, string? timeStr, out DateTime? deadlineDate, out string? cleanTime, out DateTime? deadlineUtc, out string? error)
    {
        deadlineDate = null;
        cleanTime = null;
        deadlineUtc = null;
        error = null;

        if (string.IsNullOrWhiteSpace(dateStr))
        {
            error = "تاريخ الموعد النهائي (Deadline) مطلوب.";
            return false;
        }

        if (!DateTime.TryParse(dateStr.Trim(), out var parsedDate))
        {
            error = "صيغة تاريخ الموعد النهائي غير صالحة.";
            return false;
        }

        var dOnly = parsedDate.Date;
        int hour = 23, minute = 59, second = 59;

        if (!string.IsNullOrWhiteSpace(timeStr))
        {
            var tClean = timeStr.Trim();
            if (!TimeSpan.TryParse(tClean, out var ts) || ts.TotalHours < 0 || ts.TotalHours >= 24)
            {
                error = "صيغة وقت الموعد النهائي غير صالحة (استخدم HH:mm مثل 17:00).";
                return false;
            }
            hour = ts.Hours;
            minute = ts.Minutes;
            second = 0;
            cleanTime = $"{hour:D2}:{minute:D2}";
        }

        var tz = GetLocalZone();
        var localDt = DateTime.SpecifyKind(new DateTime(dOnly.Year, dOnly.Month, dOnly.Day, hour, minute, second), DateTimeKind.Unspecified);
        // Handle potential DST gap safely
        if (tz.IsInvalidTime(localDt))
        {
            localDt = localDt.AddHours(1);
        }
        deadlineDate = dOnly;
        deadlineUtc = TimeZoneInfo.ConvertTimeToUtc(localDt, tz);
        return true;
    }

    public static DateTime? TryParseStartDate(string? dateStr)
    {
        if (string.IsNullOrWhiteSpace(dateStr)) return GetLocalToday();
        return DateTime.TryParse(dateStr.Trim(), out var d) ? d.Date : GetLocalToday();
    }

    public static (string State, string Message, bool IsApproaching, bool IsExpired, double? HoursRemaining) Evaluate(CoordinatorTask task, DateTime utcNow)
    {
        if (!task.DeadlineAt.HasValue)
        {
            return ("NO_DEADLINE", string.Empty, false, false, null);
        }

        var dl = task.DeadlineAt.Value;
        var isCompleted = task.ProgressPercent >= 100 || task.Status == CoordinatorTaskStatuses.Completed;

        if (isCompleted)
        {
            var finishedAt = task.CompletedAt ?? task.UpdatedAt;
            if (finishedAt <= dl)
            {
                return ("COMPLETED_ON_TIME", "تم إنجاز المهمة قبل الموعد النهائي", false, false, 0);
            }
            var lateSpan = finishedAt - dl;
            return ("COMPLETED_LATE", $"تم الإنجاز بعد الموعد النهائي ({FormatArabicDuration(lateSpan)})", false, false, -lateSpan.TotalHours);
        }

        var remaining = dl - utcNow;
        if (remaining.TotalSeconds < 0)
        {
            var overdue = utcNow - dl;
            return ("EXPIRED", $"انتهى موعد المهمة – متأخرة منذ {FormatArabicDuration(overdue)}", false, true, remaining.TotalHours);
        }

        if (remaining.TotalHours <= ApproachingWindowHours)
        {
            return ("APPROACHING", $"متبقي {FormatArabicDuration(remaining)} على انتهاء المهمة", true, false, remaining.TotalHours);
        }

        return ("ON_TRACK", $"متبقي {FormatArabicDuration(remaining)}", false, false, remaining.TotalHours);
    }

    public static string FormatArabicDuration(TimeSpan span)
    {
        var abs = span.Duration();
        if (abs.TotalMinutes < 1) return "أقل من دقيقة";
        if (abs.TotalHours < 1)
        {
            var m = Math.Max(1, (int)Math.Round(abs.TotalMinutes));
            if (m == 1) return "دقيقة واحدة";
            if (m == 2) return "دقيقتين";
            return m <= 10 ? $"{m} دقائق" : $"{m} دقيقة";
        }
        if (abs.TotalDays < 1)
        {
            var h = Math.Max(1, (int)Math.Round(abs.TotalHours));
            if (h == 1) return "ساعة واحدة";
            if (h == 2) return "ساعتين";
            return h <= 10 ? $"{h} ساعات" : $"{h} ساعة";
        }
        var d = Math.Max(1, (int)Math.Round(abs.TotalDays));
        if (d == 1) return "يوم واحد";
        if (d == 2) return "يومين";
        return d <= 10 ? $"{d} أيام" : $"{d} يوم";
    }
}
