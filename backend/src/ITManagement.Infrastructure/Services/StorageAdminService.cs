using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Files;
using ITManagement.Application.Services;
using ITManagement.Domain.Entities.Storage;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.FileStorage;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Dịch vụ quản trị hạn mức dung lượng lưu trữ cá nhân và đối soát/dọn dẹp blob mồ côi dành cho Admin.
/// </summary>
public sealed class StorageAdminService(
    AppDbContext db,
    IFileStorageService storage,
    ICurrentUserService current,
    TimeProvider? clock = null) : IStorageAdminService
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private static string CanonicalKey(string key) => key.Replace('\\', '/').ToLowerInvariant();

    private static QuotaResponse ToResponse(StorageQuota quota, string username) =>
        new(quota.UserId, username, quota.QuotaBytes, quota.UsedBytes, quota.AvailableBytes);

    /// <inheritdoc />
    public async Task<PagedResult<QuotaResponse>> ListAsync(QuotaQuery query, CancellationToken ct)
    {
        var quotas = db.StorageQuotas.AsNoTracking().Where(q => !q.IsDeleted && !q.User.IsDeleted);
        var count = await quotas.CountAsync(ct);
        var rows = await quotas
            .OrderBy(q => q.User.Username)
            .ThenBy(q => q.UserId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(q => new QuotaResponse(q.UserId, q.User.Username, q.QuotaBytes, q.UsedBytes, q.QuotaBytes - q.UsedBytes))
            .ToListAsync(ct);

        return PagedResult<QuotaResponse>.Create(rows, query.Page, query.PageSize, count);
    }

    /// <inheritdoc />
    public async Task<QuotaResponse> UpdateAsync(Guid userId, long quotaBytes, CancellationToken ct)
    {
        if (quotaBytes < 0 || quotaBytes > UpdateQuotaRequest.MaxQuotaBytes)
        {
            throw new BusinessRuleException("Quota phải từ 0 đến 1 TiB.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var quota = await LockActiveUserQuotaAsync(userId, ct);
        var files = await db.FileMetadata.AsNoTracking().Where(f => f.StorageQuotaId == quota.Id).ToListAsync(ct);
        var actualUsage = SumActiveBytes(files);

        if (quotaBytes < Math.Max(quota.UsedBytes, actualUsage))
        {
            throw new BusinessRuleException("Quota không được nhỏ hơn dung lượng đang sử dụng.");
        }

        quota.QuotaBytes = quotaBytes;
        quota.UpdatedAt = Now;
        quota.UpdatedBy = current.Username;

        await db.SaveChangesAsync(ct);
        var username = await db.AppUsers.Where(u => u.Id == userId).Select(u => u.Username).SingleAsync(ct);
        await tx.CommitAsync(ct);
        return ToResponse(quota, username);
    }

    /// <inheritdoc />
    public async Task<ReconcileStorageResponse> ReconcileAsync(Guid userId, bool apply, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var quota = await LockActiveUserQuotaAsync(userId, ct);
            var files = await db.FileMetadata.AsNoTracking().Where(f => f.StorageQuotaId == quota.Id).ToListAsync(ct);

            var actualUsed = SumActiveBytes(files);
            var recordedUsed = quota.UsedBytes;
            var inventory = await storage.InspectAsync(userId, ct);
            var (invalidCount, missingCount) = await InspectMetadataIntegrityAsync(userId, files, ct);

            // Bảo vệ mọi khóa đang còn tham chiếu, kể cả trường hợp tài khoản khác có metadata lỗi trỏ sang thư mục này.
            var protectedKeys = await LoadProtectedKeysAsync(userId, quota.Id, ct);
            var tombstones = files
                .Where(f => f.IsDeleted)
                .Select(f => CanonicalKey(f.StoragePath))
                .ToHashSet(StringComparer.Ordinal);

            var candidates = inventory.Keys.Where(k => !protectedKeys.Contains(CanonicalKey(k))).ToList();
            var tombstoneCandidates = candidates.Count(k => tombstones.Contains(CanonicalKey(k)));
            var deleted = 0;
            var failures = 0;

            if (apply)
            {
                if (invalidCount == 0)
                {
                    (deleted, failures) = await DeleteCandidatesAsync(candidates, ct);
                }

                quota.UsedBytes = actualUsed;
                quota.UpdatedAt = Now;
                quota.UpdatedBy = current.Username;
                await db.SaveChangesAsync(ct);
                ct.ThrowIfCancellationRequested();
                await tx.CommitAsync(CancellationToken.None);
            }

            return new ReconcileStorageResponse(
                apply,
                recordedUsed,
                actualUsed,
                candidates.Count - tombstoneCandidates,
                tombstoneCandidates,
                missingCount,
                invalidCount,
                inventory.SkippedEntries,
                invalidCount != 0,
                deleted,
                failures);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new BusinessRuleException("Không kiểm tra được storage. Vui lòng thử lại hoặc kiểm tra quyền lưu trữ.");
        }
    }

    private async Task<StorageQuota> LockActiveUserQuotaAsync(Guid userId, CancellationToken ct)
    {
        var quota = await db.LockStorageQuotaAsync(userId, ct);
        if (quota is null || !await db.AppUsers.AnyAsync(u => u.Id == userId, ct))
        {
            throw new NotFoundException("Quota", userId);
        }

        return quota;
    }

    private async Task<(int Invalid, int Missing)> InspectMetadataIntegrityAsync(
        Guid userId,
        IReadOnlyList<FileMetadata> files,
        CancellationToken ct)
    {
        var invalid = 0;
        var missing = 0;

        foreach (var file in files)
        {
            if (!StoragePathGuard.IsOwnedStorageKey(file.StoragePath, userId))
            {
                invalid++;
                continue;
            }

            try
            {
                if (!await storage.ExistsAsync(file.StoragePath, ct) && !file.IsDeleted)
                {
                    missing++;
                }
            }
            catch (ArgumentException)
            {
                invalid++;
            }
        }

        return (invalid, missing);
    }

    private async Task<HashSet<string>> LoadProtectedKeysAsync(Guid userId, Guid quotaId, CancellationToken ct)
    {
        var prefix = userId.ToString("D");
        var references = await db.FileMetadata.AsNoTracking()
            .Where(f => f.StoragePath.ToLower().StartsWith(prefix))
            .Select(f => new { f.StoragePath, f.StorageQuotaId, f.IsDeleted })
            .ToListAsync(ct);

        return references
            .Where(f => !f.IsDeleted || f.StorageQuotaId != quotaId)
            .Select(f => CanonicalKey(f.StoragePath))
            .ToHashSet(StringComparer.Ordinal);
    }

    private async Task<(int Deleted, int Failures)> DeleteCandidatesAsync(
        IReadOnlyList<string> candidates,
        CancellationToken ct)
    {
        var deleted = 0;
        var failures = 0;

        foreach (var key in candidates)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await storage.DeleteAsync(key, ct);
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                failures++;
            }
        }

        return (deleted, failures);
    }

    private static long SumActiveBytes(IEnumerable<FileMetadata> files)
    {
        long total = 0;
        foreach (var file in files.Where(f => !f.IsDeleted))
        {
            if (file.SizeBytes < 0 || file.SizeBytes > long.MaxValue - total)
            {
                throw new BusinessRuleException("Metadata dung lượng không hợp lệ; cần kiểm tra thủ công.");
            }

            total += file.SizeBytes;
        }

        return total;
    }
}
