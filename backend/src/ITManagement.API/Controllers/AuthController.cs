using ITManagement.API.Responses;
using ITManagement.Application.Contracts.Auth;
using ITManagement.Application.Contracts.Users;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ITManagement.API.Controllers;

/// <summary>Xác thực đăng nhập, tra cứu tài khoản hiện tại, đổi mật khẩu và chu kỳ nhắc đổi mật khẩu 7 ngày.</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService auth, IPasswordPolicyService passwords) : ControllerBase
{
    /// <summary>Lấy trạng thái bắt buộc/nhắc đổi mật khẩu 7 ngày của nhân viên hiện tại.</summary>
    [Authorize(Roles = "Employee")]
    [HttpGet("password-policy")]
    public async Task<IActionResult> PasswordPolicy(CancellationToken ct) =>
        Ok(ApiResponse<PasswordPolicyResponse>.Ok(await passwords.GetAsync(ct)));

    /// <summary>Xác nhận nhân viên đã xem/bỏ qua thông báo nhắc đổi mật khẩu của mốc ngày hiện tại.</summary>
    [Authorize(Roles = "Employee")]
    [HttpPost("password-reminder")]
    [RequestSizeLimit(1024)]
    public async Task<IActionResult> PasswordReminder(PasswordReminderRequest request, CancellationToken ct)
    {
        await passwords.AcknowledgeAsync(request.Day, ct);
        return Ok(ApiResponse<object>.Ok(new { acknowledged = true }));
    }

    /// <summary>Xác thực thông tin đăng nhập và phát hành JWT access token (giới hạn tần suất theo IP).</summary>
    [AllowAnonymous]
    [EnableRateLimiting("auth-login")]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login(LoginRequest request, CancellationToken ct) =>
        Ok(ApiResponse<AuthResponse>.Ok(await auth.LoginAsync(request, ct)));

    /// <summary>Lấy thông tin tài khoản của người dùng đang đăng nhập.</summary>
    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<UserResponse>>> Me(CancellationToken ct) =>
        Ok(ApiResponse<UserResponse>.Ok(await auth.GetCurrentUserAsync(ct)));

    /// <summary>Đổi mật khẩu cho người dùng hiện tại (Admin, Technician, Employee) và vô hiệu hóa toàn bộ token/phiên cũ.</summary>
    [Authorize]
    [HttpPost("change-password")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(request, ct);
        return Ok(ApiResponse<object>.Ok(new { changed = true }));
    }
}
