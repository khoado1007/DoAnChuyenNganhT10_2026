using ITManagement.Application.Contracts.Dashboard;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Enums;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Tổng hợp số liệu vận hành trực tiếp cho trang Tổng quan quản trị (tài sản, khóa máy, ticket mở, cảnh báo quota).
/// Không đọc nội dung tài liệu cá nhân của nhân viên.
/// </summary>
public sealed class DashboardService(AppDbContext db) : IDashboardService
{
    private const double NearQuotaThreshold = 0.8;
    private const int RecentTicketLimit = 5;

    /// <inheritdoc />
    public async Task<AdminOverviewResponse> GetOverviewAsync(CancellationToken ct)
    {
        // Global query filter tự động loại bản ghi đã xóa mềm (IsDeleted = true).
        var users = await db.AppUsers.CountAsync(ct);

        var assetCounts = await db.Assets.AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        var availableAssets = assetCounts.GetValueOrDefault(AssetStatus.Available);
        var assignedAssets = assetCounts.GetValueOrDefault(AssetStatus.Assigned);
        var maintenanceAssets = assetCounts.GetValueOrDefault(AssetStatus.UnderMaintenance);
        var inactiveAssets = assetCounts.GetValueOrDefault(AssetStatus.Retired)
                           + assetCounts.GetValueOrDefault(AssetStatus.Disabled);
        var assets = assetCounts.Values.Sum();

        var lockedMachines = await db.Assets.AsNoTracking()
            .CountAsync(a => a.LockState != MachineLockState.Unlocked, ct);

        // Đếm số đăng ký Agent còn hiệu lực (chưa thu hồi), không phải số đang online.
        var agents = await db.Agents.AsNoTracking().CountAsync(
            a => a.RevokedAt == null && db.Assets.Any(asset => asset.Id == a.AssetId),
            ct);

        var profiles = await db.LocalProfiles.AsNoTracking().CountAsync(
            p => db.AppUsers.Any(user => user.Id == p.UserId)
                 && db.Assets.Any(asset => asset.Id == p.AssetId),
            ct);

        // Số liệu yêu cầu hỗ trợ đang mở (Open + InProgress).
        var activeTicketsQuery = db.Tickets.AsNoTracking()
            .Where(t => t.Status == TicketStatus.Open || t.Status == TicketStatus.InProgress);

        var openTickets = await activeTicketsQuery.CountAsync(ct);
        var unassignedTickets = await activeTicketsQuery.CountAsync(t => t.AssignedToUserId == null, ct);
        var highPriorityOpenTickets = await activeTicketsQuery.CountAsync(
            t => t.Priority == TicketPriority.High || t.Priority == TicketPriority.Critical,
            ct);

        var recentRaw = await activeTicketsQuery
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Take(RecentTicketLimit)
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Priority,
                t.Status,
                CreatedByName = t.CreatedBy.FullName,
                AssignedToName = t.AssignedTo != null ? t.AssignedTo.FullName : null,
                t.CreatedAt
            })
            .ToListAsync(ct);

        var recentOpenTickets = recentRaw
            .Select(t => new DashboardTicketItem(
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Priority,
                t.Status,
                t.CreatedByName,
                t.AssignedToName,
                t.CreatedAt.EnsureUtc()))
            .ToList();

        // Đếm số tài khoản nhân viên đang hoạt động có tổng file dùng >= 80% hạn mức quota.
        var employeeQuotas = await db.AppUsers.AsNoTracking()
            .Where(u => u.Role == UserRole.Employee && u.Status == UserStatus.Active && u.FileCountLimit > 0)
            .Select(u => new
            {
                u.FileCountLimit,
                Used = db.LocalProfiles
                    .Where(p => p.UserId == u.Id)
                    .Sum(p => (int?)p.UsedFiles) ?? 0
            })
            .ToListAsync(ct);

        var nearQuotaAccounts = employeeQuotas.Count(q => q.Used >= Math.Ceiling(q.FileCountLimit * NearQuotaThreshold));

        return new AdminOverviewResponse(
            users,
            assets,
            assignedAssets,
            agents,
            profiles,
            availableAssets,
            maintenanceAssets,
            inactiveAssets,
            lockedMachines,
            openTickets,
            unassignedTickets,
            highPriorityOpenTickets,
            nearQuotaAccounts,
            recentOpenTickets);
    }
}
