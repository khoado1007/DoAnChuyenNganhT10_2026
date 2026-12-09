import type { TicketPriority, TicketStatus } from './ticket';

/** Một yêu cầu hỗ trợ đang mở hiển thị nhanh trên trang Tổng quan quản trị. */
export interface DashboardTicketItem {
  id: string;
  ticketNumber: string;
  title: string;
  priority: TicketPriority;
  status: TicketStatus;
  createdByName: string;
  assignedToName: string | null;
  createdAt: string;
}

/** Số liệu tổng quan vận hành hiển thị trên trang chủ quản trị. */
export interface DashboardSummary {
  users: number;
  assets: number;
  assignedAssets: number;
  agents?: number;
  profiles: number;
  availableAssets?: number;
  maintenanceAssets?: number;
  inactiveAssets?: number;
  lockedMachines?: number;
  openTickets?: number;
  unassignedTickets?: number;
  highPriorityOpenTickets?: number;
  nearQuotaAccounts?: number;
  recentOpenTickets?: DashboardTicketItem[];
}
