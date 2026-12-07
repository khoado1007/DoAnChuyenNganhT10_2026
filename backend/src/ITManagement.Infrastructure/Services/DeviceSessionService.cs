using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Common.Options;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using ITManagement.Infrastructure.Services.Simulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Quản lý vòng đời phiên làm việc trên máy mô phỏng (tối đa 1 phiên đang hoạt động trên mỗi máy,
/// hạn gốc 8 giờ, ân hạn 60 giây khi trình duyệt gửi tín hiệu rời trang).
/// </summary>
public sealed class DeviceSessionService(
    AppDbContext db,
    ICurrentUserService current,
    TimeProvider clock,
    IOptionsMonitor<SimulationOptions> options) : IDeviceSessionService
{
    private static readonly TimeSpan DefaultSessionLifetime = TimeSpan.FromHours(8);
    private static readonly TimeSpan TabLeaveGracePeriod = TimeSpan.FromMinutes(1);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool UseAgent => options.CurrentValue.UseAgent;

    private static SimulationException Forbidden() =>
        SimulationAccessRules.Forbidden("Bạn không có phiên hoặc quyền sử dụng máy này.");

    private static SimulationException DeviceLocked() =>
        SimulationAccessRules.DeviceLocked("Máy đang bị khóa bởi Quản trị viên. Chỉ tài khoản quản trị mới được đăng nhập.");

    /// <inheritdoc />
    public async Task<IReadOnlyList<MachineResponse>> MachinesAsync(CancellationToken ct)
    {
        if (!UseAgent)
        {
            return await db.Assets.AsNoTracking()
                .Where(a => (a.Type == AssetType.Desktop || a.Type == AssetType.Laptop || a.Type == AssetType.Server)
                            && (a.Status == AssetStatus.Available || a.Status == AssetStatus.Assigned))
                .OrderBy(a => a.AssetCode)
                .Select(a => new MachineResponse(
                    a.Id,
                    a.AssetCode,
                    a.Name,
                    "simulated",
                    a.LockState != MachineLockState.Unlocked))
                .ToListAsync(ct);
        }

        return await (from asset in db.Assets.AsNoTracking()
                      join agent in db.Agents.AsNoTracking() on asset.Id equals agent.AssetId
                      where agent.RevokedAt == null
                            && agent.DisabledAt == null
                            && (asset.Status == AssetStatus.Available || asset.Status == AssetStatus.Assigned)
                      orderby asset.AssetCode
                      select new MachineResponse(
                          asset.Id,
                          asset.AssetCode,
                          asset.Name,
                          agent.Mode,
                          asset.LockState != MachineLockState.Unlocked))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<DeviceSessionResponse> StartAsync(Guid assetId, CancellationToken ct)
    {
        if (!SimulationAccessRules.CanUseMachine(current.Role) || current.UserId is not Guid userId)
        {
            throw Forbidden();
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Giữ nguyên thứ tự khóa với grant/assignment: asset trước, user sau.
        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        var user = await db.LockUserAsync(userId, ct);

        var hasRequiredGrant = !UseAgent || await HasActiveGrantAsync(assetId, userId, ct);
        if (user is null
            || user.Status != UserStatus.Active
            || !SimulationAccessRules.CanUseMachine(user.Role)
            || !asset.Status.IsUsableForSession()
            || (!UseAgent && !asset.IsSimulatable)
            || !hasRequiredGrant)
        {
            throw Forbidden();
        }

        if (asset.IsLocked && user.Role == UserRole.Employee)
        {
            throw DeviceLocked();
        }

        var now = Now;
        var backend = UseAgent ? StorageBackends.Agent : StorageBackends.Server;
        var existing = await db.DeviceSessions.SingleOrDefaultAsync(x => x.AssetId == assetId && x.EndedAt == null, ct);

        if (existing is not null)
        {
            if (await IsSessionStillValidAsync(existing, asset, backend, now, ct))
            {
                throw new SimulationException(409, "DEVICE_SESSION_CONFLICT", "Máy đang có phiên mô phỏng hoạt động.");
            }

            existing.EndedAt = now;
            // Lưu ngay để giải phóng partial unique index trên (AssetId WHERE EndedAt IS NULL) trước khi INSERT phiên mới.
            await db.SaveChangesAsync(ct);
        }

        var profile = await db.LocalProfiles.SingleOrDefaultAsync(
            x => x.AssetId == assetId && x.UserId == userId && x.StorageBackend == backend,
            ct);

        if (profile is null)
        {
            profile = new LocalProfile
            {
                AssetId = assetId,
                UserId = userId,
                MaxFiles = user.FileCountLimit,
                CreatedAt = now,
                StorageBackend = backend
            };
            db.LocalProfiles.Add(profile);
        }

        var session = new DeviceSession
        {
            AssetId = assetId,
            UserId = userId,
            ProfileId = profile.Id,
            SecurityVersion = user.SecurityVersion,
            ExpiresAt = now.Add(DefaultSessionLifetime)
        };

        db.DeviceSessions.Add(session);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new DeviceSessionResponse(
            session.Id,
            asset.Id,
            profile.Id,
            AuthConstants.FormatDomainUsername(user.Username),
            asset.Name,
            session.ExpiresAt);
    }

    /// <inheritdoc />
    public async Task UpdatePageAsync(Guid assetId, Guid sessionId, long sequence, bool leaving, CancellationToken ct)
    {
        if (!SimulationAccessRules.CanUseMachine(current.Role) || current.UserId is not Guid userId)
        {
            throw Forbidden();
        }

        if (sequence <= 0)
        {
            throw new SimulationException(400, "INVALID_SEQUENCE", "Số thứ tự sự kiện tab không hợp lệ.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        if (asset.IsLocked && current.Role == UserRole.Employee)
        {
            throw DeviceLocked();
        }

        var session = await db.DeviceSessions.SingleOrDefaultAsync(
            s => s.Id == sessionId && s.AssetId == assetId && s.UserId == userId && s.EndedAt == null,
            ct);

        var now = Now;
        if (session is null || session.IsExpired(now))
        {
            throw Forbidden();
        }

        // Khi nhấn F5, tín hiệu mở trang mới có thể tới server trước tín hiệu rời trang cũ -> chỉ nhận sequence lớn hơn.
        if (sequence > session.PageSequence)
        {
            session.PageSequence = sequence;
            session.TabClosesAt = leaving ? now.Add(TabLeaveGracePeriod) : null;
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
    }

    /// <inheritdoc />
    public async Task EndAsync(Guid assetId, Guid sessionId, CancellationToken ct)
    {
        if (!SimulationAccessRules.CanUseMachine(current.Role) || current.UserId is not Guid userId)
        {
            throw Forbidden();
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Kiểm tra theo phạm vi người dùng trước để không làm lộ sự tồn tại của máy/phiên khác.
        var ownsSession = await db.DeviceSessions.AnyAsync(
            x => x.Id == sessionId && x.AssetId == assetId && x.UserId == userId,
            ct);

        if (!ownsSession)
        {
            throw Forbidden();
        }

        _ = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        var session = await db.DeviceSessions.SingleAsync(x => x.Id == sessionId, ct);
        if (session.EndedAt is not null)
        {
            throw Forbidden();
        }

        session.EndedAt = Now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private Task<bool> HasActiveGrantAsync(Guid assetId, Guid userId, CancellationToken ct) =>
        db.DeviceAccessGrants.AnyAsync(x => x.AssetId == assetId && x.UserId == userId && x.RevokedAt == null, ct);

    private async Task<bool> IsSessionStillValidAsync(
        DeviceSession existing,
        Asset asset,
        string backend,
        DateTime now,
        CancellationToken ct)
    {
        if (existing.IsExpired(now))
        {
            return false;
        }

        var owner = await db.AppUsers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == existing.UserId, ct);
        if (owner is not { Status: UserStatus.Active }
            || !SimulationAccessRules.CanUseMachine(owner.Role)
            || owner.SecurityVersion != existing.SecurityVersion
            || (asset.IsLocked && owner.Role == UserRole.Employee))
        {
            return false;
        }

        var profileMatches = await db.LocalProfiles.AnyAsync(
            p => p.Id == existing.ProfileId && p.StorageBackend == backend,
            ct);

        if (!profileMatches)
        {
            return false;
        }

        return !UseAgent || await HasActiveGrantAsync(asset.Id, existing.UserId, ct);
    }
}
