namespace ITManagement.Application.Common.Interfaces;

/// <summary>
/// Abstraction tập trung việc đóng các phiên làm việc máy trạm (<c>DeviceSession</c>) đang hoạt động
/// khi tài khoản đổi mật khẩu, bị reset/khóa hoặc bị thu hồi thiết bị (SRP + DIP).
/// </summary>
public interface IDeviceSessionTerminator
{
    /// <summary>Đóng toàn bộ phiên máy đang mở của người dùng <paramref name="userId"/> tại thời điểm <paramref name="endedAt"/>.</summary>
    Task TerminateForUserAsync(Guid userId, DateTime endedAt, CancellationToken ct = default);

    /// <summary>Đóng các phiên đang mở của người dùng <paramref name="userId"/> trên đúng thiết bị <paramref name="assetId"/>.</summary>
    Task TerminateForUserOnAssetAsync(Guid userId, Guid assetId, DateTime endedAt, CancellationToken ct = default);
}
