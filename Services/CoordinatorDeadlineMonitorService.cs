using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Hubs;
using FaceStone.Web.Models;

namespace FaceStone.Web.Services;

/// <summary>
/// Automatically monitors Coordinator task deadlines and emits deduplicated notifications
/// into CoordinationNotifications (and via SignalR) when tasks are approaching or overdue.
/// </summary>
public class CoordinatorDeadlineMonitorService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly ILogger<CoordinatorDeadlineMonitorService> _logger;

    public CoordinatorDeadlineMonitorService(
        IServiceScopeFactory scopeFactory,
        IHubContext<ChatHub> hubContext,
        ILogger<CoordinatorDeadlineMonitorService> logger)
    {
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckDeadlinesOnceAsync(_scopeFactory, _hubContext, _logger, stoppingToken);
            }
            catch (Exception ex) when (ex is not TaskCanceledException)
            {
                _logger.LogWarning(ex, "[CoordinatorDeadlineMonitor] Periodic deadline scan encountered a warning.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
            catch (TaskCanceledException)
            {
                return;
            }
        }
    }

    public static async Task<int> CheckDeadlinesOnceAsync(
        IServiceScopeFactory scopeFactory,
        IHubContext<ChatHub>? hubContext,
        ILogger logger,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FaceStoneDbContext>();
        var now = DateTime.UtcNow;
        var today = now.Date;

        var activeTasks = await db.CoordinatorTasks
            .Include(t => t.Entity)
            .Include(t => t.Folder)
            .Where(t => t.DeadlineAt.HasValue && t.ProgressPercent < 100 && t.Status != CoordinatorTaskStatuses.Completed)
            .ToListAsync(ct);

        if (activeTasks.Count == 0) return 0;

        var recipients = await db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && !u.IsSuspended &&
                        (u.Role == AppRoles.Coordinator || u.Role == AppRoles.IT || u.Role == AppRoles.CEO))
            .Select(u => u.Id)
            .ToListAsync(ct);

        if (recipients.Count == 0)
        {
            recipients.Add(Guid.Empty);
        }

        var createdNotifs = new List<CoordinationNotification>();

        foreach (var task in activeTasks)
        {
            var eval = CoordinatorDeadlineHelper.Evaluate(task, now);
            var targetLabel = task.Entity?.NameAr ?? task.Folder?.Name ?? "محمد علي ضحا (CEO)";

            if (eval.IsExpired && (task.ExpiredNotifiedAt == null || task.LastOverdueNotifyDate?.Date < today))
            {
                var title = $"⚠️ انتهى موعد المهمة: {task.TaskNumber}";
                var preview = $"{task.Title} ({targetLabel}) — {eval.Message}";
                if (preview.Length > 490) preview = preview.Substring(0, 487) + "...";

                foreach (var rid in recipients)
                {
                    createdNotifs.Add(new CoordinationNotification
                    {
                        RecipientUserId = rid,
                        SenderUserId = null,
                        SenderName = "مراقب المواعيد",
                        SenderDepartment = "التنسيق والمتابعة",
                        TaskId = null,
                        CoordinatorTaskId = task.Id,
                        NotificationType = "DEADLINE_EXPIRED",
                        Title = title,
                        MessagePreview = preview,
                        IsRead = false,
                        CreatedAt = now
                    });
                }

                task.ExpiredNotifiedAt ??= now;
                task.LastOverdueNotifyDate = today;
            }
            else if (eval.IsApproaching && task.ApproachingNotifiedAt == null)
            {
                var title = $"⏰ تنبيه اقتراب موعد: {task.TaskNumber}";
                var preview = $"{task.Title} ({targetLabel}) — {eval.Message}";
                if (preview.Length > 490) preview = preview.Substring(0, 487) + "...";

                foreach (var rid in recipients)
                {
                    createdNotifs.Add(new CoordinationNotification
                    {
                        RecipientUserId = rid,
                        SenderUserId = null,
                        SenderName = "مراقب المواعيد",
                        SenderDepartment = "التنسيق والمتابعة",
                        TaskId = null,
                        CoordinatorTaskId = task.Id,
                        NotificationType = "DEADLINE_APPROACHING",
                        Title = title,
                        MessagePreview = preview,
                        IsRead = false,
                        CreatedAt = now
                    });
                }

                task.ApproachingNotifiedAt = now;
            }
        }

        if (createdNotifs.Count == 0) return 0;

        await db.CoordinationNotifications.AddRangeAsync(createdNotifs, ct);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("[CoordinatorDeadlineMonitor] Generated {Count} deadline notification(s).", createdNotifs.Count);

        if (hubContext != null)
        {
            foreach (var n in createdNotifs.Take(10))
            {
                try
                {
                    await hubContext.Clients.All.SendAsync("OnCoordinationNotification", new
                    {
                        id = n.Id,
                        coordinatorTaskId = n.CoordinatorTaskId,
                        notificationType = n.NotificationType,
                        title = n.Title,
                        messagePreview = n.MessagePreview,
                        createdAt = n.CreatedAt
                    }, ct);
                }
                catch { }
            }
        }

        return createdNotifs.Count;
    }
}
