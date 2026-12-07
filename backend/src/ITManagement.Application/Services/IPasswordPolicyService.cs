using ITManagement.Application.Contracts.Auth;

namespace ITManagement.Application.Services;

/// <summary>
/// Dịch vụ quản lý chu kỳ nhắc và tự động khóa tài khoản Employee khi quá hạn đổi mật khẩu 7 ngày.
/// </summary>
public interface IPasswordPolicyService
{
    /// <summary>Khóa các tài khoản Employee quá hạn đổi mật khẩu (hoặc chỉ một tài khoản khi truyền <paramref name="userId"/>).</summary>
    Task ExpireAsync(Guid? userId, CancellationToken ct);

    /// <summary>Lấy trạng thái nhắc đổi mật khẩu của người dùng hiện tại.</summary>
    Task<PasswordPolicyResponse> GetAsync(CancellationToken ct);

    /// <summary>Ghi nhận người dùng đã bỏ qua thông báo nhắc của ngày <paramref name="day"/>.</summary>
    Task AcknowledgeAsync(int day, CancellationToken ct);
}
