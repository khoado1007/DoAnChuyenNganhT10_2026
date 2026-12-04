using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ITManagement.Infrastructure.Services;

/// <summary>Grant độc lập với assignment; phiên mô phỏng không phải Windows logon.</summary>
public sealed class DeviceSessionService(AppDbContext db, ICurrentUserService current, TimeProvider clock, IConfiguration configuration)
    : IDeviceSessionService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool UseAgent => configuration.GetValue<bool>("Simulation:UseAgent");
    private static SimulationException Forbidden() => new(403, "DEVICE_ACCESS_DENIED", "Bạn không có phiên hoặc quyền sử dụng máy này.");
    private static SimulationException DeviceLocked() => new(423, "DEVICE_LOCKED", "Máy đang bị khóa bởi Quản trị viên. Chỉ tài khoản quản trị mới được đăng nhập.");
    private static bool CanUseMachine(UserRole? role) => role is UserRole.Employee or UserRole.Admin or UserRole.Technician;
    private void RequireAdmin()
    {
        if (current.Role != UserRole.Admin) throw Forbidden();
    }
    private async Task<Asset> LockAsset(Guid id, CancellationToken ct) =>
        await db.Assets.FromSqlInterpolated($"SELECT * FROM assets WHERE \"Id\" = {id} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Asset", id);

    public async Task<IReadOnlyList<MachineResponse>> MachinesAsync(CancellationToken ct)
    {
        if (!UseAgent) return await db.Assets.AsNoTracking()
            .Where(a => (a.Type == AssetType.Desktop || a.Type == AssetType.Laptop || a.Type == AssetType.Server)
                && (a.Status == AssetStatus.Available || a.Status == AssetStatus.Assigned))
            .OrderBy(a => a.AssetCode).Select(a => new MachineResponse(a.Id, a.AssetCode, a.Name, "simulated", a.LockState != MachineLockState.Unlocked)).ToListAsync(ct);
        return await (from asset in db.Assets.AsNoTracking()
               join agent in db.Agents.AsNoTracking() on asset.Id equals agent.AssetId
               where agent.RevokedAt == null && agent.DisabledAt == null
                   && (asset.Status == AssetStatus.Available || asset.Status == AssetStatus.Assigned)
               orderby asset.AssetCode
               select new MachineResponse(asset.Id, asset.AssetCode, asset.Name, agent.Mode, asset.LockState != MachineLockState.Unlocked)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<DeviceAccessResponse>> AccessAsync(Guid assetId, CancellationToken ct)
    {
        RequireAdmin();
        if (!await db.Assets.AnyAsync(x => x.Id == assetId, ct)) throw new NotFoundException("Asset", assetId);
        return await (from grant in db.DeviceAccessGrants.AsNoTracking()
                      join user in db.AppUsers.AsNoTracking() on grant.UserId equals user.Id
                      where grant.AssetId == assetId && grant.RevokedAt == null
                      orderby user.Username
                      select new DeviceAccessResponse(user.Id, user.Username, user.FullName)).ToListAsync(ct);
    }

    public async Task SetAccessAsync(Guid assetId, Guid userId, bool grant, CancellationToken ct)
    {
        RequireAdmin();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var asset = await LockAsset(assetId, ct);
        var active = await db.DeviceAccessGrants.SingleOrDefaultAsync(x => x.AssetId == assetId && x.UserId == userId && x.RevokedAt == null, ct);
        if (grant)
        {
            var user = await db.AppUsers.FromSqlInterpolated($"SELECT * FROM app_users WHERE \"Id\" = {userId} FOR UPDATE").SingleOrDefaultAsync(ct);
            if (user is null || user.Role != UserRole.Employee || user.Status != UserStatus.Active
                || asset.Status is not (AssetStatus.Available or AssetStatus.Assigned)) throw Forbidden();
            if (active is null)
            {
                var added = new DeviceAccessGrant { AssetId = assetId, UserId = userId, GrantedAt = Now };
                db.DeviceAccessGrants.Add(added);
                Audit("DeviceAccessGranted", added.Id);
            }
        }
        else
        {
            if (active is not null) { active.RevokedAt = Now; Audit("DeviceAccessRevoked", active.Id); }
            // Kết thúc phiên nhưng giữ profile/file và operation chưa rõ kết quả.
            await db.DeviceSessions.Where(x => x.AssetId == assetId && x.UserId == userId && x.EndedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, Now), ct);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<DeviceSessionResponse> StartAsync(Guid assetId, CancellationToken ct)
    {
        if (!CanUseMachine(current.Role) || current.UserId is not Guid userId) throw Forbidden();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Cùng lock order với grant/assignment: asset trước, user sau.
        var asset = await LockAsset(assetId, ct);
        var user = await db.AppUsers.FromSqlInterpolated($"SELECT * FROM app_users WHERE \"Id\" = {userId} FOR UPDATE").SingleOrDefaultAsync(ct);
        if (user is null || user.Status != UserStatus.Active || !CanUseMachine(user.Role)
            || asset.Status is not (AssetStatus.Available or AssetStatus.Assigned)
            || (!UseAgent && asset.Type is not (AssetType.Desktop or AssetType.Laptop or AssetType.Server))
            || (UseAgent && !await db.DeviceAccessGrants.AnyAsync(x => x.AssetId == assetId && x.UserId == userId && x.RevokedAt == null, ct))) throw Forbidden();
        if (asset.IsLocked && user.Role == UserRole.Employee) throw DeviceLocked();
        var existing = await db.DeviceSessions.SingleOrDefaultAsync(x => x.AssetId == assetId && x.EndedAt == null, ct);
        var backend = UseAgent ? "Agent" : "Server";
        if (existing is not null)
        {
            var owner = await db.AppUsers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == existing.UserId, ct);
            if (!existing.IsExpired(Now) && owner is { Status: UserStatus.Active } && CanUseMachine(owner.Role)
                && !(asset.IsLocked && owner.Role == UserRole.Employee)
                && await db.LocalProfiles.AnyAsync(p => p.Id == existing.ProfileId && p.StorageBackend == backend, ct)
                && owner.SecurityVersion == existing.SecurityVersion
                && (!UseAgent || await db.DeviceAccessGrants.AnyAsync(x => x.AssetId == assetId && x.UserId == existing.UserId && x.RevokedAt == null, ct)))
                throw new SimulationException(409, "DEVICE_SESSION_CONFLICT", "Máy đang có phiên mô phỏng hoạt động.");
            existing.EndedAt = Now;
            // Giải phóng partial unique index trước INSERT phiên mới.
            await db.SaveChangesAsync(ct);
        }
        var profile = await db.LocalProfiles.SingleOrDefaultAsync(x => x.AssetId == assetId && x.UserId == userId && x.StorageBackend == backend, ct);
        if (profile is null)
        {
            profile = new LocalProfile { AssetId = assetId, UserId = userId, MaxFiles = user.FileCountLimit, CreatedAt = Now, StorageBackend = backend };
            db.LocalProfiles.Add(profile);
        }
        var session = new DeviceSession { AssetId = assetId, UserId = userId, ProfileId = profile.Id,
            SecurityVersion = user.SecurityVersion, ExpiresAt = Now.AddHours(8) };
        db.DeviceSessions.Add(session);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(session.Id, asset.Id, profile.Id, "COMPANY\\" + user.Username, asset.Name, session.ExpiresAt);
    }

    public async Task UpdatePageAsync(Guid assetId, Guid sessionId, long sequence, bool leaving, CancellationToken ct)
    {
        if (!CanUseMachine(current.Role) || current.UserId is not Guid userId) throw Forbidden();
        if (sequence <= 0) throw new SimulationException(400, "INVALID_SEQUENCE", "Số thứ tự sự kiện tab không hợp lệ.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var asset = await LockAsset(assetId, ct);
        if (asset.IsLocked && current.Role == UserRole.Employee) throw DeviceLocked();
        var session = await db.DeviceSessions.SingleOrDefaultAsync(s => s.Id == sessionId
            && s.AssetId == assetId && s.UserId == userId && s.EndedAt == null, ct);
        var now = Now;
        if (session is null || session.IsExpired(now)) throw Forbidden();
        // F5 có thể gửi tín hiệu mở trang mới trước khi tín hiệu rời trang cũ tới server.
        if (sequence > session.PageSequence)
        {
            session.PageSequence = sequence;
            session.TabClosesAt = leaving ? now.AddMinutes(1) : null;
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task EndAsync(Guid assetId, Guid sessionId, CancellationToken ct)
    {
        if (!CanUseMachine(current.Role) || current.UserId is not Guid userId) throw Forbidden();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Tra cứu scoped trước để không tiết lộ sự tồn tại của máy khác.
        if (!await db.DeviceSessions.AnyAsync(x => x.Id == sessionId && x.AssetId == assetId && x.UserId == userId, ct)) throw Forbidden();
        await LockAsset(assetId, ct);
        var session = await db.DeviceSessions.SingleAsync(x => x.Id == sessionId, ct);
        if (session.EndedAt != null) throw Forbidden();
        session.EndedAt = Now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private void Audit(string action, Guid resourceId) => db.AppAuditEvents.Add(new AppAuditEvent
        { ActorId = current.UserId, Action = action, ResourceId = resourceId, CreatedAt = Now });
}
