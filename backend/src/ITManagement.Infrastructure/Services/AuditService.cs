using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Audit;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Tra cứu nhật ký kiểm toán tập trung (thao tác tệp, khóa máy và sự kiện quản trị) và metadata tệp dành cho Admin.
/// Kết hợp ảnh chụp bất biến (<c>TargetLabel</c>, <c>Details</c>) với <see cref="IAuditTargetResolver"/> cho dữ liệu lịch sử cũ.
/// Tuyệt đối không trả về nội dung tệp hay token bí mật.
/// </summary>
internal sealed class AuditService(AppDbContext db, IAuditTargetResolver targetResolver) : IAuditService
{
    private static readonly string[] VisibleActionKeys =
        AuditActions.VisibleAuditActions.Select(action => action.ToLowerInvariant()).ToArray();

    /// <summary>Chuẩn hóa tên sự kiện lịch sử cũ (ví dụ <c>ServerFilecreate</c>) về tên PascalCase chuẩn.</summary>
    private static string CanonicalAction(string action) =>
        AuditActions.VisibleAuditActions.FirstOrDefault(
            known => string.Equals(known, action, StringComparison.OrdinalIgnoreCase)) ?? action;

    /// <inheritdoc />
    public async Task<PagedResult<AuditEventResponse>> ListAuditEventsAsync(AuditLogQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 200);

        // Trả về các sự kiện thao tác tệp và quản trị/bảo mật; so sánh chữ thường để khớp dữ liệu lịch sử cũ.
        var filtered = db.AppAuditEvents.AsNoTracking()
            .Where(e => VisibleActionKeys.Contains(e.Action.ToLower()));

        if (query.From.HasValue)
        {
            filtered = filtered.Where(e => e.CreatedAt >= query.From.Value.UtcDateTime);
        }

        if (query.To.HasValue)
        {
            filtered = filtered.Where(e => e.CreatedAt <= query.To.Value.UtcDateTime);
        }

        if (query.ActorId.HasValue)
        {
            filtered = filtered.Where(e => e.ActorId == query.ActorId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var action = query.Action.Trim().ToLowerInvariant();
            filtered = filtered.Where(e => e.Action.ToLower() == action);
        }

        var total = await filtered.CountAsync(ct);
        var items = await filtered
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var actorIds = items
            .Where(e => e.ActorId.HasValue)
            .Select(e => e.ActorId!.Value)
            .Distinct()
            .ToList();

        var actors = await db.AppUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(u => actorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var canonicalEvents = items
            .Select(e => (Event: e, CanonicalAction: CanonicalAction(e.Action)))
            .ToList();

        var resolvedTargets = await targetResolver.ResolveMissingAsync(canonicalEvents, ct);

        var responses = canonicalEvents.Select(item =>
        {
            var e = item.Event;
            var fallback = resolvedTargets.GetValueOrDefault(e.Id);
            return new AuditEventResponse(
                e.Id,
                e.ActorId,
                e.ActorId.HasValue && actors.TryGetValue(e.ActorId.Value, out var name) ? name : null,
                item.CanonicalAction,
                e.ResourceId,
                e.CreatedAt.EnsureUtc(),
                e.TargetLabel ?? fallback?.TargetLabel,
                e.Details ?? fallback?.Details);
        }).ToList();

        return PagedResult<AuditEventResponse>.Create(responses, page, pageSize, total);
    }

    /// <inheritdoc />
    public async Task<PagedResult<AdminFileResponse>> ListFilesAdminAsync(AdminFileQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 200);

        var filtered = from file in db.ProfileFiles.AsNoTracking()
                       join profile in db.LocalProfiles.AsNoTracking() on file.ProfileId equals profile.Id
                       select new { file, profile };

        if (query.UserId.HasValue)
        {
            filtered = filtered.Where(x => x.profile.UserId == query.UserId.Value);
        }

        if (query.AssetId.HasValue)
        {
            filtered = filtered.Where(x => x.profile.AssetId == query.AssetId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Folder))
        {
            var folder = query.Folder.Trim();
            filtered = filtered.Where(x => x.file.Folder == folder);
        }

        var total = await filtered.CountAsync(ct);
        var rows = await filtered
            .OrderByDescending(x => x.file.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var userIds = rows.Select(r => r.profile.UserId).Distinct().ToList();
        var assetIds = rows.Select(r => r.profile.AssetId).Distinct().ToList();

        var users = await db.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var assets = await db.Assets.AsNoTracking()
            .Where(a => assetIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.Name, ct);

        var responses = rows.Select(r => new AdminFileResponse(
            r.file.Id,
            r.file.ProfileId,
            r.profile.UserId,
            users.TryGetValue(r.profile.UserId, out var userName) ? userName : null,
            r.profile.AssetId,
            assets.TryGetValue(r.profile.AssetId, out var assetName) ? assetName : null,
            r.file.Folder,
            r.file.Name,
            r.file.Extension,
            r.file.SizeBytes,
            r.profile.StorageBackend)).ToList();

        return PagedResult<AdminFileResponse>.Create(responses, page, pageSize, total);
    }
}
