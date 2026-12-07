using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Application.Services;

/// <summary>
/// Dịch vụ khóa/mở khóa bảo mật máy kèm mã hóa hai chiều AES-256-GCM toàn bộ dữ liệu Employee trên máy.
/// </summary>
public interface IMachineLockService
{
    /// <summary>Lấy trạng thái khóa bảo mật và số tệp đang được mã hóa của thiết bị.</summary>
    Task<MachineLockResponse> GetAsync(Guid assetId, CancellationToken ct);

    /// <summary>Khóa máy, đóng mọi phiên Employee và mã hóa toàn bộ blob Employee trên máy (hỗ trợ tự phục hồi nếu gián đoạn).</summary>
    Task<MachineLockResponse> LockAsync(Guid assetId, LockMachineRequest request, CancellationToken ct);

    /// <summary>Giải mã khôi phục từng byte tệp Employee và mở khóa cho phép đăng nhập trở lại.</summary>
    Task<MachineLockResponse> UnlockAsync(Guid assetId, CancellationToken ct);
}
