/** Số liệu tổng quan hiển thị trên trang chủ quản trị. */
export interface DashboardSummary {
  users: number;
  assets: number;
  assignedAssets: number;
  agents?: number;
  profiles: number;
}
