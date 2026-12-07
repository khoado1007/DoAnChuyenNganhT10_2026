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
    TimeProvider clock) : IAuthService
{
    private const string AllowedDomainName = "COMPANY";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not Guid id || currentUser.Role != UserRole.Employee)
        {
            throw new AuthenticationRequiredException("Vui lòng đăng nhập tài khoản nhân viên.");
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
        if (user is null || user.Status != UserStatus.Active || user.Role != UserRole.Employee)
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

        user.CompletePasswordChange();
        user.SecurityVersion++;
        user.UpdatedAt = Now;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <inheritdoc />
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var login = ParseLoginUsername(request.Username);

        var identity = await userManager.FindByNameAsync(login);
        if (identity is null
            || !await userManager.CheckPasswordAsync(identity, request.Password)
            || await userManager.IsLockedOutAsync(identity))
        {
            throw InvalidCredentials();
        }

        var known = await users.GetByIdentityIdAsync(identity.Id, ct) ?? throw InvalidCredentials();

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
}
