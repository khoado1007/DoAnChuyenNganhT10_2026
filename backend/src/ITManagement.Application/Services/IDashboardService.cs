using ITManagement.Application.Contracts.Dashboard;

namespace ITManagement.Application.Services;

/// <summary>Dịch vụ tổng hợp số liệu tổng quan cho trang quản trị.</summary>
public interface IDashboardService
{
    /// <summary>Lấy số lượng người dùng, thiết bị, thiết bị đã bàn giao, agent và hồ sơ mô phỏng.</summary>
    Task<AdminOverviewResponse> GetOverviewAsync(CancellationToken ct);
}
