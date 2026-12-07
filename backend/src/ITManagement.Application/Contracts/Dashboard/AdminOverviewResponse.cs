namespace ITManagement.Application.Contracts.Dashboard;

/// <summary>Số liệu tổng quan hiển thị trên trang Tổng quan quản trị.</summary>
public sealed record AdminOverviewResponse(
    int Users,
    int Assets,
    int AssignedAssets,
    int Agents,
    int Profiles);
