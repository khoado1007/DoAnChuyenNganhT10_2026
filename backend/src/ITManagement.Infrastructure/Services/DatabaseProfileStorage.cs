using ITManagement.Application.Common.Interfaces;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Kho lưu trữ blob bền vững trong PostgreSQL (<c>profile_file_blobs.Content</c> kiểu <c>bytea</c>).
/// Khắc phục triệt để việc mất tệp khi chạy trên hạ tầng container ổ đĩa tạm (Render Free + Neon),
/// đồng thời đồng bộ giao dịch (ACID) với bảng metadata <c>profile_files</c>.
/// </summary>
internal sealed class DatabaseProfileStorage(AppDbContext db, TimeProvider clock) : IServerProfileStorage
{
    public int MaxPlaintextBytes => ProfileBlobLimits.MaxPlaintextBytes;
    public int MaxCiphertextBytes => ProfileBlobLimits.MaxEncryptedBytes;

    /// <inheritdoc />
    public Task<string> WriteAsync(Guid deviceId, Guid userId, Guid profileId, byte[] bytes, CancellationToken ct) =>
        WriteRawAsync(deviceId, userId, profileId, bytes, MaxPlaintextBytes, ct);

    /// <inheritdoc />
    public async Task<string> WriteRawAsync(
        Guid deviceId,
        Guid userId,
        Guid profileId,
        byte[] bytes,
        int maxAllowedBytes,
        CancellationToken ct)
    {
        ProfileBlobLimits.EnsureWithinLimit(bytes.Length, maxAllowedBytes);

        var key = Guid.NewGuid().ToString("N");
        var blob = new ProfileFileBlob
        {
            StorageKey = key,
            AssetId = deviceId,
            UserId = userId,
            ProfileId = profileId,
            Content = bytes.Length == 0 ? [] : bytes.ToArray(),
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        db.ProfileFileBlobs.Add(blob);
        await db.SaveChangesAsync(ct);
        // Giải phóng thực thể nhị phân khỏi change tracker ngay sau khi lưu để tránh giữ RAM lớn trong scope.
        db.Entry(blob).State = EntityState.Detached;
        return key;
    }

    /// <inheritdoc />
    public Task<byte[]> ReadAsync(Guid deviceId, Guid userId, Guid profileId, string? key, CancellationToken ct) =>
        ReadRawAsync(deviceId, userId, profileId, key, MaxPlaintextBytes, ct);

    /// <inheritdoc />
    public async Task<byte[]> ReadRawAsync(
        Guid deviceId,
        Guid userId,
        Guid profileId,
        string? key,
        int maxAllowedBytes,
        CancellationToken ct)
    {
        var validKey = ProfileBlobLimits.ValidateKey(key);
        var content = await db.ProfileFileBlobs.AsNoTracking()
            .Where(b => b.StorageKey == validKey
                        && b.AssetId == deviceId
                        && b.UserId == userId
                        && b.ProfileId == profileId)
            .Select(b => b.Content)
            .SingleOrDefaultAsync(ct);

        if (content is null)
        {
            throw new SimulationException(
                409,
                "STORAGE_FILE_MISSING",
                "Không tìm thấy nội dung file trong kho lưu trữ. Metadata được giữ để kiểm tra.");
        }

        ProfileBlobLimits.EnsureWithinLimit(content.Length, maxAllowedBytes);
        return content;
    }

    /// <inheritdoc />
    public async Task DeleteIfExistsAsync(Guid deviceId, Guid userId, Guid profileId, string? key, CancellationToken ct = default)
    {
        if (key is null)
        {
            return;
        }

        var validKey = ProfileBlobLimits.ValidateKey(key);
        await db.ProfileFileBlobs
            .Where(b => b.StorageKey == validKey
                        && b.AssetId == deviceId
                        && b.UserId == userId
                        && b.ProfileId == profileId)
            .ExecuteDeleteAsync(ct);
    }

    /// <inheritdoc />
    public async Task PurgeUnreferencedAsync(
        Guid deviceId,
        Guid userId,
        Guid profileId,
        IReadOnlySet<string> referencedKeys,
        CancellationToken ct = default)
    {
        var existingKeys = await db.ProfileFileBlobs.AsNoTracking()
            .Where(b => b.AssetId == deviceId && b.UserId == userId && b.ProfileId == profileId)
            .Select(b => b.StorageKey)
            .ToListAsync(ct);

        var orphanKeys = existingKeys
            .Where(key => !referencedKeys.Contains(key))
            .ToArray();

        if (orphanKeys.Length == 0)
        {
            return;
        }

        await db.ProfileFileBlobs
            .Where(b => b.AssetId == deviceId
                        && b.UserId == userId
                        && b.ProfileId == profileId
                        && orphanKeys.Contains(b.StorageKey))
            .ExecuteDeleteAsync(ct);
    }
}
