using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>Thông tin đối tượng đã được phân giải bổ sung cho bản ghi nhật ký cũ chưa lưu ảnh chụp <c>TargetLabel</c>.</summary>
internal sealed record ResolvedAuditTarget(string? TargetLabel, string? Details);

/// <summary>
/// Phân giải theo lô (batch) tên đối tượng đọc được cho các bản ghi <see cref="AppAuditEvent"/> lịch sử chưa có <c>TargetLabel</c> (SRP).
/// Tuyệt đối không truy xuất nội dung tệp hay trường nhạy cảm.
/// </summary>
internal interface IAuditTargetResolver
{
    /// <summary>Trả về ánh xạ <c>EventId → ResolvedAuditTarget</c> cho các sự kiện thiếu ảnh chụp mục tiêu.</summary>
    Task<IReadOnlyDictionary<Guid, ResolvedAuditTarget>> ResolveMissingAsync(
        IReadOnlyList<(AppAuditEvent Event, string CanonicalAction)> events,
        CancellationToken ct);
}

/// <inheritdoc />
internal sealed class AuditTargetResolver(AppDbContext db) : IAuditTargetResolver
{
    private static readonly HashSet<string> FileActions = new(AuditActions.ServerFileActions, StringComparer.Ordinal);

    private static readonly HashSet<string> AssetActions = new(StringComparer.Ordinal)
    {
        AuditActions.MachineLocked,
        AuditActions.MachineUnlocked,
        AuditActions.AssetAssigned,
        AuditActions.AssetReturned,
        AuditActions.AssetRevoked
    };

    private static readonly HashSet<string> UserActions = new(StringComparer.Ordinal)
    {
        AuditActions.UserCreated,
        AuditActions.UserUpdated,
        AuditActions.UserPasswordReset
    };

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, ResolvedAuditTarget>> ResolveMissingAsync(
        IReadOnlyList<(AppAuditEvent Event, string CanonicalAction)> events,
        CancellationToken ct)
    {
        var missing = events.Where(item => string.IsNullOrWhiteSpace(item.Event.TargetLabel)).ToList();
        if (missing.Count == 0)
        {
            return new Dictionary<Guid, ResolvedAuditTarget>();
        }

        var result = new Dictionary<Guid, ResolvedAuditTarget>(missing.Count);

        await ResolveFileOperationsAsync(missing, result, ct);
        await ResolveAssetsAsync(missing, result, ct);
        await ResolveProfilesAsync(missing, result, ct);
        await ResolveUsersAsync(missing, result, ct);

        return result;
    }

    private async Task ResolveFileOperationsAsync(
        List<(AppAuditEvent Event, string CanonicalAction)> missing,
        Dictionary<Guid, ResolvedAuditTarget> result,
        CancellationToken ct)
    {
        var fileEvents = missing.Where(item => FileActions.Contains(item.CanonicalAction)).ToList();
        if (fileEvents.Count == 0)
        {
            return;
        }

        var opIds = fileEvents.Select(item => item.Event.ResourceId).Distinct().ToArray();
        var ops = await (from op in db.ProfileOperations.AsNoTracking()
                         join profile in db.LocalProfiles.AsNoTracking() on op.ProfileId equals profile.Id
                         join asset in db.Assets.IgnoreQueryFilters().AsNoTracking() on profile.AssetId equals asset.Id
                         where opIds.Contains(op.Id)
                         select new { op.Id, op.FileName, asset.AssetCode, asset.Name })
            .ToDictionaryAsync(x => x.Id, ct);

        foreach (var (ev, _) in fileEvents)
        {
            if (ops.TryGetValue(ev.ResourceId, out var op))
            {
                var label = string.IsNullOrWhiteSpace(op.FileName)
                    ? $"{op.AssetCode} · {op.Name}"
                    : $"{op.FileName} · {op.AssetCode}";
                result[ev.Id] = new ResolvedAuditTarget(label, ev.Details ?? op.Name);
            }
        }
    }

    private async Task ResolveAssetsAsync(
        List<(AppAuditEvent Event, string CanonicalAction)> missing,
        Dictionary<Guid, ResolvedAuditTarget> result,
        CancellationToken ct)
    {
        var assetEvents = missing.Where(item => AssetActions.Contains(item.CanonicalAction)).ToList();
        if (assetEvents.Count == 0)
        {
            return;
        }

        var assetIds = assetEvents.Select(item => item.Event.ResourceId).Distinct().ToArray();
        var assets = await db.Assets.IgnoreQueryFilters().AsNoTracking()
            .Where(a => assetIds.Contains(a.Id))
            .Select(a => new { a.Id, a.AssetCode, a.Name })
            .ToDictionaryAsync(x => x.Id, ct);

        foreach (var (ev, _) in assetEvents)
        {
            if (assets.TryGetValue(ev.ResourceId, out var asset))
            {
                result[ev.Id] = new ResolvedAuditTarget($"{asset.AssetCode} · {asset.Name}", ev.Details);
            }
        }
    }

    private async Task ResolveProfilesAsync(
        List<(AppAuditEvent Event, string CanonicalAction)> missing,
        Dictionary<Guid, ResolvedAuditTarget> result,
        CancellationToken ct)
    {
        var quotaEvents = missing
            .Where(item => item.CanonicalAction == AuditActions.ProfileQuotaUpdated)
            .ToList();
        if (quotaEvents.Count == 0)
        {
            return;
        }

        var profileIds = quotaEvents.Select(item => item.Event.ResourceId).Distinct().ToArray();
        var profiles = await (from profile in db.LocalProfiles.AsNoTracking()
                              join user in db.AppUsers.IgnoreQueryFilters().AsNoTracking() on profile.UserId equals user.Id
                              where profileIds.Contains(profile.Id)
                              select new { profile.Id, user.Username, user.FullName })
            .ToDictionaryAsync(x => x.Id, ct);

        foreach (var (ev, _) in quotaEvents)
        {
            if (profiles.TryGetValue(ev.ResourceId, out var profile))
            {
                result[ev.Id] = new ResolvedAuditTarget($"{profile.Username} · {profile.FullName}", ev.Details);
            }
        }
    }

    private async Task ResolveUsersAsync(
        List<(AppAuditEvent Event, string CanonicalAction)> missing,
        Dictionary<Guid, ResolvedAuditTarget> result,
        CancellationToken ct)
    {
        var userEvents = missing.Where(item => UserActions.Contains(item.CanonicalAction)).ToList();
        if (userEvents.Count == 0)
        {
            return;
        }

        var userIds = userEvents.Select(item => item.Event.ResourceId).Distinct().ToArray();
        var users = await db.AppUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Username, u.FullName })
            .ToDictionaryAsync(x => x.Id, ct);

        foreach (var (ev, _) in userEvents)
        {
            if (users.TryGetValue(ev.ResourceId, out var user))
            {
                result[ev.Id] = new ResolvedAuditTarget($"{user.Username} · {user.FullName}", ev.Details);
            }
        }
    }
}
