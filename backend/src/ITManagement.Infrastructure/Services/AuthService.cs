using ITManagement.Application.Common.Exceptions;
using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Contracts.Auth;
using ITManagement.Application.Contracts.Users;
using ITManagement.Application.Services;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Domain.Interfaces.Repositories;
using ITManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Dịch vụ đăng nhập (hỗ trợ cả <c>username</c> và <c>COMPANY\username</c>),
/// truy vấn người dùng hiện tại và đổi mật khẩu nhân viên.
/// </summary>
public sealed class AuthService(
    UserManager<IdentityUser> userManager,
    IUserRepository users,
    IJwtService jwt,
    ICurrentUserService currentUser,
    AppDbContext db,
    IPasswordPolicyService passwords,
    IDeviceSessionTerminator sessionTerminator,
    TimeProvider clock) : IAuthService
{
    private const string AllowedDomainName = "COMPANY";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not Guid id)
        {
            throw new AuthenticationRequiredException("Vui lòng đăng nhập.");
        }

        if (request.NewPassword != request.ConfirmPassword)
        {
            throw new BusinessRuleException("Mật khẩu nhập lại không khớp.");
        }

        if (request.NewPassword == request.CurrentPassword)
        {
            throw new BusinessRuleException("Mật khẩu mới phải khác mật khẩu hiện tại.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var user = await db.LockUserAsync(id, ct);
        if (user is null || user.Status != UserStatus.Active)
        {
            throw new AuthenticationRequiredException("Phiên đăng nhập không còn hợp lệ.");
        }

        var identity = await userManager.FindByIdAsync(user.IdentityUserId)
            ?? throw new AuthenticationRequiredException("Phiên đăng nhập không còn hợp lệ.");

        var result = await userManager.ChangePasswordAsync(identity, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            var message = result.Errors.Any(e => e.Code == "PasswordMismatch")
                ? "Mật khẩu hiện tại không đúng."
                : "Mật khẩu mới không hợp lệ. Dùng ít nhất 8 ký tự, có chữ thường và chữ số.";
            throw new BusinessRuleException(message);
        }

        if (user.Role == UserRole.Employee)
        {
            user.CompletePasswordChange();
        }

        var now = Now;
        user.SecurityVersion++;
        user.UpdatedAt = now;

        // Đóng toàn bộ phiên máy đang mở sau khi đổi mật khẩu để buộc xác thực lại.
        await sessionTerminator.TerminateForUserAsync(user.Id, now, ct);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <inheritdoc />
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var login = ParseLoginUsername(request.Username);

        var identity = await userManager.FindByNameAsync(login);
        if (identity is null)
        {
            throw InvalidCredentials();
        }

        var known = await users.GetByIdentityIdAsync(identity.Id, ct) ?? throw InvalidCredentials();
        var isAdmin = known.Role == UserRole.Admin;

        // Mô phỏng cơ chế Windows/Linux: khóa tạm thời khi nhập sai liên tiếp đối với Employee/Technician;
        // tài khoản Admin miễn khóa tài khoản để chống DoS quản trị gốc và được bảo vệ bằng Rate Limit theo IP.
        if (!isAdmin && await userManager.IsLockedOutAsync(identity))
        {
            throw AccountTemporarilyLocked(identity.LockoutEnd);
        }

        if (!await userManager.CheckPasswordAsync(identity, request.Password))
        {
            if (!isAdmin)
            {
                await userManager.AccessFailedAsync(identity);
                if (await userManager.IsLockedOutAsync(identity))
                {
                    throw AccountTemporarilyLocked(identity.LockoutEnd);
                }
            }

            throw InvalidCredentials();
        }

        // Đánh giá khóa quá hạn 7 ngày trước khi cấp token mới.
        await passwords.ExpireAsync(known.Id, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.LockRequiredUserAsync(known.Id, ct);
        await db.Entry(user).ReloadAsync(ct);
        await db.Entry(identity).ReloadAsync(ct);

        if (!await userManager.CheckPasswordAsync(identity, request.Password) || user.Status != UserStatus.Active)
        {
            throw InvalidCredentials();
        }

        if (!isAdmin && identity.AccessFailedCount > 0)
        {
            await userManager.ResetAccessFailedCountAsync(identity);
        }

        user.RecordPasswordLogin(Now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var token = jwt.GenerateAccessToken(
            user.Id,
            user.Username,
            user.Role.ToString(),
            user.Email,
            user.SecurityVersion);

        return new AuthResponse(token, UserResponse.From(user));
    }

    /// <inheritdoc />
    public async Task<UserResponse> GetCurrentUserAsync(CancellationToken ct = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not Guid id)
        {
            throw new AuthenticationRequiredException("Vui lòng đăng nhập.");
        }

        var user = await users.GetByIdAsync(id, ct);
        if (user is null || user.Status != UserStatus.Active)
        {
            throw new AuthenticationRequiredException("Phiên đăng nhập không còn hợp lệ.");
        }

        return UserResponse.From(user);
    }

    private static string ParseLoginUsername(string rawUsername)
    {
        var login = rawUsername.Trim();
        var separator = login.IndexOf('\\');
        if (separator < 0)
        {
            return login;
        }

        // Domain ID là bí danh của Identity hiện có; từ chối tên miền khác COMPANY hoặc nhiều dấu '\'.
        if (!login[..separator].Equals(AllowedDomainName, StringComparison.OrdinalIgnoreCase))
        {
            throw InvalidCredentials();
        }

        var account = login[(separator + 1)..];
        if (account.Length == 0 || account.Contains('\\'))
        {
            throw InvalidCredentials();
        }

        return account;
    }

    private static AuthenticationRequiredException InvalidCredentials() =>
        new("Tên đăng nhập hoặc mật khẩu không hợp lệ.");

    private AuthenticationRequiredException AccountTemporarilyLocked(DateTimeOffset? lockoutEnd)
    {
        var remainingMinutes = lockoutEnd.HasValue
            ? Math.Max(1, (int)Math.Ceiling((lockoutEnd.Value.UtcDateTime - Now).TotalMinutes))
            : 5;
        return new($"Tài khoản tạm thời bị khóa do nhập sai mật khẩu quá nhiều lần. Vui lòng thử lại sau {remainingMinutes} phút.");
    }
}
