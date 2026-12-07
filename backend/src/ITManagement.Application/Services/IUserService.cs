using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Users;

namespace ITManagement.Application.Services;

/// <summary>Dịch vụ quản trị tài khoản người dùng (Admin).</summary>
public interface IUserService
{
    /// <summary>Đặt lại mật khẩu tài khoản về mật khẩu mặc định và khởi động lại chu kỳ đổi mật khẩu 7 ngày.</summary>
    Task<UserResponse> ResetPasswordAsync(Guid id, CancellationToken ct);

    /// <summary>Liệt kê tài khoản theo bộ lọc tìm kiếm, vai trò, trạng thái và phân trang.</summary>
    Task<PagedResult<UserResponse>> ListAsync(UserQuery query, CancellationToken ct);

    /// <summary>Tạo tài khoản mới kèm hạn mức lưu trữ và bắt buộc đổi mật khẩu nếu là Employee.</summary>
    Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken ct);

    /// <summary>Cập nhật thông tin, vai trò hoặc trạng thái (có kiểm tra tài sản/ticket đang hoạt động khi khóa).</summary>
    Task<UserResponse> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken ct);
}
