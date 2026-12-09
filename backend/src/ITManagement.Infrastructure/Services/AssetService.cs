using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Assets;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Dịch vụ tra cứu, tìm kiếm, tạo mới và cập nhật thiết bị CNTT (ITAM).
/// </summary>
public sealed class AssetService(AppDbContext db, TimeProvider? clock = null) : IAssetService
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private static AssetResponse ToResponse(Asset asset) => new(
        asset.Id,
        asset.AssetCode,
        asset.Name,
        asset.Type,
        asset.Status,
        asset.SerialNumber,
        asset.Manufacturer,
        asset.Model,
        asset.Location,
        asset.Notes,
        asset.CreatedAt,
        asset.UpdatedAt,
        asset.LockState,
        asset.LockedAt,
        asset.LockReason);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AssetLookupResponse>> LookupAsync(CancellationToken ct) =>
        await db.Assets.AsNoTracking()
            .OrderBy(a => a.AssetCode)
            .Select(a => new AssetLookupResponse(a.Id, a.AssetCode, a.Name, a.Type, a.Status.ToString()))
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<PagedResult<AssetResponse>> SearchAsync(AssetQuery query, CancellationToken ct)
    {
        var assets = db.Assets.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLowerInvariant();
            assets = assets.Where(a =>
                a.AssetCode.ToLower().Contains(search)
                || a.Name.ToLower().Contains(search)
                || a.SerialNumber.ToLower().Contains(search));
        }

        if (query.Status is not null)
        {
            assets = assets.Where(a => a.Status == query.Status);
        }

        var count = await assets.CountAsync(ct);
        var rows = await assets
            .OrderBy(a => a.AssetCode)
            .ThenBy(a => a.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return PagedResult<AssetResponse>.Create(rows.Select(ToResponse), query.Page, query.PageSize, count);
    }

    /// <inheritdoc />
    public async Task<AssetResponse> GetAsync(Guid id, CancellationToken ct)
    {
        var asset = await db.Assets.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Asset", id);

        return ToResponse(asset);
    }

    /// <inheritdoc />
    public async Task<AssetResponse> CreateAsync(CreateAssetRequest request, CancellationToken ct)
    {
        var asset = new Asset
        {
            AssetCode = request.AssetCode.Trim(),
            Name = request.Name.Trim(),
            Type = request.Type,
            SerialNumber = request.SerialNumber?.Trim() ?? string.Empty,
            Manufacturer = request.Manufacturer?.Trim() ?? string.Empty,
            Model = request.Model?.Trim() ?? string.Empty,
            Location = request.Location?.Trim() ?? string.Empty,
            Notes = request.Notes?.Trim() ?? string.Empty
        };

        db.Assets.Add(asset);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new BusinessRuleException("Mã tài sản đã tồn tại.");
        }

        return ToResponse(asset);
    }

    /// <inheritdoc />
    public async Task<AssetResponse> UpdateAsync(Guid id, UpdateAssetRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var asset = await db.LockAssetAsync(id, ct) ?? throw new NotFoundException("Asset", id);
        if (asset.Status == AssetStatus.Retired && request.Status != AssetStatus.Retired)
        {
            throw new BusinessRuleException("Tài sản đã ngừng sử dụng không thể kích hoạt lại.");
        }

        if (request.Status != asset.Status
            && (asset.Status == AssetStatus.Assigned
                || request.Status == AssetStatus.Assigned
                || await db.AssetAssignments.AnyAsync(a => a.AssetId == id && a.Status == AssignmentStatus.Active, ct)))
        {
            throw new BusinessRuleException("Thay đổi cấp phát phải qua chức năng cấp/trả tài sản.");
        }

        // Chặn ngừng sử dụng, vô hiệu hóa hoặc đổi sang loại thiết bị không mô phỏng khi máy đang khóa hoặc còn tệp mã hóa.
        var disablesMachineOrSimulation = request.Status is AssetStatus.Retired or AssetStatus.Disabled
            || !request.Type.IsSimulatable();
        if (disablesMachineOrSimulation)
        {
            var hasEncryptedFiles = await (from f in db.ProfileFiles.AsNoTracking()
                                           join p in db.LocalProfiles.AsNoTracking() on f.ProfileId equals p.Id
                                           where p.AssetId == id && f.Encrypted
                                           select f.Id)
                .AnyAsync(ct);

            if (asset.LockState != MachineLockState.Unlocked || hasEncryptedFiles)
            {
                throw new BusinessRuleException(
                    "Thiết bị đang bị khóa bảo mật hoặc còn dữ liệu mã hóa. Vui lòng mở khóa máy trước khi ngừng sử dụng hoặc đổi loại thiết bị.");
            }
        }

        var now = _clock.GetUtcNow().UtcDateTime;
        asset.Name = request.Name.Trim();
        asset.Type = request.Type;
        asset.Status = request.Status;
        asset.SerialNumber = request.SerialNumber?.Trim() ?? string.Empty;
        asset.Manufacturer = request.Manufacturer?.Trim() ?? string.Empty;
        asset.Model = request.Model?.Trim() ?? string.Empty;
        asset.Location = request.Location?.Trim() ?? string.Empty;
        asset.Notes = request.Notes?.Trim() ?? string.Empty;
        asset.UpdatedAt = now;

        // Tự động đóng phiên máy nếu thiết bị chuyển sang trạng thái/loại không còn hỗ trợ mô phỏng.
        if (!request.Status.IsUsableForSession() || !request.Type.IsSimulatable())
        {
            await db.DeviceSessions
                .Where(s => s.AssetId == id && s.EndedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToResponse(asset);
    }
}
