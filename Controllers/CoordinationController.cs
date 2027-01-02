using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Hubs;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "CoordinationAccess")]
[Produces("application/json")]
public class CoordinationController : ControllerBase
{
    private readonly FaceStoneDbContext _context;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly ILogger<CoordinationController> _logger;

    public CoordinationController(
        FaceStoneDbContext context,
        IHubContext<ChatHub> hubContext,
        ILogger<CoordinationController> logger)
    {
        _context = context;
        _hubContext = hubContext;
        _logger = logger;
    }

    private (Guid UserId, string FullName, string Username, string Role) GetCurrentUser()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        Guid.TryParse(idClaim, out var userId);
        var fullName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Coordinator";
        var username = User.FindFirst("username")?.Value ?? "coordinator";
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? AppRoles.Coordinator;

        return (userId, fullName, username, role);
    }

    /// <summary>
    /// Retrieve summary statistics for the Coordination Dashboard.
    /// </summary>
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(ApiResponse<CoordinationDashboardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard()
    {
        var (userId, _, _, _) = GetCurrentUser();

        var total = await _context.CoordinationTasks.CountAsync();
        var pending = await _context.CoordinationTasks.CountAsync(t => t.Status == "PENDING");
        var inProgress = await _context.CoordinationTasks.CountAsync(t => t.Status == "IN_PROGRESS");
        var completed = await _context.CoordinationTasks.CountAsync(t => t.Status == "COMPLETED");

        var unreadNotifs = await _context.CoordinationNotifications
            .CountAsync(n => n.RecipientUserId == userId && !n.IsRead);

        var recent = await _context.CoordinationTasks
            .AsNoTracking()
            .OrderByDescending(t => t.SubmissionDate)
            .Take(10)
            .Select(t => new CoordinationTaskSummaryDto
            {
                Id = t.Id,
                TaskNumber = t.TaskNumber,
                ChatMessageId = t.ChatMessageId,
                EmployeeUserId = t.EmployeeUserId,
                EmployeeName = t.EmployeeName,
                EmployeeDepartment = t.EmployeeDepartment,
                CoordinatorUserId = t.CoordinatorUserId,
                CoordinatorName = t.CoordinatorName,
                Title = t.Title,
                OriginalMessage = t.OriginalMessage,
                Status = t.Status,
                SubmissionDate = t.SubmissionDate,
                LastUpdatedAt = t.LastUpdatedAt,
                CompletedAt = t.CompletedAt,
                IsCompletionMessageSent = t.IsCompletionMessageSent,
                LastNote = t.LastNote
            })
            .ToListAsync();

        var dto = new CoordinationDashboardDto
        {
            TotalTasks = total,
            PendingTasks = pending,
            InProgressTasks = inProgress,
            CompletedTasks = completed,
            UnreadNotificationsCount = unreadNotifs,
            RecentTasks = recent
        };

        return Ok(ApiResponse<CoordinationDashboardDto>.Ok(dto));
    }

    /// <summary>
    /// Retrieve paginated and filtered list of Coordination Tasks.
    /// Supports filtering by Status, Department, Date Range, and Search by Employee or Task ID.
    /// </summary>
    [HttpGet("tasks")]
    [ProducesResponseType(typeof(ApiResponse<PaginatedResult<CoordinationTaskSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTasks(
        [FromQuery] string? status,
        [FromQuery] string? department,
        [FromQuery] string? search,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _context.CoordinationTasks.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var cleanStatus = status.Trim().ToUpperInvariant();
            query = query.Where(t => t.Status == cleanStatus);
        }

        if (!string.IsNullOrWhiteSpace(department) && !department.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var cleanDept = department.Trim();
            query = query.Where(t => t.EmployeeDepartment.Contains(cleanDept));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(t =>
                t.TaskNumber.ToLower().Contains(s) ||
                t.EmployeeName.ToLower().Contains(s) ||
                t.Title.ToLower().Contains(s) ||
                t.OriginalMessage.ToLower().Contains(s));
        }

        if (fromDate.HasValue)
        {
            query = query.Where(t => t.SubmissionDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            var endOfDay = toDate.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(t => t.SubmissionDate <= endOfDay);
        }

        var totalCount = await query.CountAsync();

        var tasks = await query
            .OrderByDescending(t => t.SubmissionDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new CoordinationTaskSummaryDto
            {
                Id = t.Id,
                TaskNumber = t.TaskNumber,
                ChatMessageId = t.ChatMessageId,
                EmployeeUserId = t.EmployeeUserId,
                EmployeeName = t.EmployeeName,
                EmployeeDepartment = t.EmployeeDepartment,
                CoordinatorUserId = t.CoordinatorUserId,
                CoordinatorName = t.CoordinatorName,
                Title = t.Title,
                OriginalMessage = t.OriginalMessage,
                Status = t.Status,
                SubmissionDate = t.SubmissionDate,
                LastUpdatedAt = t.LastUpdatedAt,
                CompletedAt = t.CompletedAt,
                IsCompletionMessageSent = t.IsCompletionMessageSent,
                LastNote = t.LastNote
            })
            .ToListAsync();

        var result = new PaginatedResult<CoordinationTaskSummaryDto>
        {
            Items = tasks,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
        };

        return Ok(ApiResponse<PaginatedResult<CoordinationTaskSummaryDto>>.Ok(result));
    }

    /// <summary>
    /// Retrieve single Coordination Task details with history trail and employee chat messages.
    /// </summary>
    [HttpGet("tasks/{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<CoordinationTaskDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTaskById(int id)
    {
        var task = await _context.CoordinationTasks
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task == null)
        {
            return NotFound(ApiResponse.Fail("المهمة المطلوبة غير موجودة."));
        }

        var history = await _context.CoordinationTaskHistories
            .AsNoTracking()
            .Where(h => h.TaskId == id)
            .OrderBy(h => h.Timestamp)
            .Select(h => new CoordinationTaskHistoryDto
            {
                Id = h.Id,
                TaskId = h.TaskId,
                PreviousStatus = h.PreviousStatus,
                NewStatus = h.NewStatus,
                ChangedByUserId = h.ChangedByUserId,
                ChangedByName = h.ChangedByName,
                Note = h.Note,
                Timestamp = h.Timestamp
            })
            .ToListAsync();

        // Fetch complete conversation messages between employee and coordinator
        var (userId, _, _, _) = GetCurrentUser();
        var rawMessages = await _context.ChatMessages
            .AsNoTracking()
            .Include(m => m.Attachments)
            .Where(m => (m.SenderId == task.EmployeeUserId && m.RecipientId == userId) ||
                        (m.SenderId == userId && m.RecipientId == task.EmployeeUserId) ||
                        (m.CoordinationTaskId == task.Id) ||
                        (m.Id == task.ChatMessageId))
            .OrderBy(m => m.SentAt)
            .ToListAsync();

        var messageDtos = rawMessages.Select(m => new ChatMessageDto
        {
            Id = m.Id,
            SenderId = m.SenderId,
            SenderName = m.SenderName,
            SenderUsername = m.SenderUsername,
            SenderRole = m.SenderRole,
            RecipientId = m.RecipientId,
            RecipientName = m.RecipientName,
            RecipientUsername = m.RecipientUsername,
            RecipientRole = m.RecipientRole,
            MessageText = m.MessageText,
            HasAttachment = m.HasAttachment,
            SentAt = m.SentAt,
            ClientMessageId = m.ClientMessageId,
            MessageType = m.MessageType,
            Status = m.Status,
            CoordinationTaskId = m.CoordinationTaskId,
            TaskNumber = task.TaskNumber,
            TaskStatus = task.Status,
            Attachment = m.Attachments.FirstOrDefault() == null ? null : new ChatAttachmentDto
            {
                Id = m.Attachments.First().Id,
                FileName = m.Attachments.First().FileName,
                FilePath = m.Attachments.First().FilePath,
                Url = $"/api/chat/attachments/{m.Attachments.First().Id}",
                FileType = m.Attachments.First().FileType,
                FileSizeBytes = m.Attachments.First().FileSizeBytes,
                UploadedAt = m.Attachments.First().UploadedAt
            }
        }).ToList();

        var detail = new CoordinationTaskDetailDto
        {
            Task = new CoordinationTaskSummaryDto
            {
                Id = task.Id,
                TaskNumber = task.TaskNumber,
                ChatMessageId = task.ChatMessageId,
                EmployeeUserId = task.EmployeeUserId,
                EmployeeName = task.EmployeeName,
                EmployeeDepartment = task.EmployeeDepartment,
                CoordinatorUserId = task.CoordinatorUserId,
                CoordinatorName = task.CoordinatorName,
                Title = task.Title,
                OriginalMessage = task.OriginalMessage,
                Status = task.Status,
                SubmissionDate = task.SubmissionDate,
                LastUpdatedAt = task.LastUpdatedAt,
                CompletedAt = task.CompletedAt,
                IsCompletionMessageSent = task.IsCompletionMessageSent,
                LastNote = task.LastNote
            },
            History = history,
            ConversationMessages = messageDtos
        };

        return Ok(ApiResponse<CoordinationTaskDetailDto>.Ok(detail));
    }

    /// <summary>
    /// Update status of a Coordination Task (PENDING, IN_PROGRESS, COMPLETED).
    /// When changing to IN_PROGRESS: optional note can be added and dispatched to employee chat.
    /// When changing to COMPLETED: automatically sends the exact message 'تم الانتهاء من المهمة' once to employee chat.
    /// </summary>
    [HttpPost("tasks/{id:int}/status")]
    [ProducesResponseType(typeof(ApiResponse<CoordinationTaskSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTaskStatus(int id, [FromBody] UpdateTaskStatusDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Status))
        {
            return BadRequest(ApiResponse.Fail("الحالة الجديدة مطلوبة."));
        }

        var newStatus = dto.Status.Trim().ToUpperInvariant();
        if (newStatus != "PENDING" && newStatus != "IN_PROGRESS" && newStatus != "COMPLETED")
        {
            return BadRequest(ApiResponse.Fail("حالة غير صالحة. الحالات المتاحة: PENDING, IN_PROGRESS, COMPLETED."));
        }

        var task = await _context.CoordinationTasks.FindAsync(id);
        if (task == null)
        {
            return NotFound(ApiResponse.Fail("المهمة غير موجودة."));
        }

        var (userId, fullName, username, role) = GetCurrentUser();
        var prevStatus = task.Status;
        task.Status = newStatus;
        task.LastUpdatedAt = DateTime.UtcNow;
        task.CoordinatorUserId = userId;
        task.CoordinatorName = fullName;

        var noteText = dto.Note?.Trim();
        if (!string.IsNullOrWhiteSpace(noteText))
        {
            task.LastNote = noteText;
        }

        // Record History
        var history = new CoordinationTaskHistory
        {
            TaskId = task.Id,
            PreviousStatus = prevStatus,
            NewStatus = newStatus,
            ChangedByUserId = userId,
            ChangedByName = fullName,
            Note = noteText,
            Timestamp = DateTime.UtcNow
        };
        await _context.CoordinationTaskHistories.AddAsync(history);

        ChatMessage? autoChatMsg = null;

        // Special handling for IN_PROGRESS: if note is provided, send to employee chat
        if (newStatus == "IN_PROGRESS" && !string.IsNullOrWhiteSpace(noteText))
        {
            autoChatMsg = new ChatMessage
            {
                Id = Guid.NewGuid(),
                SenderId = userId,
                SenderName = fullName,
                SenderUsername = username,
                SenderRole = role,
                RecipientId = task.EmployeeUserId,
                RecipientName = task.EmployeeName,
                RecipientUsername = null,
                RecipientRole = "Employee",
                MessageText = noteText,
                MessageType = MessageTypes.Text,
                Status = "ACTIVE",
                SentAt = DateTime.UtcNow,
                CoordinationTaskId = task.Id,
                IsFromAccountant = false,
                IsReadByAccountant = true,
                IsReadByUser = false
            };
            await _context.ChatMessages.AddAsync(autoChatMsg);
        }

        // Special handling for COMPLETED: Send exact automated message 'تم الانتهاء من المهمة' once
        if (newStatus == "COMPLETED")
        {
            task.CompletedAt = DateTime.UtcNow;

            if (!task.IsCompletionMessageSent)
            {
                autoChatMsg = new ChatMessage
                {
                    Id = Guid.NewGuid(),
                    SenderId = userId,
                    SenderName = fullName,
                    SenderUsername = username,
                    SenderRole = role,
                    RecipientId = task.EmployeeUserId,
                    RecipientName = task.EmployeeName,
                    RecipientUsername = null,
                    RecipientRole = "Employee",
                    MessageText = "تم الانتهاء من المهمة",
                    MessageType = MessageTypes.Text,
                    Status = "ACTIVE",
                    SentAt = DateTime.UtcNow,
                    CoordinationTaskId = task.Id,
                    IsFromAccountant = false,
                    IsReadByAccountant = true,
                    IsReadByUser = false
                };
                await _context.ChatMessages.AddAsync(autoChatMsg);
                task.IsCompletionMessageSent = true;
            }
        }

        await _context.SaveChangesAsync();

        var summaryDto = new CoordinationTaskSummaryDto
        {
            Id = task.Id,
            TaskNumber = task.TaskNumber,
            ChatMessageId = task.ChatMessageId,
            EmployeeUserId = task.EmployeeUserId,
            EmployeeName = task.EmployeeName,
            EmployeeDepartment = task.EmployeeDepartment,
            CoordinatorUserId = task.CoordinatorUserId,
            CoordinatorName = task.CoordinatorName,
            Title = task.Title,
            OriginalMessage = task.OriginalMessage,
            Status = task.Status,
            SubmissionDate = task.SubmissionDate,
            LastUpdatedAt = task.LastUpdatedAt,
            CompletedAt = task.CompletedAt,
            IsCompletionMessageSent = task.IsCompletionMessageSent,
            LastNote = task.LastNote
        };

        // Real-Time SignalR Broadcasts
        try
        {
            // 1. Notify Coordinator & all coordination managers
            await _hubContext.Clients.All.SendAsync("OnCoordinationTaskUpdated", summaryDto);

            // 2. If chat message was dispatched, send to employee and coordinator via chat
            if (autoChatMsg != null)
            {
                var chatDto = new ChatMessageDto
                {
                    Id = autoChatMsg.Id,
                    SenderId = autoChatMsg.SenderId,
                    SenderName = autoChatMsg.SenderName,
                    SenderUsername = autoChatMsg.SenderUsername,
                    SenderRole = autoChatMsg.SenderRole,
                    RecipientId = autoChatMsg.RecipientId,
                    RecipientName = autoChatMsg.RecipientName,
                    RecipientRole = autoChatMsg.RecipientRole,
                    MessageText = autoChatMsg.MessageText,
                    MessageType = autoChatMsg.MessageType,
                    SentAt = autoChatMsg.SentAt,
                    CoordinationTaskId = task.Id,
                    TaskNumber = task.TaskNumber,
                    TaskStatus = task.Status
                };

                await _hubContext.Clients.Group($"Employee_{task.EmployeeUserId}").SendAsync("OnNewMessage", chatDto);
                await _hubContext.Clients.Group($"Employee_{userId}").SendAsync("OnNewMessage", chatDto);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR broadcast notification caught exception on status update.");
        }

        return Ok(ApiResponse<CoordinationTaskSummaryDto>.Ok(summaryDto, "تم تحديث حالة المهمة بنجاح."));
    }

    /// <summary>
    /// Add a note to a Coordination Task and dispatch it directly to the employee's chat conversation.
    /// </summary>
    [HttpPost("tasks/{id:int}/note")]
    [ProducesResponseType(typeof(ApiResponse<CoordinationTaskSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddTaskNote(int id, [FromBody] AddCoordinationNoteDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Note))
        {
            return BadRequest(ApiResponse.Fail("نص الملاحظة مطلوب."));
        }

        var task = await _context.CoordinationTasks.FindAsync(id);
        if (task == null)
        {
            return NotFound(ApiResponse.Fail("المهمة غير موجودة."));
        }

        var (userId, fullName, username, role) = GetCurrentUser();
        var noteText = dto.Note.Trim();
        task.LastNote = noteText;
        task.LastUpdatedAt = DateTime.UtcNow;

        var history = new CoordinationTaskHistory
        {
            TaskId = task.Id,
            PreviousStatus = task.Status,
            NewStatus = task.Status,
            ChangedByUserId = userId,
            ChangedByName = fullName,
            Note = noteText,
            Timestamp = DateTime.UtcNow
        };
        await _context.CoordinationTaskHistories.AddAsync(history);

        // Dispatch note as ChatMessage into employee's chat
        var chatMsg = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderId = userId,
            SenderName = fullName,
            SenderUsername = username,
            SenderRole = role,
            RecipientId = task.EmployeeUserId,
            RecipientName = task.EmployeeName,
            RecipientRole = "Employee",
            MessageText = noteText,
            MessageType = MessageTypes.Text,
            Status = "ACTIVE",
            SentAt = DateTime.UtcNow,
            CoordinationTaskId = task.Id,
            IsFromAccountant = false,
            IsReadByAccountant = true,
            IsReadByUser = false
        };
        await _context.ChatMessages.AddAsync(chatMsg);

        await _context.SaveChangesAsync();

        var summaryDto = new CoordinationTaskSummaryDto
        {
            Id = task.Id,
            TaskNumber = task.TaskNumber,
            ChatMessageId = task.ChatMessageId,
            EmployeeUserId = task.EmployeeUserId,
            EmployeeName = task.EmployeeName,
            EmployeeDepartment = task.EmployeeDepartment,
            CoordinatorUserId = task.CoordinatorUserId,
            CoordinatorName = task.CoordinatorName,
            Title = task.Title,
            OriginalMessage = task.OriginalMessage,
            Status = task.Status,
            SubmissionDate = task.SubmissionDate,
            LastUpdatedAt = task.LastUpdatedAt,
            CompletedAt = task.CompletedAt,
            IsCompletionMessageSent = task.IsCompletionMessageSent,
            LastNote = task.LastNote
        };

        // Real-Time SignalR Broadcast
        try
        {
            var chatDto = new ChatMessageDto
            {
                Id = chatMsg.Id,
                SenderId = chatMsg.SenderId,
                SenderName = chatMsg.SenderName,
                SenderUsername = chatMsg.SenderUsername,
                SenderRole = chatMsg.SenderRole,
                RecipientId = chatMsg.RecipientId,
                RecipientName = chatMsg.RecipientName,
                RecipientRole = chatMsg.RecipientRole,
                MessageText = chatMsg.MessageText,
                MessageType = chatMsg.MessageType,
                SentAt = chatMsg.SentAt,
                CoordinationTaskId = task.Id,
                TaskNumber = task.TaskNumber,
                TaskStatus = task.Status
            };

            await _hubContext.Clients.Group($"Employee_{task.EmployeeUserId}").SendAsync("OnNewMessage", chatDto);
            await _hubContext.Clients.Group($"Employee_{userId}").SendAsync("OnNewMessage", chatDto);
            await _hubContext.Clients.All.SendAsync("OnCoordinationTaskUpdated", summaryDto);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR broadcast notification caught exception on note addition.");
        }

        return Ok(ApiResponse<CoordinationTaskSummaryDto>.Ok(summaryDto, "تم إرسال الملاحظة وحفظها بنجاح."));
    }

    /// <summary>
    /// Retrieve list of notifications for the Coordinator.
    /// </summary>
    [HttpGet("notifications")]
    [ProducesResponseType(typeof(ApiResponse<List<CoordinationNotificationDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNotifications()
    {
        var (userId, _, _, _) = GetCurrentUser();

        var notifs = await _context.CoordinationNotifications
            .AsNoTracking()
            .Where(n => n.RecipientUserId == userId || n.RecipientUserId == Guid.Empty)
            .OrderByDescending(n => n.CreatedAt)
            .Take(50)
            .Select(n => new CoordinationNotificationDto
            {
                Id = n.Id,
                RecipientUserId = n.RecipientUserId,
                SenderUserId = n.SenderUserId,
                SenderName = n.SenderName,
                SenderDepartment = n.SenderDepartment,
                TaskId = n.TaskId,
                CoordinatorTaskId = n.CoordinatorTaskId,
                NotificationType = n.NotificationType,
                Title = n.Title,
                MessagePreview = n.MessagePreview,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            })
            .ToListAsync();

        return Ok(ApiResponse<List<CoordinationNotificationDto>>.Ok(notifs));
    }

    /// <summary>
    /// Mark all notifications as read for the Coordinator.
    /// </summary>
    [HttpPost("notifications/mark-read")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkNotificationsRead([FromQuery] int? id)
    {
        var (userId, _, _, _) = GetCurrentUser();

        if (id.HasValue && id.Value > 0)
        {
            await _context.CoordinationNotifications
                .Where(n => n.Id == id.Value && (n.RecipientUserId == userId || n.RecipientUserId == Guid.Empty))
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
        }
        else
        {
            await _context.CoordinationNotifications
                .Where(n => (n.RecipientUserId == userId || n.RecipientUserId == Guid.Empty) && !n.IsRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
        }

        return Ok(ApiResponse.Ok("تم تحديد الإشعارات كمقروءة."));
    }
}
