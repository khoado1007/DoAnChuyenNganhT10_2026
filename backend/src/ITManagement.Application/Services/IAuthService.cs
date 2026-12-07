using ITManagement.Application.Contracts.Auth;
using ITManagement.Application.Contracts.Users;

namespace ITManagement.Application.Services;

/// <summary>Dịch vụ xác thực, lấy hồ sơ phiên hiện tại và đổi mật khẩu.</summary>
public interface IAuthService
{
    /// <summary>Xác thực thông tin đăng nhập và cấp JWT access token.</summary>
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>Lấy thông tin tài khoản của người dùng hiện đang đăng nhập.</summary>
    Task<UserResponse> GetCurrentUserAsync(CancellationToken ct = default);

    /// <summary>Đổi mật khẩu cho người dùng hiện tại, tăng <c>SecurityVersion</c> và kết thúc phiên máy đang mở.</summary>
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default);
}
