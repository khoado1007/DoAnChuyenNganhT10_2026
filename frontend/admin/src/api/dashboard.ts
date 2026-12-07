import type { DashboardSummary } from '../types/dashboard';
import { api } from './http';

/** Lấy các chỉ số tổng quan cho trang chủ quản trị. */
export function getDashboardSummary(signal?: AbortSignal): Promise<DashboardSummary> {
  return api<DashboardSummary>('/dashboard', { signal });
}
