using ITManagement.Domain.Enums;

namespace ITManagement.Application.Contracts.Dashboard;

/// <summary>Tóm tắt một yêu cầu hỗ trợ đang mở cần Admin theo dõi ngay trên trang Tổng quan.</summary>
public sealed record DashboardTicketItem(
    Guid Id,
    string TicketNumber,
    string Title,
    TicketPriority Priority,
    TicketStatus Status,
    string CreatedByName,
    string? AssignedToName,
    DateTime CreatedAt);

/// <summary>Số liệu tổng quan vận hành ITAM + ITSM hiển thị trên trang Tổng quan quản trị.</summary>
public sealed record AdminOverviewResponse(
    int Users,
    int Assets,
    int AssignedAssets,
    int Agents,
    int Profiles,
    int AvailableAssets = 0,
    int MaintenanceAssets = 0,
    int InactiveAssets = 0,
    int LockedMachines = 0,
    int OpenTickets = 0,
    int UnassignedTickets = 0,
    int HighPriorityOpenTickets = 0,
    int NearQuotaAccounts = 0,
    IReadOnlyList<DashboardTicketItem>? RecentOpenTickets = null);
