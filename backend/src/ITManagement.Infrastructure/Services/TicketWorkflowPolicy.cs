using System.Collections.Frozen;
using ITManagement.Domain.Entities.Ticket;
using ITManagement.Domain.Enums;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Chính sách quy trình trạng thái và phân quyền xem phiếu hỗ trợ (ITSM Ticket) — tách khỏi <see cref="TicketService"/> theo SRP/OCP.
/// </summary>
internal static class TicketWorkflowPolicy
{
    private static readonly FrozenSet<TicketStatus> SupportedStatuses = new[]
    {
        TicketStatus.Open,
        TicketStatus.InProgress,
        TicketStatus.Resolved,
        TicketStatus.Closed
    }.ToFrozenSet();

    /// <summary>Bảng chuyển trạng thái tuyến tính: Open → InProgress → Resolved → Closed.</summary>
    private static readonly FrozenDictionary<TicketStatus, TicketStatus> ForwardTransitions =
        new Dictionary<TicketStatus, TicketStatus>
        {
            [TicketStatus.Open] = TicketStatus.InProgress,
            [TicketStatus.InProgress] = TicketStatus.Resolved,
            [TicketStatus.Resolved] = TicketStatus.Closed
        }.ToFrozenDictionary();

    private static readonly FrozenDictionary<TicketStatus, string> StatusLabels =
        new Dictionary<TicketStatus, string>
        {
            [TicketStatus.Open] = "Đang mở",
            [TicketStatus.InProgress] = "Đang xử lý",
            [TicketStatus.Resolved] = "Đã xử lý",
            [TicketStatus.Closed] = "Đã đóng"
        }.ToFrozenDictionary();

    /// <summary>Kiểm tra trạng thái nằm trong quy trình đang hỗ trợ.</summary>
    public static bool IsSupported(TicketStatus status) => SupportedStatuses.Contains(status);

    /// <summary>Kiểm tra thao tác mở lại phiếu (từ Đã xử lý về Đang xử lý).</summary>
    public static bool IsReopenTransition(TicketStatus from, TicketStatus to) =>
        from == TicketStatus.Resolved && to == TicketStatus.InProgress;

    /// <summary>Kiểm tra bước chuyển trạng thái hợp lệ (tiến một bước hoặc mở lại từ Resolved).</summary>
    public static bool CanTransition(TicketStatus from, TicketStatus to) =>
        (ForwardTransitions.TryGetValue(from, out var next) && next == to)
        || IsReopenTransition(from, to);

    /// <summary>Lấy nhãn tiếng Việt tương ứng với trạng thái ticket.</summary>
    public static string GetStatusLabel(TicketStatus status) =>
        StatusLabels.TryGetValue(status, out var label) ? label : status.ToString();

    /// <summary>Giới hạn truy vấn danh sách ticket theo vai trò người dùng hiện tại.</summary>
    public static IQueryable<Ticket> ApplyVisibilityScope(IQueryable<Ticket> query, Guid userId, UserRole role) => role switch
    {
        UserRole.Admin => query,
        UserRole.Technician => query.Where(t => t.AssignedToUserId == userId),
        _ => query.Where(t => t.CreatedByUserId == userId)
    };

    /// <summary>Kiểm tra người dùng có quyền xem chi tiết ticket hay không.</summary>
    public static bool CanView(Ticket ticket, Guid userId, UserRole role) => role switch
    {
        UserRole.Admin => true,
        UserRole.Technician => ticket.AssignedToUserId == userId,
        _ => ticket.CreatedByUserId == userId
    };
}
