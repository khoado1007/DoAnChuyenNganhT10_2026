using ITManagement.Domain.Common;
using ITManagement.Domain.Enums;

namespace ITManagement.Domain.Entities.Asset;

/// <summary>
/// Thiết bị CNTT (máy tính bàn, laptop, máy chủ, máy in...) được quản lý trong hệ thống ITAM.
/// </summary>
public class Asset : BaseEntity
{
    /// <summary>Mã tài sản duy nhất trong hệ thống (ví dụ: <c>PC-001</c>).</summary>
    public string AssetCode { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public AssetType Type { get; set; }
    public AssetStatus Status { get; set; } = AssetStatus.Available;
    public string SerialNumber { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public DateTime? PurchaseDate { get; set; }
    public decimal? PurchasePrice { get; set; }
    public string Location { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;

    /// <summary>Trạng thái khóa bảo mật và mã hóa hai chiều dữ liệu nhân viên trên máy.</summary>
    public MachineLockState LockState { get; set; } = MachineLockState.Unlocked;

    public DateTime? LockedAt { get; set; }
    public Guid? LockedById { get; set; }
    public string? LockReason { get; set; }

    /// <summary>Khóa dữ liệu DEK 256-bit của máy đã được bọc (wrap) bằng khóa chủ máy chủ.</summary>
    public string? WrappedKey { get; set; }

    /// <summary>Cho biết máy đang khóa hoặc đang trong quá trình khóa/mở khóa.</summary>
    public bool IsLocked => LockState != MachineLockState.Unlocked;

    /// <summary>Cho biết thiết bị thuộc nhóm hỗ trợ mô phỏng phiên làm việc (Desktop/Laptop/Server).</summary>
    public bool IsSimulatable => Type.IsSimulatable();

    /// <summary>Lịch sử bàn giao / thu hồi thiết bị.</summary>
    public ICollection<AssetAssignment> Assignments { get; set; } = [];
}
