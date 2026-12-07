using ITManagement.Application.Contracts.Users;

namespace ITManagement.Application.Contracts.Auth;

/// <summary>Phản hồi sau khi đăng nhập thành công (gồm JWT access token và thông tin tài khoản).</summary>
public sealed record AuthResponse(string AccessToken, UserResponse User);
