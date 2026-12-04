using System.Security.Cryptography;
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

/// <summary>
/// Khóa và mở khóa máy trạm: kết thúc ngay phiên nhân viên, chặn đăng nhập nhân viên (423 DEVICE_LOCKED),
/// và mã hóa/giải mã hai chiều (AES-256-GCM) toàn bộ dữ liệu file của nhân viên trên máy với khả năng tiếp tục khi gián đoạn.
/// </summary>
public sealed class MachineLockService(
    AppDbContext db,
    ICurrentUserService current,
    MachineCrypto crypto,
    TimeProvider clock,
    IConfiguration configuration) : IMachineLockService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool UseAgent => configuration.GetValue<bool>("Simulation:UseAgent");

    private Guid RequireAdmin()
    {
        if (current.Role != UserRole.Admin || current.UserId is not Guid adminId)
            throw new UnauthorizedException("Chỉ Quản trị viên mới có quyền khóa hoặc mở khóa máy.");
        return adminId;
    }

    private Task<Asset?> LockAssetRowAsync(Guid assetId, CancellationToken ct) =>
        db.Assets.FromSqlInterpolated($"SELECT * FROM assets WHERE \"Id\" = {assetId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    public async Task<MachineLockResponse> GetAsync(Guid assetId, CancellationToken ct)
    {
        RequireAdmin();
        var asset = await db.Assets.AsNoTracking().SingleOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new NotFoundException("Asset", assetId);
        return await BuildResponseAsync(asset, ct);
    }

    public async Task<MachineLockResponse> LockAsync(Guid assetId, LockMachineRequest request, CancellationToken ct)
    {
        var adminId = RequireAdmin();
        var storage = new ServerProfileStorage(configuration);
        string? wrappedKey;

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var asset = await LockAssetRowAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
            if (!UseAgent && asset.Type is not (AssetType.Desktop or AssetType.Laptop or AssetType.Server))
                throw new BusinessRuleException("Chỉ hỗ trợ khóa máy trạm, laptop hoặc máy chủ.");
            if (asset.LockState == MachineLockState.Unlocking)
                throw new SimulationException(409, "MACHINE_LOCK_TRANSITION", "Máy đang trong quá trình mở khóa; vui lòng hoàn tất mở khóa trước.");

            // Gỡ toàn bộ nhân viên khỏi máy ngay lập tức; giữ nguyên phiên quản trị nếu có.
            var employeeIds = db.AppUsers.Where(u => u.Role == UserRole.Employee).Select(u => u.Id);
            await db.DeviceSessions
                .Where(s => s.AssetId == assetId && s.EndedAt == null && employeeIds.Contains(s.UserId))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, Now), ct);

            if (asset.LockState == MachineLockState.Locked)
            {
                await tx.CommitAsync(ct);
                return await BuildResponseAsync(asset, ct);
            }

            if (asset.LockState == MachineLockState.Unlocked)
            {
                asset.LockState = MachineLockState.Locking;
                asset.LockedAt = Now;
                asset.LockedById = adminId;
                asset.LockReason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
                if (!UseAgent)
                {
                    var (dek, envelope) = crypto.CreateEnvelopeKey(assetId);
                    CryptographicOperations.ZeroMemory(dek);
                    asset.WrappedKey = envelope;
                }
                else
                {
                    asset.WrappedKey = null;
                }
                asset.UpdatedAt = Now;
            }
            else if (!UseAgent && string.IsNullOrWhiteSpace(asset.WrappedKey))
            {
                var (dek, envelope) = crypto.CreateEnvelopeKey(assetId);
                CryptographicOperations.ZeroMemory(dek);
                asset.WrappedKey = envelope;
                asset.UpdatedAt = Now;
            }

            wrappedKey = asset.WrappedKey;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        if (!UseAgent)
        {
            var dek = crypto.UnwrapEnvelopeKey(wrappedKey, assetId);
            try
            {
                var profiles = await (from p in db.LocalProfiles.AsNoTracking()
                                      join u in db.AppUsers.AsNoTracking() on p.UserId equals u.Id
                                      where p.AssetId == assetId && p.StorageBackend == "Server" && u.Role == UserRole.Employee
                                      select new { p.Id, p.UserId }).ToListAsync(ct);

                foreach (var profile in profiles)
                {
                    var pending = await db.ProfileFiles.AsNoTracking()
                        .Where(f => f.ProfileId == profile.Id && !f.Encrypted && f.StorageKey != null)
                        .ToListAsync(ct);

                    foreach (var group in pending.GroupBy(f => f.StorageKey!))
                    {
                        ct.ThrowIfCancellationRequested();
                        var oldKey = group.Key;
                        var plain = await storage.ReadRawAsync(assetId, profile.UserId, profile.Id, oldKey, ServerProfileStorage.MaxBytes, ct);
                        byte[] cipher;
                        try
                        {
                            cipher = MachineCrypto.EncryptBlob(dek, assetId, profile.Id, plain);
                        }
                        finally
                        {
                            CryptographicOperations.ZeroMemory(plain);
                        }

                        var newKey = await storage.WriteRawAsync(assetId, profile.UserId, profile.Id, cipher, ServerProfileStorage.MaxEncryptedBytes, ct);

                        await using (var fileTx = await db.Database.BeginTransactionAsync(ct))
                        {
                            var check = await db.Assets.FromSqlInterpolated($"SELECT * FROM assets WHERE \"Id\" = {assetId} FOR UPDATE")
                                .AsNoTracking().SingleAsync(ct);
                            if (check.LockState != MachineLockState.Locking)
                            {
                                storage.DeleteIfExists(assetId, profile.UserId, profile.Id, newKey);
                                throw new SimulationException(409, "MACHINE_LOCK_CONFLICT", "Trạng thái khóa của máy đã thay đổi trong lúc mã hóa.");
                            }

                            var ids = group.Select(f => f.Id).ToArray();
                            await db.ProfileFiles
                                .Where(f => f.ProfileId == profile.Id && ids.Contains(f.Id) && !f.Encrypted && f.StorageKey == oldKey)
                                .ExecuteUpdateAsync(s => s.SetProperty(x => x.StorageKey, newKey).SetProperty(x => x.Encrypted, true), ct);
                            await fileTx.CommitAsync(ct);
                        }

                        if (!await db.ProfileFiles.AnyAsync(f => f.ProfileId == profile.Id && f.StorageKey == oldKey, ct))
                            storage.DeleteIfExists(assetId, profile.UserId, profile.Id, oldKey);
                    }

                    var referenced = (await db.ProfileFiles.AsNoTracking()
                        .Where(f => f.ProfileId == profile.Id && f.StorageKey != null)
                        .Select(f => f.StorageKey!)
                        .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    storage.PurgeUnreferenced(assetId, profile.UserId, profile.Id, referenced);
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(dek);
            }
        }

        await using var finalTx = await db.Database.BeginTransactionAsync(ct);
        var lockedAsset = await LockAssetRowAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        await db.Entry(lockedAsset).ReloadAsync(ct);
        if (lockedAsset.LockState == MachineLockState.Locking)
        {
            lockedAsset.LockState = MachineLockState.Locked;
            lockedAsset.UpdatedAt = Now;
            db.AppAuditEvents.Add(new AppAuditEvent
            {
                ActorId = adminId,
                Action = "MachineLocked",
                ResourceId = assetId,
                CreatedAt = Now
            });
            await db.SaveChangesAsync(ct);
        }
        await finalTx.CommitAsync(ct);
        return await BuildResponseAsync(lockedAsset, ct);
    }

    public async Task<MachineLockResponse> UnlockAsync(Guid assetId, CancellationToken ct)
    {
        var adminId = RequireAdmin();
        var storage = new ServerProfileStorage(configuration);
        string? wrappedKey;

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var asset = await LockAssetRowAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
            if (asset.LockState == MachineLockState.Unlocked)
            {
                await tx.CommitAsync(ct);
                return await BuildResponseAsync(asset, ct);
            }

            asset.LockState = MachineLockState.Unlocking;
            asset.UpdatedAt = Now;
            wrappedKey = asset.WrappedKey;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        if (!UseAgent)
        {
            var profiles = await (from p in db.LocalProfiles.AsNoTracking()
                                  where p.AssetId == assetId && p.StorageBackend == "Server"
                                      && db.ProfileFiles.Any(f => f.ProfileId == p.Id && f.Encrypted && f.StorageKey != null)
                                  select new { p.Id, p.UserId }).ToListAsync(ct);

            if (profiles.Count > 0)
            {
                var dek = crypto.UnwrapEnvelopeKey(wrappedKey, assetId);
                try
                {
                    foreach (var profile in profiles)
                    {
                        var encryptedFiles = await db.ProfileFiles.AsNoTracking()
                            .Where(f => f.ProfileId == profile.Id && f.Encrypted && f.StorageKey != null)
                            .ToListAsync(ct);

                        foreach (var group in encryptedFiles.GroupBy(f => f.StorageKey!))
                        {
                            ct.ThrowIfCancellationRequested();
                            var oldKey = group.Key;
                            var cipher = await storage.ReadRawAsync(assetId, profile.UserId, profile.Id, oldKey, ServerProfileStorage.MaxEncryptedBytes, ct);
                            var plain = MachineCrypto.DecryptBlob(dek, assetId, profile.Id, cipher);
                            string newKey;
                            try
                            {
                                newKey = await storage.WriteRawAsync(assetId, profile.UserId, profile.Id, plain, ServerProfileStorage.MaxBytes, ct);
                            }
                            finally
                            {
                                CryptographicOperations.ZeroMemory(plain);
                            }

                            await using (var fileTx = await db.Database.BeginTransactionAsync(ct))
                            {
                                var check = await db.Assets.FromSqlInterpolated($"SELECT * FROM assets WHERE \"Id\" = {assetId} FOR UPDATE")
                                    .AsNoTracking().SingleAsync(ct);
                                if (check.LockState != MachineLockState.Unlocking)
                                {
                                    storage.DeleteIfExists(assetId, profile.UserId, profile.Id, newKey);
                                    throw new SimulationException(409, "MACHINE_LOCK_CONFLICT", "Trạng thái khóa của máy đã thay đổi trong lúc giải mã.");
                                }

                                var ids = group.Select(f => f.Id).ToArray();
                                await db.ProfileFiles
                                    .Where(f => f.ProfileId == profile.Id && ids.Contains(f.Id) && f.Encrypted && f.StorageKey == oldKey)
                                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.StorageKey, newKey).SetProperty(x => x.Encrypted, false), ct);
                                await fileTx.CommitAsync(ct);
                            }

                            if (!await db.ProfileFiles.AnyAsync(f => f.ProfileId == profile.Id && f.StorageKey == oldKey, ct))
                                storage.DeleteIfExists(assetId, profile.UserId, profile.Id, oldKey);
                        }

                        var referenced = (await db.ProfileFiles.AsNoTracking()
                            .Where(f => f.ProfileId == profile.Id && f.StorageKey != null)
                            .Select(f => f.StorageKey!)
                            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                        storage.PurgeUnreferenced(assetId, profile.UserId, profile.Id, referenced);
                    }
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(dek);
                }
            }
        }

        await using var finalTx = await db.Database.BeginTransactionAsync(ct);
        var unlockedAsset = await LockAssetRowAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        await db.Entry(unlockedAsset).ReloadAsync(ct);
        if (unlockedAsset.LockState == MachineLockState.Unlocking)
        {
            unlockedAsset.LockState = MachineLockState.Unlocked;
            unlockedAsset.LockedAt = null;
            unlockedAsset.LockedById = null;
            unlockedAsset.LockReason = null;
            unlockedAsset.WrappedKey = null;
            unlockedAsset.UpdatedAt = Now;
            db.AppAuditEvents.Add(new AppAuditEvent
            {
                ActorId = adminId,
                Action = "MachineUnlocked",
                ResourceId = assetId,
                CreatedAt = Now
            });
            await db.SaveChangesAsync(ct);
        }
        await finalTx.CommitAsync(ct);
        return await BuildResponseAsync(unlockedAsset, ct);
    }

    private async Task<MachineLockResponse> BuildResponseAsync(Asset asset, CancellationToken ct)
    {
        string? lockedByName = null;
        if (asset.LockedById is Guid actorId)
        {
            lockedByName = await db.AppUsers.AsNoTracking()
                .Where(u => u.Id == actorId)
                .Select(u => u.FullName)
                .SingleOrDefaultAsync(ct);
        }

        var encryptedCount = await (from f in db.ProfileFiles.AsNoTracking()
                                    join p in db.LocalProfiles.AsNoTracking() on f.ProfileId equals p.Id
                                    where p.AssetId == asset.Id && f.Encrypted
                                    select f.Id).CountAsync(ct);

        return new MachineLockResponse(
            asset.Id,
            asset.LockState.ToString(),
            asset.IsLocked,
            asset.LockedAt.HasValue ? DateTime.SpecifyKind(asset.LockedAt.Value, DateTimeKind.Utc) : null,
            asset.LockedById,
            lockedByName,
            asset.LockReason,
            encryptedCount);
    }
}
