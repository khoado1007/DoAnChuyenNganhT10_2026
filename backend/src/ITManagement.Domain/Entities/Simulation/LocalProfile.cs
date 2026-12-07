using ITManagement.Domain.Common;

namespace ITManagement.Domain.Entities.Simulation;

/// <summary>
/// Hồ sơ làm việc cục bộ của một người dùng trên một máy cụ thể.
/// </summary>
public sealed class LocalProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid AssetId { get; set; }

    /// <summary>Hạn mức số tệp cục bộ của hồ sơ (mặc định 10).</summary>
    public int MaxFiles { get; set; } = 10;

    /// <summary>Số tệp đang hoạt động (không tính tệp trong Thùng rác) thuộc hồ sơ này.</summary>
    public int UsedFiles { get; set; }

    /// <summary>Đánh dấu hồ sơ đã được khởi tạo thư mục và sẵn sàng sử dụng.</summary>
    public bool Ready { get; set; }

    /// <summary>Kho lưu trữ thực tế của hồ sơ (<see cref="StorageBackends.Server"/> hoặc <see cref="StorageBackends.Agent"/>).</summary>
    public string StorageBackend { get; set; } = StorageBackends.Agent;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
