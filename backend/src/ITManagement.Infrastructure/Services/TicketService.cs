using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Tickets;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Ticket;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Domain.Interfaces.Repositories;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Triển khai nghiệp vụ phiếu yêu cầu hỗ trợ (ITSM Ticket):
/// Employee gửi và theo dõi ticket của mình; Admin quản trị/phân công toàn bộ; Technician xử lý ticket được giao.
/// </summary>
public sealed class TicketService(
    AppDbContext db,
    ITicketRepository ticketRepository,
    ICurrentUserService current,
    TimeProvider clock) : ITicketService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private string Actor => current.Username ?? "system";

    /// <inheritdoc />
    public async Task<PagedResult<TicketListItemResponse>> ListAsync(TicketQuery query, CancellationToken ct)
    {
        var (userId, role) = RequireUser();
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var scoped = TicketWorkflowPolicy.ApplyVisibilityScope(db.Tickets.AsNoTracking(), userId, role);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            scoped = scoped.Where(t => t.Title.ToLower().Contains(term) || t.TicketNumber.ToLower().Contains(term));
        }

        if (query.Status.HasValue)
        {
            scoped = scoped.Where(t => t.Status == query.Status.Value);
        }

        if (query.Category.HasValue)
        {
            scoped = scoped.Where(t => t.Category == query.Category.Value);
        }

        if (query.Priority.HasValue)
        {
            scoped = scoped.Where(t => t.Priority == query.Priority.Value);
        }

        if (query.AssetId.HasValue)
        {
            scoped = scoped.Where(t => t.AssetId == query.AssetId.Value);
        }

        var total = await scoped.CountAsync(ct);
        var rows = await scoped
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Category,
                t.Priority,
                t.Status,
                CreatedByName = t.CreatedBy.FullName,
                AssignedToName = t.AssignedTo != null ? t.AssignedTo.FullName : null,
                t.CreatedAt,
                t.UpdatedAt,
                t.AssetId,
                AssetCode = t.Asset != null ? t.Asset.AssetCode : null,
                AssetName = t.Asset != null ? t.Asset.Name : null
            })
            .ToListAsync(ct);

        var items = rows.Select(t => new TicketListItemResponse(
            t.Id,
            t.TicketNumber,
            t.Title,
            t.Category,
            t.Priority,
            t.Status,
            t.CreatedByName,
            t.AssignedToName,
            t.CreatedAt.EnsureUtc(),
            t.UpdatedAt.EnsureUtc(),
            t.AssetId,
            t.AssetCode,
            t.AssetName)).ToList();

        return PagedResult<TicketListItemResponse>.Create(items, page, pageSize, total);
    }

    /// <inheritdoc />
    public async Task<TicketDetailResponse> GetAsync(Guid id, CancellationToken ct)
    {
        var (userId, role) = RequireUser();
        return await BuildDetailAsync(id, userId, role, ct);
    }

    /// <inheritdoc />
    public async Task<TicketDetailResponse> CreateAsync(CreateTicketRequest request, CancellationToken ct)
    {
        var (userId, role) = RequireUser();
        if (role != UserRole.Employee)
        {
            throw Forbidden("Chỉ nhân viên được gửi yêu cầu hỗ trợ.");
        }

        var title = request.Title?.Trim() ?? string.Empty;
        var description = request.Description?.Trim() ?? string.Empty;
        if (title.Length < 5 || description.Length < 10)
        {
            throw Invalid("TICKET_INVALID_CONTENT", "Tiêu đề tối thiểu 5 ký tự và mô tả tối thiểu 10 ký tự.");
        }

        if (!Enum.IsDefined(request.Category) || !Enum.IsDefined(request.Priority))
        {
            throw Invalid("TICKET_INVALID_CATEGORY", "Danh mục hoặc mức ưu tiên không hợp lệ.");
        }

        if (request.AssetId is Guid assetId)
        {
            var linkedAsset = await db.Assets.AsNoTracking()
                .Where(a => a.Id == assetId)
                .Select(a => new { a.Id, a.Status })
                .SingleOrDefaultAsync(ct);

            if (linkedAsset is null)
            {
                throw Invalid("TICKET_INVALID_ASSET", "Thiết bị liên quan không tồn tại.");
            }

            if (linkedAsset.Status is AssetStatus.Retired or AssetStatus.Disabled)
            {
                throw Invalid("TICKET_INVALID_ASSET", "Không thể gắn thiết bị đã ngừng sử dụng hoặc bị vô hiệu hóa vào yêu cầu hỗ trợ.");
            }
        }

        // Tái sử dụng ITicketRepository.GetNextSequenceAsync (sequence PostgreSQL nguyên tử; năm chỉ là tiền tố hiển thị).
        var now = Now;
        var sequence = await ticketRepository.GetNextSequenceAsync(now.Year, ct);
        var ticket = new Ticket
        {
            TicketNumber = $"TKT-{now.Year}-{sequence:D4}",
            Title = title,
            Description = description,
            Category = request.Category,
            Priority = request.Priority,
            Status = TicketStatus.Open,
            CreatedByUserId = userId,
            AssetId = request.AssetId,
            CreatedAt = now
        };

        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(ct);

        return await BuildDetailAsync(ticket.Id, userId, role, ct);
    }

    /// <inheritdoc />
    public async Task<TicketDetailResponse> UpdateStatusAsync(Guid id, UpdateTicketStatusRequest request, CancellationToken ct)
    {
        var (userId, role) = RequireUser();
        if (role is not (UserRole.Admin or UserRole.Technician))
        {
            throw Forbidden("Chỉ quản trị viên hoặc kỹ thuật viên được giao mới được cập nhật trạng thái yêu cầu hỗ trợ.");
        }

        if (!TicketWorkflowPolicy.IsSupported(request.Status))
        {
            throw Invalid("TICKET_STATUS_UNSUPPORTED", "Chỉ hỗ trợ trạng thái Đang mở, Đang xử lý, Đã xử lý và Đã đóng.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ticket = await db.LockTicketAsync(id, ct) ?? throw new NotFoundException("Ticket", id);

        if (role == UserRole.Technician && ticket.AssignedToUserId != userId)
        {
            throw Forbidden("Chỉ kỹ thuật viên được phân công mới có quyền cập nhật ticket này.");
        }

        if (!TicketWorkflowPolicy.CanTransition(ticket.Status, request.Status))
        {
            var fromLabel = TicketWorkflowPolicy.GetStatusLabel(ticket.Status);
            var toLabel = TicketWorkflowPolicy.GetStatusLabel(request.Status);
            throw Invalid("TICKET_STATUS_TRANSITION", $"Không thể chuyển từ {fromLabel} sang {toLabel}.");
        }

        var resolution = request.Resolution?.Trim();
        if (request.Status == TicketStatus.Resolved && string.IsNullOrWhiteSpace(resolution))
        {
            throw Invalid("TICKET_RESOLUTION_REQUIRED", "Vui lòng nhập kết quả xử lý trước khi hoàn tất ticket.");
        }

        var now = Now;
        var isReopen = TicketWorkflowPolicy.IsReopenTransition(ticket.Status, request.Status);
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();

        AddHistory(ticket.Id, ticket.Status, request.Status, note, now);

        ticket.Status = request.Status;
        ticket.UpdatedAt = now;
        ticket.UpdatedBy = Actor;

        if (request.Status == TicketStatus.Resolved)
        {
            ticket.Resolution = resolution;
            ticket.ResolvedAt = now;
        }
        else if (isReopen)
        {
            ticket.ResolvedAt = null;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildDetailAsync(id, userId, role, ct);
    }

    /// <inheritdoc />
    public async Task<TicketDetailResponse> AssignAsync(Guid id, AssignTicketRequest request, CancellationToken ct)
    {
        var (userId, role) = RequireUser();
        if (role != UserRole.Admin)
        {
            throw Forbidden("Chỉ quản trị viên được phân công yêu cầu hỗ trợ.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ticket = await db.LockTicketAsync(id, ct) ?? throw new NotFoundException("Ticket", id);

        if (ticket.Status == TicketStatus.Closed)
        {
            throw Invalid("TICKET_CLOSED", "Yêu cầu hỗ trợ đã đóng; không thể thay đổi phân công.");
        }

        var noteSuffix = string.IsNullOrWhiteSpace(request.Note) ? string.Empty : $" Ghi chú: {request.Note.Trim()}";
        string historyNote;

        if (request.AssignedToUserId.HasValue)
        {
            var technician = await db.AppUsers.AsNoTracking()
                .SingleOrDefaultAsync(u => u.Id == request.AssignedToUserId.Value, ct);

            if (technician is null || technician.Status != UserStatus.Active || technician.Role != UserRole.Technician)
            {
                throw Invalid("TICKET_INVALID_ASSIGNEE", "Kỹ thuật viên không tồn tại hoặc không ở trạng thái hoạt động.");
            }

            ticket.AssignedToUserId = technician.Id;
            historyNote = $"Phân công cho {technician.FullName} ({technician.Username}).{noteSuffix}";
        }
        else
        {
            ticket.AssignedToUserId = null;
            historyNote = $"Hủy phân công.{noteSuffix}";
        }

        var now = Now;
        AddHistory(ticket.Id, ticket.Status, ticket.Status, historyNote, now);

        ticket.UpdatedAt = now;
        ticket.UpdatedBy = Actor;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildDetailAsync(id, userId, role, ct);
    }

    /// <inheritdoc />
    public async Task<TicketCommentResponse> AddCommentAsync(Guid id, AddTicketCommentRequest request, CancellationToken ct)
    {
        var (userId, role) = RequireUser();
        var ticket = await db.Tickets.SingleOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("Ticket", id);

        if (!TicketWorkflowPolicy.CanView(ticket, userId, role))
        {
            throw new NotFoundException("Ticket", id);
        }

        if (ticket.Status == TicketStatus.Closed)
        {
            throw Invalid("TICKET_CLOSED", "Yêu cầu hỗ trợ đã đóng; không thể bình luận thêm.");
        }

        var content = request.Content?.Trim() ?? string.Empty;
        if (content.Length == 0)
        {
            throw Invalid("TICKET_COMMENT_REQUIRED", "Nội dung bình luận không được để trống.");
        }

        if (request.IsInternal && role == UserRole.Employee)
        {
            throw Invalid("TICKET_INTERNAL_FORBIDDEN", "Nhân viên không được tạo ghi chú nội bộ.");
        }

        var now = Now;
        var comment = new TicketComment
        {
            TicketId = id,
            AuthorUsername = Actor,
            Content = content,
            IsInternal = request.IsInternal && role != UserRole.Employee,
            CreatedAt = now
        };

        db.TicketComments.Add(comment);
        ticket.UpdatedAt = now;
        ticket.UpdatedBy = Actor;
        await db.SaveChangesAsync(ct);

        return new TicketCommentResponse(
            comment.Id,
            comment.AuthorUsername,
            comment.Content,
            comment.IsInternal,
            comment.CreatedAt.EnsureUtc());
    }

    /// <inheritdoc />
    public async Task<TicketDetailResponse> ReopenAsync(Guid id, ReopenTicketRequest request, CancellationToken ct)
    {
        var (userId, role) = RequireUser();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ticket = await db.LockTicketAsync(id, ct) ?? throw new NotFoundException("Ticket", id);

        if (!TicketWorkflowPolicy.CanView(ticket, userId, role))
        {
            throw new NotFoundException("Ticket", id);
        }

        if (ticket.Status != TicketStatus.Resolved)
        {
            throw Invalid("TICKET_REOPEN_INVALID", "Chỉ có thể yêu cầu xử lý lại khi ticket đang ở trạng thái Đã xử lý.");
        }

        var now = Now;
        var note = string.IsNullOrWhiteSpace(request.Note)
            ? "Yêu cầu xử lý lại do sự cố chưa dứt điểm."
            : request.Note.Trim();

        AddHistory(ticket.Id, TicketStatus.Resolved, TicketStatus.InProgress, note, now);

        ticket.Status = TicketStatus.InProgress;
        ticket.ResolvedAt = null;
        ticket.UpdatedAt = now;
        ticket.UpdatedBy = Actor;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildDetailAsync(id, userId, role, ct);
    }

    private void AddHistory(Guid ticketId, TicketStatus from, TicketStatus to, string? note, DateTime now)
    {
        db.TicketHistories.Add(new TicketHistory
        {
            TicketId = ticketId,
            FromStatus = from,
            ToStatus = to,
            ChangedByUsername = Actor,
            Note = note,
            ChangedAt = now,
            CreatedAt = now
        });
    }

    private async Task<TicketDetailResponse> BuildDetailAsync(Guid id, Guid userId, UserRole role, CancellationToken ct)
    {
        var ticket = await db.Tickets.AsNoTracking()
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .Include(t => t.Asset)
            .SingleOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("Ticket", id);

        if (!TicketWorkflowPolicy.CanView(ticket, userId, role))
        {
            throw new NotFoundException("Ticket", id);
        }

        var commentsQuery = db.TicketComments.AsNoTracking().Where(c => c.TicketId == id);
        if (role == UserRole.Employee)
        {
            commentsQuery = commentsQuery.Where(c => !c.IsInternal);
        }

        var comments = await commentsQuery
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .ToListAsync(ct);

        var history = await db.TicketHistories.AsNoTracking()
            .Where(h => h.TicketId == id)
            .OrderBy(h => h.ChangedAt)
            .ThenBy(h => h.Id)
            .ToListAsync(ct);

        return new TicketDetailResponse(
            ticket.Id,
            ticket.TicketNumber,
            ticket.Title,
            ticket.Description,
            ticket.Category,
            ticket.Priority,
            ticket.Status,
            ticket.CreatedByUserId,
            ticket.CreatedBy.FullName,
            ticket.AssignedToUserId,
            ticket.AssignedTo?.FullName,
            ticket.CreatedAt.EnsureUtc(),
            ticket.UpdatedAt.EnsureUtc(),
            ticket.ResolvedAt.EnsureUtc(),
            ticket.Resolution,
            comments.Select(c => new TicketCommentResponse(
                c.Id,
                c.AuthorUsername,
                c.Content,
                c.IsInternal,
                c.CreatedAt.EnsureUtc())).ToList(),
            history.Select(h => new TicketHistoryResponse(
                h.FromStatus,
                h.ToStatus,
                h.ChangedByUsername,
                h.Note,
                h.ChangedAt.EnsureUtc())).ToList(),
            ticket.AssetId,
            ticket.Asset?.AssetCode,
            ticket.Asset?.Name);
    }

    private (Guid UserId, UserRole Role) RequireUser()
    {
        if (current.UserId is not Guid userId || current.Role is not UserRole role)
        {
            throw new SimulationException(401, "UNAUTHENTICATED", "Vui lòng đăng nhập.");
        }

        return (userId, role);
    }

    private static SimulationException Forbidden(string message) => new(403, "TICKET_FORBIDDEN", message);
    private static SimulationException Invalid(string code, string message) => new(400, code, message);
}
