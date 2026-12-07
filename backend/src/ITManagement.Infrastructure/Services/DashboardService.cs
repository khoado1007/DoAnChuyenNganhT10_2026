using ITManagement.Application.Contracts.Dashboard;
using ITManagement.Application.Services;
using ITManagement.Domain.Enums;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Tổng hợp số liệu thống kê nhanh cho trang Tổng quan quản trị (không đọc nội dung cá nhân).
/// </summary>
public sealed class DashboardService(AppDbContext db) : IDashboardService
{
    /// <inheritdoc />
    public async Task<AdminOverviewResponse> GetOverviewAsync(CancellationToken ct)
    {
        // Global query filter tự động loại bản ghi đã xóa mềm (IsDeleted = true).
        var users = await db.AppUsers.CountAsync(ct);
        var assets = await db.Assets.CountAsync(ct);
        var assignedAssets = await db.Assets.CountAsync(a => a.Status == AssetStatus.Assigned, ct);

        // Đếm số đăng ký Agent còn hiệu lực (chưa thu hồi), không phải số đang online.
        var agents = await db.Agents.CountAsync(
            a => a.RevokedAt == null && db.Assets.Any(asset => asset.Id == a.AssetId),
            ct);

        var profiles = await db.LocalProfiles.CountAsync(
            p => db.AppUsers.Any(user => user.Id == p.UserId)
                 && db.Assets.Any(asset => asset.Id == p.AssetId),
            ct);

        return new AdminOverviewResponse(users, assets, assignedAssets, agents, profiles);
    }
}
