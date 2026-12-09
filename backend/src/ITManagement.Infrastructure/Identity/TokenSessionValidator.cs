using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Enums;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Identity;

/// <summary>
/// Kiểm tra quá hạn mật khẩu 7 ngày, trạng thái hoạt động, vai trò và <c>SecurityVersion</c> của tài khoản khi xác thực JWT.
/// Chỉ thực thi lệnh ghi khóa quá hạn khi tài khoản thực sự vượt mốc 7 ngày để tối ưu hạn mức ghi trên Neon PostgreSQL.
/// </summary>
internal sealed class TokenSessionValidator(
    AppDbContext db,
    IPasswordPolicyService passwordPolicy,
    TimeProvider clock) : ITokenSessionValidator
{
    private const int PasswordChangePeriodDays = 7;

    /// <inheritdoc />
    public async Task<bool> IsTokenActiveAsync(
        Guid userId,
        int securityVersion,
        string? claimedRole,
        CancellationToken ct = default)
    {
        var user = await db.AppUsers.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Status,
                u.SecurityVersion,
                u.Role,
                u.RequiresPasswordChange,
                u.PasswordFirstLoginAt
            })
            .SingleOrDefaultAsync(ct);

        if (user is null
            || user.Status != UserStatus.Active
            || user.SecurityVersion != securityVersion
            || !string.Equals(user.Role.ToString(), claimedRole, StringComparison.Ordinal))
        {
            return false;
        }

        // Chỉ kích hoạt UPDATE khóa tài khoản khi thực sự đã quá hạn 7 ngày (tránh ghi DB trên mọi request đọc).
        if (user.Role == UserRole.Employee
            && user.RequiresPasswordChange
            && user.PasswordFirstLoginAt is DateTime firstLogin
            && firstLogin.EnsureUtc() <= clock.GetUtcNow().UtcDateTime.AddDays(-PasswordChangePeriodDays))
        {
            await passwordPolicy.ExpireAsync(userId, ct);
            return false;
        }

        return true;
    }
}
