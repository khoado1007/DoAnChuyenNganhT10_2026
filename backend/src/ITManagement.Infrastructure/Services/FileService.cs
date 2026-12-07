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
/// Dịch vụ tải lên, liệt kê, tải xuống và xóa tệp cá nhân kèm kiểm soát hạn mức dung lượng (byte) theo chủ sở hữu.
/// </summary>
public sealed class FileService(
    AppDbContext db,
    IFileStorageService storage,
    ICurrentUserService current,
    TimeProvider? clock = null) : IFileService
{
    private const string InvalidMetadataMessage = "Metadata file không hợp lệ; cần quản trị kiểm tra.";
    private const string InconsistentQuotaMessage = "Dung lượng lưu trữ không nhất quán; cần quản trị kiểm tra.";

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private IQueryable<FileMetadata> OwnedFiles =>
        db.FileMetadata.Where(f => f.StorageQuota.UserId == current.UserId && !f.StorageQuota.IsDeleted);

    /// <inheritdoc />
    public async Task<PagedResult<FileResponse>> ListAsync(FileQuery query, CancellationToken ct)
    {
        var files = OwnedFiles.AsNoTracking().Where(f => !f.IsDeleted);
        var count = await files.CountAsync(ct);
        var rows = await files
            .OrderByDescending(f => f.UploadedAt)
            .ThenBy(f => f.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(f => new FileResponse(f.Id, f.DisplayName, f.SizeBytes, f.UploadedAt, f.VirtualFolder))
            .ToListAsync(ct);

        return PagedResult<FileResponse>.Create(rows, query.Page, query.PageSize, count);
    }

    /// <inheritdoc />
    public async Task<PersonalQuotaResponse> GetQuotaAsync(CancellationToken ct)
    {
        var quota = await db.StorageQuotas.AsNoTracking()
            .SingleOrDefaultAsync(q => q.UserId == current.UserId && !q.IsDeleted, ct)
            ?? throw new NotFoundException("Quota", current.UserId ?? Guid.Empty);

        if (quota.QuotaBytes < 0 || quota.UsedBytes < 0)
        {
            throw new BusinessRuleException(InconsistentQuotaMessage);
        }

        return new PersonalQuotaResponse(
            quota.QuotaBytes,
            quota.UsedBytes,
            Math.Max(0, quota.AvailableBytes),
            FileUploadLimits.MaxFileBytes);
    }

    /// <inheritdoc />
    public async Task<FileDownload> DownloadAsync(Guid id, CancellationToken ct)
    {
        var file = await OwnedFiles.AsNoTracking()
            .SingleOrDefaultAsync(f => f.Id == id && !f.IsDeleted, ct)
            ?? throw new NotFoundException("File", id);

        EnsureOwnedStorageKey(file.StoragePath);
        var downloadName = SanitizeDownloadName(file.DisplayName);

        try
        {
            return new FileDownload(await storage.ReadAsync(file.StoragePath, ct), downloadName);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new NotFoundException("File", id);
        }
        catch (ArgumentException)
        {
            throw new BusinessRuleException(InvalidMetadataMessage);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BusinessRuleException("Không đọc được file. Vui lòng thử lại.");
        }
    }

    /// <inheritdoc />
    public async Task<FileResponse> UploadAsync(string fileName, Stream content, CancellationToken ct)
    {
        if (!current.IsAuthenticated || current.UserId is not Guid owner)
        {
            throw new UnauthorizedException();
        }

        var displayName = fileName.Replace('\\', '/').Split('/').Last();
        if (string.IsNullOrWhiteSpace(displayName)
            || displayName is "." or ".."
            || displayName.Length > 255
            || displayName.Any(char.IsControl))
        {
            throw new BusinessRuleException("Tên file không hợp lệ (tối đa 255 ký tự).");
        }

        StoredFile? stored = null;
        var commitStarted = false;

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var quota = await db.LockStorageQuotaAsync(owner, ct)
                ?? throw new BusinessRuleException("Tài khoản chưa có quota lưu trữ.");

            if (quota.UsedBytes < 0 || quota.QuotaBytes < quota.UsedBytes)
            {
                throw new BusinessRuleException(InconsistentQuotaMessage);
            }

            var allowedBytes = Math.Min(FileUploadLimits.MaxFileBytes, quota.AvailableBytes);
            stored = await storage.SaveLimitedAsync(owner, displayName, content, allowedBytes, ct);

            var now = Now;
            var file = new FileMetadata
            {
                StorageQuotaId = quota.Id,
                DisplayName = displayName,
                StoragePath = stored.StoragePath,
                SizeBytes = stored.SizeBytes,
                ContentType = "application/octet-stream",
                FileExtension = Path.GetExtension(displayName),
                UploadedAt = now,
                CreatedBy = current.Username
            };

            db.FileMetadata.Add(file);
            quota.UsedBytes += stored.SizeBytes;
            quota.UpdatedAt = now;
            quota.UpdatedBy = current.Username;

            await db.SaveChangesAsync(ct);
            ct.ThrowIfCancellationRequested();

            // Không hủy lệnh Commit từ điểm này trở đi để tránh trạng thái mơ hồ giữa DB và đĩa.
            commitStarted = true;
            await tx.CommitAsync(CancellationToken.None);

            return new FileResponse(file.Id, file.DisplayName, file.SizeBytes, file.UploadedAt, file.VirtualFolder);
        }
        catch (Exception error)
        {
            // Chỉ xóa blob khi chắc chắn giao dịch chưa bắt đầu commit; trường hợp lỗi commit sẽ để reconciliation dọn.
            if (stored is not null && !commitStarted)
            {
                await TryDeleteUncommittedBlobAsync(stored.StoragePath);
            }

            if (error is IOException or UnauthorizedAccessException)
            {
                throw new BusinessRuleException("Không lưu được file. Vui lòng thử lại.");
            }

            throw;
        }
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        string storageKey;

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            // Mọi thay đổi quota đều phải đi qua khóa dòng StorageQuotas để chống race condition với UploadAsync.
            var quota = await db.LockStorageQuotaAsync(current.UserId, ct)
                ?? throw new NotFoundException("File", id);

            var file = await db.FileMetadata.SingleOrDefaultAsync(f => f.Id == id && f.StorageQuotaId == quota.Id, ct)
                ?? throw new NotFoundException("File", id);

            storageKey = file.StoragePath;
            EnsureOwnedStorageKey(storageKey);

            // Kiểm tra khóa hợp lệ trước khi trừ dung lượng đã dùng.
            await ValidateStorageKeyExistsSafeAsync(storageKey, ct);

            if (!file.IsDeleted)
            {
                if (file.SizeBytes < 0 || quota.UsedBytes < file.SizeBytes)
                {
                    throw new BusinessRuleException(InconsistentQuotaMessage);
                }

                file.IsDeleted = true;
                file.UpdatedAt = Now;
                file.UpdatedBy = current.Username;
                quota.UsedBytes -= file.SizeBytes;
                await db.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
        }

        // Giữ tombstone/key trong DB để có thể thử gọi lại DELETE nếu xóa trên đĩa bị lỗi.
        try
        {
            await storage.DeleteAsync(storageKey, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BusinessRuleException("File đã ẩn; hãy thử xóa lại để hoàn tất dọn storage.");
        }
        catch (ArgumentException)
        {
            throw new BusinessRuleException(InvalidMetadataMessage);
        }
    }

    private void EnsureOwnedStorageKey(string key)
    {
        if (!StoragePathGuard.IsOwnedStorageKey(key, current.UserId))
        {
            throw new BusinessRuleException(InvalidMetadataMessage);
        }
    }

    private async Task ValidateStorageKeyExistsSafeAsync(string key, CancellationToken ct)
    {
        try
        {
            await storage.ExistsAsync(key, ct);
        }
        catch (ArgumentException)
        {
            throw new BusinessRuleException(InvalidMetadataMessage);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BusinessRuleException("Không kiểm tra được storage. Vui lòng thử lại.");
        }
    }

    private async Task TryDeleteUncommittedBlobAsync(string storagePath)
    {
        try
        {
            await storage.DeleteAsync(storagePath, CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Bỏ qua lỗi dọn dẹp tức thời; tiến trình đối soát của Admin có thể thu hồi blob mồ côi sau.
        }
    }

    private static string SanitizeDownloadName(string displayName)
    {
        var baseName = displayName.Replace('\\', '/').Split('/').Last();
        var cleaned = string.Concat(baseName.Where(c => !char.IsControl(c)));
        return string.IsNullOrWhiteSpace(cleaned) ? "download" : cleaned;
    }
}
