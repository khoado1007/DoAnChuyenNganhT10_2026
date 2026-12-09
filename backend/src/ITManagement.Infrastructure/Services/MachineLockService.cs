using System.Security.Cryptography;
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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Khóa và mở khóa bảo mật máy trạm: kết thúc ngay mọi phiên Employee, chặn đăng nhập Employee (<c>423 DEVICE_LOCKED</c>),
/// và mã hóa/giải mã hai chiều (AES-256-GCM) toàn bộ tệp của Employee trên máy theo máy trạng thái 3 pha
/// (<c>Unlocked → Locking → Locked</c> và <c>Locked → Unlocking → Unlocked</c>) có khả năng tự phục hồi nếu gián đoạn.
/// </summary>
public sealed class MachineLockService(
    AppDbContext db,
    ICurrentUserService current,
    IMachineCrypto crypto,
    IServerProfileStorage storage,
    IAuditRecorder auditRecorder,
    TimeProvider clock,
    IOptionsMonitor<SimulationOptions> options) : IMachineLockService
{
    private sealed record ProfileTarget(Guid Id, Guid UserId);

    private sealed record BlobTransformSpec(
        bool Encrypting,
        MachineLockState ExpectedTransitionState,
        int MaxInputBytes,
        int MaxOutputBytes,
        string ConflictMessage);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool UseAgent => options.CurrentValue.UseAgent;

    /// <inheritdoc />
    public async Task<MachineLockResponse> GetAsync(Guid assetId, CancellationToken ct)
    {
        RequireAdmin();
        var asset = await db.Assets.AsNoTracking().SingleOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new NotFoundException("Asset", assetId);

        return await BuildResponseAsync(asset, ct);
    }

    /// <inheritdoc />
    public async Task<MachineLockResponse> LockAsync(Guid assetId, LockMachineRequest request, CancellationToken ct)
    {
        var adminId = RequireAdmin();
        var (alreadyLocked, existingAsset, wrappedKey) = await BeginLockPhaseAsync(assetId, adminId, request.Reason, ct);
        if (alreadyLocked)
        {
            return await BuildResponseAsync(existingAsset, ct);
        }

        // Pha 2 (ngoài transaction lớn): mã hóa từng blob độc lập, đánh dấu cờ Encrypted từng nhóm để tự tiếp tục khi restart.
        if (!UseAgent)
        {
            var profiles = await (from p in db.LocalProfiles.AsNoTracking()
                                  join u in db.AppUsers.AsNoTracking() on p.UserId equals u.Id
                                  where p.AssetId == assetId
                                        && p.StorageBackend == StorageBackends.Server
                                        && u.Role == UserRole.Employee
                                  select new ProfileTarget(p.Id, p.UserId))
                .ToListAsync(ct);

            var spec = new BlobTransformSpec(
                Encrypting: true,
                ExpectedTransitionState: MachineLockState.Locking,
                MaxInputBytes: storage.MaxPlaintextBytes,
                MaxOutputBytes: storage.MaxCiphertextBytes,
                ConflictMessage: "Trạng thái khóa của máy đã thay đổi trong lúc mã hóa.");

            await TransformProfilesWithDekAsync(assetId, wrappedKey, profiles, spec, ct);
        }

        // Pha 3: chốt trạng thái Locked và ghi nhật ký kiểm toán.
        return await CompleteLockPhaseAsync(assetId, adminId, ct);
    }

    /// <inheritdoc />
    public async Task<MachineLockResponse> UnlockAsync(Guid assetId, CancellationToken ct)
    {
        var adminId = RequireAdmin();
        var (alreadyUnlocked, existingAsset, wrappedKey) = await BeginUnlockPhaseAsync(assetId, ct);
        if (alreadyUnlocked)
        {
            return await BuildResponseAsync(existingAsset, ct);
        }

        // Pha 2: giải mã toàn bộ blob Employee còn mang cờ Encrypted về đúng từng byte ban đầu.
        if (!UseAgent)
        {
            var profiles = await db.LocalProfiles.AsNoTracking()
                .Where(p => p.AssetId == assetId
                            && p.StorageBackend == StorageBackends.Server
                            && db.ProfileFiles.Any(f => f.ProfileId == p.Id && f.Encrypted && f.StorageKey != null))
                .Select(p => new ProfileTarget(p.Id, p.UserId))
                .ToListAsync(ct);

            if (profiles.Count > 0)
            {
                var spec = new BlobTransformSpec(
                    Encrypting: false,
                    ExpectedTransitionState: MachineLockState.Unlocking,
                    MaxInputBytes: storage.MaxCiphertextBytes,
                    MaxOutputBytes: storage.MaxPlaintextBytes,
                    ConflictMessage: "Trạng thái khóa của máy đã thay đổi trong lúc giải mã.");

                await TransformProfilesWithDekAsync(assetId, wrappedKey, profiles, spec, ct);
            }
        }

        // Pha 3: xóa khóa bọc, đưa máy về Unlocked và ghi nhật ký kiểm toán.
        return await CompleteUnlockPhaseAsync(assetId, adminId, ct);
    }

    private Guid RequireAdmin()
    {
        if (current.Role != UserRole.Admin || current.UserId is not Guid adminId)
        {
            throw new UnauthorizedException("Chỉ Quản trị viên mới có quyền khóa hoặc mở khóa máy.");
        }

        return adminId;
    }

    private async Task<(bool AlreadyLocked, Asset Asset, string? WrappedKey)> BeginLockPhaseAsync(
        Guid assetId,
        Guid adminId,
        string? reason,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        if (!UseAgent && !asset.IsSimulatable)
        {
            throw new BusinessRuleException("Chỉ hỗ trợ khóa máy trạm, laptop hoặc máy chủ.");
        }

        if (asset.LockState == MachineLockState.Unlocking)
        {
            throw new SimulationException(
                409,
                "MACHINE_LOCK_TRANSITION",
                "Máy đang trong quá trình mở khóa; vui lòng hoàn tất mở khóa trước.");
        }

        // Gỡ ngay toàn bộ phiên Employee đang mở; giữ nguyên phiên quản trị (Admin/Technician) nếu có.
        var now = Now;
        var employeeIds = db.AppUsers.Where(u => u.Role == UserRole.Employee).Select(u => u.Id);
        await db.DeviceSessions
            .Where(s => s.AssetId == assetId && s.EndedAt == null && employeeIds.Contains(s.UserId))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), ct);

        if (asset.LockState == MachineLockState.Locked)
        {
            await tx.CommitAsync(ct);
            return (true, asset, asset.WrappedKey);
        }

        if (asset.LockState == MachineLockState.Unlocked)
        {
            asset.LockState = MachineLockState.Locking;
            asset.LockedAt = now;
            asset.LockedById = adminId;
            asset.LockReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            asset.WrappedKey = UseAgent ? null : CreateAndZeroDek(assetId);
            asset.UpdatedAt = now;
        }
        else if (!UseAgent && string.IsNullOrWhiteSpace(asset.WrappedKey))
        {
            asset.WrappedKey = CreateAndZeroDek(assetId);
            asset.UpdatedAt = now;
        }

        var wrappedKey = asset.WrappedKey;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (false, asset, wrappedKey);
    }

    private async Task<(bool AlreadyUnlocked, Asset Asset, string? WrappedKey)> BeginUnlockPhaseAsync(
        Guid assetId,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        if (asset.LockState == MachineLockState.Unlocked)
        {
            await tx.CommitAsync(ct);
            return (true, asset, null);
        }

        asset.LockState = MachineLockState.Unlocking;
        asset.UpdatedAt = Now;
        var wrappedKey = asset.WrappedKey;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (false, asset, wrappedKey);
    }

    private string CreateAndZeroDek(Guid assetId)
    {
        var (dek, envelope) = crypto.CreateEnvelopeKey(assetId);
        CryptographicOperations.ZeroMemory(dek);
        return envelope;
    }

    /// <summary>
    /// Vòng lặp chuyển đổi blob dùng chung cho cả hai chiều mã hóa (<c>Encrypting = true</c>) và giải mã (<c>Encrypting = false</c>).
    /// Giải phóng bộ đệm khóa/plaintext bằng <see cref="CryptographicOperations.ZeroMemory"/> sau khi xử lý.
    /// </summary>
    private async Task TransformProfilesWithDekAsync(
        Guid assetId,
        string? wrappedKey,
        IReadOnlyList<ProfileTarget> profiles,
        BlobTransformSpec spec,
        CancellationToken ct)
    {
        var dek = crypto.UnwrapEnvelopeKey(wrappedKey, assetId);
        try
        {
            foreach (var profile in profiles)
            {
                await TransformSingleProfileAsync(assetId, profile, dek, spec, ct);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(dek);
        }
    }

    private async Task TransformSingleProfileAsync(
        Guid assetId,
        ProfileTarget profile,
        byte[] dek,
        BlobTransformSpec spec,
        CancellationToken ct)
    {
        var sourceEncryptedFlag = !spec.Encrypting;
        var targetFiles = await db.ProfileFiles.AsNoTracking()
            .Where(f => f.ProfileId == profile.Id && f.Encrypted == sourceEncryptedFlag && f.StorageKey != null)
            .ToListAsync(ct);

        // Nhóm theo StorageKey để các bản sao dùng chung blob bất biến cùng chuyển sang blob mới nhất quán.
        foreach (var group in targetFiles.GroupBy(f => f.StorageKey!))
        {
            ct.ThrowIfCancellationRequested();
            var oldKey = group.Key;
            var newKey = await RewriteBlobAsync(assetId, profile, dek, oldKey, spec, ct);

            var conflict = false;
            await using (var fileTx = await db.Database.BeginTransactionAsync(ct))
            {
                var currentAsset = await db.LockAssetNoTrackingAsync(assetId, ct)
                    ?? throw new NotFoundException("Asset", assetId);

                if (currentAsset.LockState != spec.ExpectedTransitionState)
                {
                    conflict = true;
                }
                else
                {
                    var ids = group.Select(f => f.Id).ToArray();
                    await db.ProfileFiles
                        .Where(f => f.ProfileId == profile.Id
                                    && ids.Contains(f.Id)
                                    && f.Encrypted == sourceEncryptedFlag
                                    && f.StorageKey == oldKey)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(x => x.StorageKey, newKey)
                            .SetProperty(x => x.Encrypted, spec.Encrypting), ct);

                    await fileTx.CommitAsync(ct);
                }
            }

            if (conflict)
            {
                await storage.DeleteIfExistsAsync(assetId, profile.UserId, profile.Id, newKey, CancellationToken.None);
                throw new SimulationException(409, "MACHINE_LOCK_CONFLICT", spec.ConflictMessage);
            }

            if (!await db.ProfileFiles.AnyAsync(f => f.ProfileId == profile.Id && f.StorageKey == oldKey, ct))
            {
                await storage.DeleteIfExistsAsync(assetId, profile.UserId, profile.Id, oldKey, ct);
            }
        }

        // Dọn các blob không còn được bản ghi metadata nào trong hồ sơ tham chiếu.
        var referenced = (await db.ProfileFiles.AsNoTracking()
            .Where(f => f.ProfileId == profile.Id && f.StorageKey != null)
            .Select(f => f.StorageKey!)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        await storage.PurgeUnreferencedAsync(assetId, profile.UserId, profile.Id, referenced, ct);
    }

    private async Task<string> RewriteBlobAsync(
        Guid assetId,
        ProfileTarget profile,
        byte[] dek,
        string sourceKey,
        BlobTransformSpec spec,
        CancellationToken ct)
    {
        var inputBytes = await storage.ReadRawAsync(assetId, profile.UserId, profile.Id, sourceKey, spec.MaxInputBytes, ct);

        if (spec.Encrypting)
        {
            byte[] ciphertext;
            try
            {
                ciphertext = crypto.Encrypt(dek, assetId, profile.Id, inputBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(inputBytes);
            }

            return await storage.WriteRawAsync(assetId, profile.UserId, profile.Id, ciphertext, spec.MaxOutputBytes, ct);
        }

        var plaintext = crypto.Decrypt(dek, assetId, profile.Id, inputBytes);
        try
        {
            return await storage.WriteRawAsync(assetId, profile.UserId, profile.Id, plaintext, spec.MaxOutputBytes, ct);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private async Task<MachineLockResponse> CompleteLockPhaseAsync(Guid assetId, Guid adminId, CancellationToken ct)
    {
        await using var finalTx = await db.Database.BeginTransactionAsync(ct);
        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        await db.Entry(asset).ReloadAsync(ct);

        if (asset.LockState == MachineLockState.Locking)
        {
            var now = Now;
            asset.LockState = MachineLockState.Locked;
            asset.UpdatedAt = now;
            auditRecorder.Record(
                adminId,
                AuditActions.MachineLocked,
                assetId,
                $"{asset.AssetCode} · {asset.Name}",
                asset.LockReason,
                now);
            await db.SaveChangesAsync(ct);
        }

        await finalTx.CommitAsync(ct);
        return await BuildResponseAsync(asset, ct);
    }

    private async Task<MachineLockResponse> CompleteUnlockPhaseAsync(Guid assetId, Guid adminId, CancellationToken ct)
    {
        await using var finalTx = await db.Database.BeginTransactionAsync(ct);
        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        await db.Entry(asset).ReloadAsync(ct);

        if (asset.LockState == MachineLockState.Unlocking)
        {
            var now = Now;
            var previousReason = asset.LockReason;
            asset.LockState = MachineLockState.Unlocked;
            asset.LockedAt = null;
            asset.LockedById = null;
            asset.LockReason = null;
            asset.WrappedKey = null;
            asset.UpdatedAt = now;
            auditRecorder.Record(
                adminId,
                AuditActions.MachineUnlocked,
                assetId,
                $"{asset.AssetCode} · {asset.Name}",
                string.IsNullOrWhiteSpace(previousReason) ? null : $"Gỡ khóa (lý do trước: {previousReason})",
                now);
            await db.SaveChangesAsync(ct);
        }

        await finalTx.CommitAsync(ct);
        return await BuildResponseAsync(asset, ct);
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
                                    select f.Id)
            .CountAsync(ct);

        return new MachineLockResponse(
            asset.Id,
            asset.LockState.ToString(),
            asset.IsLocked,
            asset.LockedAt.EnsureUtc(),
            asset.LockedById,
            lockedByName,
            asset.LockReason,
            encryptedCount);
    }
}
