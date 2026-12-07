using ITManagement.Domain.Exceptions;
using Microsoft.AspNetCore.Identity;

namespace ITManagement.Infrastructure.Identity;

/// <summary>
/// Tiện ích kiểm tra kết quả trả về từ ASP.NET Core Identity.
/// </summary>
internal static class IdentityResultExtensions
{
    /// <summary>Ném <see cref="BusinessRuleException"/> với thông điệp nghiệp vụ nếu thao tác Identity thất bại.</summary>
    public static void EnsureBusinessSucceeded(this IdentityResult result, string message)
    {
        if (!result.Succeeded)
        {
            throw new BusinessRuleException(message);
        }
    }

    /// <summary>Ném <see cref="InvalidOperationException"/> kèm chi tiết lỗi Identity (dùng khi seed khởi tạo).</summary>
    public static void EnsureSeedSucceeded(this IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var details = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Không thể seed tài khoản: {details}");
        }
    }
}
