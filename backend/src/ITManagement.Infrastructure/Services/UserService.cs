using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Users;
using ITManagement.Application.Services;
using ITManagement.Domain.Entities.Storage;
using ITManagement.Domain.Entities.User;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Identity;
using ITManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Dịch vụ quản trị tài khoản người dùng (tạo, liệt kê, cập nhật, đặt lại mật khẩu) kèm kiểm tra ràng buộc nghiệp vụ.
/// </summary>
public sealed class UserService(
    AppDbContext db,
    UserManager<IdentityUser> identities,
    TimeProvider? clock = null) : IUserService
{
    private const string DefaultPassword = "12345Az@";
    private const string InvalidIdentityMessage =
        "Thông tin tài khoản không hợp lệ hoặc đã được sử dụng. Kiểm tra tên đăng nhập, email và mật khẩu (ít nhất 8 ký tự, có chữ số).";

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task<UserResponse> ResetPasswordAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var user = await db.LockUserAsync(id, ct) ?? throw new NotFoundException("User", id);
        if (user.Role == UserRole.Admin)
        {
            throw new BusinessRuleException("Không reset tài khoản Admin tại đây.");
        }

        var identity = await identities.FindByIdAsync(user.IdentityUserId)
            ?? throw new NotFoundException("Identity", id);

        var resetToken = await identities.GeneratePasswordResetTokenAsync(identity);
        (await identities.ResetPasswordAsync(identity, resetToken, DefaultPassword))
            .EnsureBusinessSucceeded(InvalidIdentityMessage);

        user.BeginPasswordChangeCycle();
        user.SecurityVersion++;
        user.UpdatedAt = Now;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return UserResponse.From(user);
    }

    /// <inheritdoc />
    public async Task<PagedResult<UserResponse>> ListAsync(UserQuery query, CancellationToken ct)
    {
        var rows = db.AppUsers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLowerInvariant();
            rows = rows.Where(u =>
                u.Username.ToLower().Contains(search)
                || u.FullName.ToLower().Contains(search)
                || u.Email.ToLower().Contains(search));
        }

        var count = await rows.CountAsync(ct);
        var page = await rows
            .OrderBy(u => u.Username)
            .ThenBy(u => u.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return PagedResult<UserResponse>.Create(page.Select(UserResponse.From), query.Page, query.PageSize, count);
    }

    /// <inheritdoc />
    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        EnsureManageableRole(request.Role);
        ct.ThrowIfCancellationRequested();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var identity = new IdentityUser
            {
                UserName = request.Username.Trim(),
                Email = request.Email.Trim().ToLowerInvariant(),
                EmailConfirmed = true
            };

            (await identities.CreateAsync(identity, request.Password ?? DefaultPassword))
                .EnsureBusinessSucceeded(InvalidIdentityMessage);
            (await identities.AddToRoleAsync(identity, request.Role.ToString()))
                .EnsureBusinessSucceeded(InvalidIdentityMessage);

            var user = new AppUser
            {
                IdentityUserId = identity.Id,
                Username = identity.UserName!,
                Email = identity.Email!,
                FullName = request.FullName.Trim(),
                Department = request.Department?.Trim() ?? string.Empty,
                Role = request.Role,
                Status = UserStatus.Active
            };
            user.BeginPasswordChangeCycle();
            user.StorageQuota = new StorageQuota { UserId = user.Id };

            db.AppUsers.Add(user);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return UserResponse.From(user);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw DuplicateAccountError();
        }
    }

    /// <inheritdoc />
    public async Task<UserResponse> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken ct)
    {
        EnsureManageableRole(request.Role);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.LockUserAsync(id, ct) ?? throw new NotFoundException("User", id);

        if (user.Role == UserRole.Admin)
        {
            throw new BusinessRuleException("Không chỉnh sửa tài khoản quản trị bootstrap trong chức năng này.");
        }

        await EnsureCanChangeRoleOrStatusAsync(user, request, ct);

        var identity = await identities.FindByIdAsync(user.IdentityUserId)
            ?? throw new NotFoundException("Identity", id);

        try
        {
            var now = Now;
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            await SyncIdentityAccountAsync(identity, user.Role, request.Role, normalizedEmail);

            if (user.Status != request.Status || user.Role != request.Role)
            {
                user.SecurityVersion++;
                if (request.Status != UserStatus.Active)
                {
                    await TerminateActiveSessionsAsync(user.Id, now, ct);
                }
            }

            user.Email = normalizedEmail;
            user.FullName = request.FullName.Trim();
            user.Department = request.Department?.Trim() ?? string.Empty;
            user.Role = request.Role;
            user.SetAccountStatus(request.Status);
            user.UpdatedAt = now;

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return UserResponse.From(user);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw DuplicateAccountError();
        }
    }

    private async Task EnsureCanChangeRoleOrStatusAsync(AppUser user, UpdateUserRequest request, CancellationToken ct)
    {
        // Chặn ngừng hoạt động hoặc chuyển vai trò nhân viên khi vẫn đang giữ thiết bị bàn giao.
        if (request.Status == UserStatus.Inactive || (user.Role == UserRole.Employee && request.Role != UserRole.Employee))
        {
            var heldCodes = await (from a in db.AssetAssignments.AsNoTracking()
                                   join asset in db.Assets.AsNoTracking() on a.AssetId equals asset.Id
                                   where a.UserId == user.Id && a.Status == AssignmentStatus.Active
                                   orderby asset.AssetCode
                                   select asset.AssetCode)
                .ToListAsync(ct);

            if (heldCodes.Count > 0)
            {
                throw new BusinessRuleException(
                    $"Nhân viên đang giữ thiết bị ({string.Join(", ", heldCodes)}). Vui lòng hoàn trả hoặc thu hồi tài sản trước.");
            }
        }

        // Chặn khóa/đổi vai trò kỹ thuật viên khi vẫn còn ticket Open/InProgress được phân công.
        if (user.Role == UserRole.Technician && (request.Status != UserStatus.Active || request.Role != UserRole.Technician))
        {
            var activeTickets = await db.Tickets.AsNoTracking()
                .Where(t => t.AssignedToUserId == user.Id
                            && (t.Status == TicketStatus.Open || t.Status == TicketStatus.InProgress))
                .OrderBy(t => t.TicketNumber)
                .Select(t => t.TicketNumber)
                .ToListAsync(ct);

            if (activeTickets.Count > 0)
            {
                throw new BusinessRuleException(
                    $"Kỹ thuật viên đang phụ trách ticket chưa hoàn tất ({string.Join(", ", activeTickets)}). Vui lòng chuyển giao hoặc gỡ phân công trước.");
            }
        }
    }

    private async Task SyncIdentityAccountAsync(IdentityUser identity, UserRole currentRole, UserRole nextRole, string email)
    {
        if (identity.Email != email)
        {
            (await identities.SetEmailAsync(identity, email))
                .EnsureBusinessSucceeded(InvalidIdentityMessage);
        }

        if (currentRole != nextRole)
        {
            var existingRoles = await identities.GetRolesAsync(identity);
            (await identities.RemoveFromRolesAsync(identity, existingRoles))
                .EnsureBusinessSucceeded(InvalidIdentityMessage);
            (await identities.AddToRoleAsync(identity, nextRole.ToString()))
                .EnsureBusinessSucceeded(InvalidIdentityMessage);
        }
    }

    private Task TerminateActiveSessionsAsync(Guid userId, DateTime now, CancellationToken ct) =>
        db.DeviceSessions
            .Where(s => s.UserId == userId && s.EndedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), ct);

    private static void EnsureManageableRole(UserRole role)
    {
        if (role is not (UserRole.Employee or UserRole.Technician))
        {
            throw new BusinessRuleException("Chỉ tạo hoặc chỉnh sửa vai trò Nhân viên/Kỹ thuật viên tại đây.");
        }
    }

    private static BusinessRuleException DuplicateAccountError() =>
        new("Tên đăng nhập hoặc email đã được sử dụng.");
}
