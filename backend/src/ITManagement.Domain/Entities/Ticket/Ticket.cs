using ITManagement.Domain.Common;
using ITManagement.Domain.Enums;

namespace ITManagement.Domain.Entities.Ticket;

/// <summary>
/// Yêu cầu hỗ trợ CNTT (ITSM Ticket).
/// </summary>
public class Ticket : BaseEntity
{
    /// <summary>Mã phiếu duy nhất sinh từ sequence PostgreSQL (ví dụ: <c>TKT-2026-001</c>).</summary>
    public string TicketNumber { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketCategory Category { get; set; }

    /// <summary>Mã người dùng tạo phiếu.</summary>
    public Guid CreatedByUserId { get; set; }

    /// <summary>
    /// Navigation tới người tạo phiếu. Giữ từ khóa <c>new</c> (ẩn <see cref="BaseEntity.CreatedBy"/>)
    /// để bảo toàn ánh xạ EF Core và schema PostgreSQL hiện tại mà không cần migration.
    /// </summary>
    public new User.AppUser CreatedBy { get; set; } = null!;

    /// <summary>Mã kỹ thuật viên được phân công xử lý (tùy chọn).</summary>
    public Guid? AssignedToUserId { get; set; }
    public User.AppUser? AssignedTo { get; set; }

    /// <summary>Mã thiết bị liên quan đến sự cố (tùy chọn).</summary>
    public Guid? AssetId { get; set; }
    public Asset.Asset? Asset { get; set; }

    public DateTime? ResolvedAt { get; set; }
    public string? Resolution { get; set; }

    /// <summary>Lịch sử chuyển trạng thái phiếu.</summary>
    public ICollection<TicketHistory> History { get; set; } = [];

    /// <summary>Danh sách trao đổi và ghi chú nội bộ trên phiếu.</summary>
    public ICollection<TicketComment> Comments { get; set; } = [];
}
