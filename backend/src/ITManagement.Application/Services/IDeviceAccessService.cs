using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Application.Services;

/// <summary>
/// Dịch vụ quản trị quyền truy cập thiết bị tường minh cho từng người dùng (ISP — tách khỏi phiên máy).
/// </summary>
public interface IDeviceAccessService
{
    /// <summary>Liệt kê người dùng hiện đang được cấp quyền truy cập thiết bị <paramref name="assetId"/>.</summary>
    Task<IReadOnlyList<DeviceAccessResponse>> AccessAsync(Guid assetId, CancellationToken ct);

    /// <summary>Cấp hoặc thu hồi quyền truy cập thiết bị cho một người dùng.</summary>
    Task SetAccessAsync(Guid assetId, Guid userId, bool grant, CancellationToken ct);
}
