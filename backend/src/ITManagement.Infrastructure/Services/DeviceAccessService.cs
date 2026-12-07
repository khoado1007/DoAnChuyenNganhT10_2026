using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using ITManagement.Infrastructure.Services.Simulation;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Quản trị quyền truy cập thiết bị tường minh (<c>device_access_grants</c>) — tách khỏi <see cref="DeviceSessionService"/> theo SRP/ISP.
/// Grant độc lập với bản ghi bàn giao tài sản (assignment).
/// </summary>
public sealed class DeviceAccessService(
    AppDbContext db,
    ICurrentUserService current,
    TimeProvider clock) : IDeviceAccessService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeviceAccessResponse>> AccessAsync(Guid assetId, CancellationToken ct)
    {
        RequireAdmin();

        if (!await db.Assets.AnyAsync(x => x.Id == assetId, ct))
        {
            throw new NotFoundException("Asset", assetId);
        }

        return await (from grant in db.DeviceAccessGrants.AsNoTracking()
                      join user in db.AppUsers.AsNoTracking() on grant.UserId equals user.Id
                      where grant.AssetId == assetId && grant.RevokedAt == null
                      orderby user.Username
                      select new DeviceAccessResponse(user.Id, user.Username, user.FullName))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task SetAccessAsync(Guid assetId, Guid userId, bool grant, CancellationToken ct)
    {
        RequireAdmin();

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Thứ tự khóa thống nhất chống deadlock: asset trước, user sau.
        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        var activeGrant = await db.DeviceAccessGrants.SingleOrDefaultAsync(
            x => x.AssetId == assetId && x.UserId == userId && x.RevokedAt == null,
            ct);

        var now = Now;
        if (grant)
        {
            var user = await db.LockUserAsync(userId, ct);
            if (user is null
                || user.Role != UserRole.Employee
                || user.Status != UserStatus.Active
                || !asset.Status.IsUsableForSession())
            {
                throw SimulationAccessRules.Forbidden("Bạn không có phiên hoặc quyền sử dụng máy này.");
            }

            if (activeGrant is null)
            {
                var added = new DeviceAccessGrant { AssetId = assetId, UserId = userId, GrantedAt = now };
                db.DeviceAccessGrants.Add(added);
                RecordAudit("DeviceAccessGranted", added.Id, now);
            }
        }
        else
        {
            if (activeGrant is not null)
            {
                activeGrant.RevokedAt = now;
                RecordAudit("DeviceAccessRevoked", activeGrant.Id, now);
            }

            // Kết thúc phiên đang mở nhưng giữ nguyên profile/file và các operation chưa rõ kết quả.
            await db.DeviceSessions
                .Where(x => x.AssetId == assetId && x.UserId == userId && x.EndedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private void RequireAdmin()
    {
        if (current.Role != UserRole.Admin)
        {
            throw SimulationAccessRules.Forbidden("Bạn không có phiên hoặc quyền sử dụng máy này.");
        }
    }

    private void RecordAudit(string action, Guid resourceId, DateTime now)
    {
        db.AppAuditEvents.Add(new AppAuditEvent
        {
            ActorId = current.UserId,
            Action = action,
            ResourceId = resourceId,
            CreatedAt = now
        });
    }
}
