using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Application.Services;

/// <summary>
/// Dịch vụ quản lý vòng đời phiên làm việc trên máy mô phỏng (chọn máy, mở phiên, beacon rời/quay lại trang, đăng xuất).
/// </summary>
public interface IDeviceSessionService
{
    /// <summary>Liệt kê các máy đủ điều kiện hiển thị tại trang chọn máy.</summary>
    Task<IReadOnlyList<MachineResponse>> MachinesAsync(CancellationToken ct);

    /// <summary>Mở (hoặc tiếp nối) phiên làm việc duy nhất cho người dùng hiện tại trên máy.</summary>
    Task<DeviceSessionResponse> StartAsync(Guid assetId, CancellationToken ct);

    /// <summary>Cập nhật tín hiệu rời trang/quay lại trang (ân hạn 60 giây) theo thứ tự <paramref name="sequence"/>.</summary>
    Task UpdatePageAsync(Guid assetId, Guid sessionId, long sequence, bool leaving, CancellationToken ct);

    /// <summary>Kết thúc phiên làm việc hiện tại ngay lập tức (khi bấm Đăng xuất).</summary>
    Task EndAsync(Guid assetId, Guid sessionId, CancellationToken ct);
}
