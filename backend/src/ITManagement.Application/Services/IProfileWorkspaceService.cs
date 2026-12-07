using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Application.Services;

/// <summary>
/// Dịch vụ không gian làm việc hồ sơ máy cho người dùng đang đăng nhập phiên thiết bị (ISP).
/// </summary>
public interface IProfileWorkspaceService
{
    /// <summary>Lấy ảnh chụp danh sách tệp và hạn mức hiện tại của hồ sơ trong phiên.</summary>
    Task<ProfileSnapshot> GetProfileSnapshotAsync(Guid assetId, Guid sessionId, CancellationToken ct);

    /// <summary>Lấy bảng chỉ đọc danh sách tệp và lịch sử thay đổi của toàn bộ người dùng đã dùng máy.</summary>
    Task<MachineFileDetails> GetMachineFileDetailsAsync(Guid assetId, Guid sessionId, int filesPage, int historyPage, CancellationToken ct);

    /// <summary>Thực thi một thao tác tệp (có hỗ trợ idempotency theo <c>RequestId</c> và bảo vệ quota).</summary>
    Task<ProfileSnapshot> ExecuteOperationAsync(Guid assetId, Guid sessionId, FileActionRequest request, CancellationToken ct);
}
