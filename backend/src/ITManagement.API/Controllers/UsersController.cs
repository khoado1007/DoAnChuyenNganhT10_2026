using ITManagement.API.Responses;
using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Users;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>Quản trị tài khoản nhân viên và kỹ thuật viên (chỉ Admin).</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
[Route("api/users")]
[RequestSizeLimit(8192)]
public sealed class UsersController(IUserService users) : ControllerBase
{
    /// <summary>Liệt kê tài khoản theo từ khóa tìm kiếm và phân trang.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<UserResponse>>>> List(
        [FromQuery] UserQuery query,
        CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<UserResponse>>.Ok(await users.ListAsync(query, ct)));

    /// <summary>Tạo tài khoản Employee/Technician mới kèm hạn mức lưu trữ mặc định.</summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserResponse>>> Create(
        CreateUserRequest request,
        CancellationToken ct) =>
        Ok(ApiResponse<UserResponse>.Ok(await users.CreateAsync(request, ct)));

    /// <summary>Cập nhật thông tin, vai trò hoặc trạng thái hoạt động của tài khoản.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserResponse>>> Update(
        Guid id,
        UpdateUserRequest request,
        CancellationToken ct) =>
        Ok(ApiResponse<UserResponse>.Ok(await users.UpdateAsync(id, request, ct)));

    /// <summary>Đặt lại mật khẩu về giá trị mặc định và bắt đầu lại chu kỳ đổi mật khẩu 7 ngày.</summary>
    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<UserResponse>.Ok(await users.ResetPasswordAsync(id, ct)));
}
