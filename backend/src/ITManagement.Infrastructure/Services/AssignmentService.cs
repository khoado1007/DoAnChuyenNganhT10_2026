using ITManagement.Application.Common.Interfaces;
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
/// Dịch vụ bàn giao, hoàn trả, thu hồi thiết bị và truy vấn lịch sử cấp phát.
/// </summary>
public sealed class AssignmentService(
    AppDbContext db,
    ICurrentUserService current,
    IDeviceSessionTerminator sessionTerminator,
    IAuditRecorder auditRecorder,
    TimeProvider? clock = null) : IAssignmentService
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task<AssignmentResponse> AssignAsync(Guid assetId, AssignAssetRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Thứ tự khóa thống nhất chống deadlock: asset trước, user sau.
        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        var hasActiveAssignment = await db.AssetAssignments.AnyAsync(
            a => a.AssetId == assetId && a.Status == AssignmentStatus.Active,
            ct);

        if (asset.LockState != MachineLockState.Unlocked)
        {
            throw new BusinessRuleException("Không thể cấp phát thiết bị đang bị khóa bảo mật. Vui lòng mở khóa máy trước.");
        }

        if (asset.Status != AssetStatus.Available || hasActiveAssignment)
        {
            throw new BusinessRuleException("Tài sản không sẵn sàng cấp phát.");
        }

        var user = await db.LockUserAsync(request.UserId, ct);
        if (user is null || user.Role != UserRole.Employee || user.Status != UserStatus.Active)
        {
            throw new BusinessRuleException("Người nhận phải là nhân viên đang hoạt động.");
        }

        var now = Now;
        var row = new AssetAssignment
        {
            AssetId = assetId,
            UserId = user.Id,
            AssignedAt = now,
            AssignedBy = current.Username!,
            CreatedBy = current.Username,
            Notes = request.Notes?.Trim() ?? string.Empty
        };

        db.AssetAssignments.Add(row);
        asset.Status = AssetStatus.Assigned;
        asset.UpdatedAt = now;

        auditRecorder.Record(
            current.UserId,
            AuditActions.AssetAssigned,
            asset.Id,
            $"{asset.AssetCode} · {asset.Name}",
            $"Bàn giao cho {user.Username} ({user.FullName})",
            now);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetResponseByIdAsync(row.Id, ct);
    }

    /// <inheritdoc />
    public async Task<AssignmentResponse> CloseAsync(
        Guid assetId,
        CloseAssignmentRequest request,
        bool revoke,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        var row = await db.AssetAssignments.SingleOrDefaultAsync(
            a => a.Id == request.AssignmentId && a.AssetId == assetId && a.Status == AssignmentStatus.Active,
            ct);

        if (row is null || asset.Status != AssetStatus.Assigned)
        {
            throw new BusinessRuleException("Lần cấp phát không còn hoạt động. Hãy làm mới danh sách.");
        }

        var now = Now;
        row.Status = revoke ? AssignmentStatus.Revoked : AssignmentStatus.Returned;
        row.ReturnedAt = now;
        row.ClosedBy = current.Username;
        row.CloseNotes = request.Notes?.Trim() ?? string.Empty;
        row.UpdatedAt = now;
        row.UpdatedBy = current.Username;

        asset.Status = AssetStatus.Available;
        asset.UpdatedAt = now;

        // Khi thu hồi (Revoke), đóng ngay phiên làm việc đang mở của nhân viên bị thu hồi trên máy đó.
        if (revoke)
        {
            await sessionTerminator.TerminateForUserOnAssetAsync(row.UserId, assetId, now, ct);
        }

        var assignee = await db.AppUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == row.UserId)
            .Select(u => new { u.Username, u.FullName })
            .SingleOrDefaultAsync(ct);

        var holderLabel = assignee is not null ? $"{assignee.Username} ({assignee.FullName})" : row.UserId.ToString("N")[..8];
        auditRecorder.Record(
            current.UserId,
            revoke ? AuditActions.AssetRevoked : AuditActions.AssetReturned,
            asset.Id,
            $"{asset.AssetCode} · {asset.Name}",
            revoke ? $"Thu hồi từ {holderLabel}" : $"Hoàn trả từ {holderLabel}",
            now);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetResponseByIdAsync(row.Id, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AssignmentResponse>> HistoryAsync(Guid assetId, CancellationToken ct)
    {
        if (!await db.Assets.IgnoreQueryFilters().AnyAsync(a => a.Id == assetId, ct))
        {
            throw new NotFoundException("Asset", assetId);
        }

        // Lịch sử bàn giao vẫn phải hiển thị ngay cả khi tài khoản liên quan đã bị xóa mềm.
        var query = db.AssetAssignments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.AssetId == assetId)
            .OrderByDescending(a => a.AssignedAt)
            .ThenBy(a => a.Id);

        return await ProjectResponses(query).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AssignmentResponse>> MineAsync(CancellationToken ct)
    {
        var query = db.AssetAssignments.AsNoTracking()
            .Where(a => a.UserId == current.UserId && a.Status == AssignmentStatus.Active)
            .OrderByDescending(a => a.AssignedAt);

        return await ProjectResponses(query).ToListAsync(ct);
    }

    private Task<AssignmentResponse> GetResponseByIdAsync(Guid id, CancellationToken ct) =>
        ProjectResponses(db.AssetAssignments.IgnoreQueryFilters().AsNoTracking().Where(a => a.Id == id))
            .SingleAsync(ct);

    private static IQueryable<AssignmentResponse> ProjectResponses(IQueryable<AssetAssignment> rows) =>
        rows.Select(a => new AssignmentResponse(
            a.Id,
            a.AssetId,
            a.Asset.AssetCode,
            a.Asset.Name,
            a.UserId,
            a.User.Username,
            a.AssignedAt,
            a.ReturnedAt,
            a.Status,
            a.AssignedBy,
            a.Notes,
            a.ClosedBy,
            a.CloseNotes));
}
