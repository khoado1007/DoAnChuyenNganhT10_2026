using ITManagement.Application.Common.Exceptions;
using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Contracts.Auth;
using ITManagement.Application.Services;
using ITManagement.Domain.Entities.User;
using ITManagement.Domain.Enums;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Quản lý chu kỳ nhắc và tự động khóa tài khoản Employee sau 7 ngày chưa đổi mật khẩu mặc định.
/// </summary>
public sealed class PasswordPolicyService(
    AppDbContext db,
    ICurrentUserService current,
    TimeProvider clock) : IPasswordPolicyService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task ExpireAsync(Guid? userId, CancellationToken ct)
    {
        await db.AppUsers
            .Where(AppUser.WithExpiredPassword(Now))
            .Where(u => !userId.HasValue || u.Id == userId.Value)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.Status, UserStatus.Locked)
                .SetProperty(u => u.PasswordExpiredLock, true)
                .SetProperty(u => u.SecurityVersion, u => u.SecurityVersion + 1), ct);
    }

    /// <inheritdoc />
    public async Task<PasswordPolicyResponse> GetAsync(CancellationToken ct)
    {
        var user = await db.AppUsers.AsNoTracking().SingleOrDefaultAsync(u => u.Id == current.UserId, ct);
        if (user is null || user.Status != UserStatus.Active)
        {
            throw new AuthenticationRequiredException("Vui lòng đăng nhập lại.");
        }

        var notice = user.GetPasswordChangeNotice(Now);
        return new PasswordPolicyResponse(notice.Required, notice.Deadline, notice.ReminderDay);
    }

    /// <inheritdoc />
    public async Task AcknowledgeAsync(int day, CancellationToken ct)
    {
        var userId = current.UserId ?? throw new AuthenticationRequiredException("Vui lòng đăng nhập lại.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.LockRequiredUserAsync(userId, ct);

        if (!user.TryAcknowledgePasswordReminder(day, Now))
        {
            throw new AuthenticationRequiredException("Tài khoản đã hết hạn đổi mật khẩu.");
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
