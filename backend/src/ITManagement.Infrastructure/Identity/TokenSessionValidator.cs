using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Services;
using ITManagement.Domain.Enums;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Identity;

/// <summary>
/// Kiểm tra quá hạn mật khẩu 7 ngày, trạng thái hoạt động, vai trò và <c>SecurityVersion</c> của tài khoản khi xác thực JWT.
/// Đảm bảo token cũ bị vô hiệu hóa ngay khi đổi/reset mật khẩu, đổi vai trò hoặc khóa tài khoản.
/// </summary>
internal sealed class TokenSessionValidator(
    AppDbContext db,
    IPasswordPolicyService passwordPolicy) : ITokenSessionValidator
{
    /// <inheritdoc />
    public async Task<bool> IsTokenActiveAsync(
        Guid userId,
        int securityVersion,
        string? claimedRole,
        CancellationToken ct = default)
    {
        await passwordPolicy.ExpireAsync(userId, ct);

        var user = await db.AppUsers.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Status, u.SecurityVersion, u.Role })
            .SingleOrDefaultAsync(ct);

        return user is not null
            && user.Status == UserStatus.Active
            && user.SecurityVersion == securityVersion
            && string.Equals(user.Role.ToString(), claimedRole, StringComparison.Ordinal);
    }
}
