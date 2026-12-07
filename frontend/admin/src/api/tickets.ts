import type { PagedResult } from '../types/api';
import type {
  AddTicketCommentRequest,
  AssignTicketRequest,
  CreateTicketRequest,
  ReopenTicketRequest,
  TicketComment,
  TicketDetail,
  TicketListItem,
  TicketListQuery,
  UpdateTicketStatusRequest,
} from '../types/ticket';
import { api } from './http';

/** Truy vấn danh sách ticket có phân trang và bộ lọc theo vai trò người dùng. */
export function listTickets(
  query: TicketListQuery,
  signal?: AbortSignal,
): Promise<PagedResult<TicketListItem>> {
  const params = new URLSearchParams();
  if (query.page !== undefined) params.set('page', String(query.page));
  if (query.pageSize !== undefined) params.set('pageSize', String(query.pageSize));
  if (query.search) params.set('search', query.search);
  if (query.status) params.set('status', query.status);
  if (query.category) params.set('category', query.category);
  if (query.priority) params.set('priority', query.priority);
  if (query.assetId) params.set('assetId', query.assetId);
  return api<PagedResult<TicketListItem>>(`/tickets?${params}`, { signal });
}

/** Lấy chi tiết đầy đủ (gồm bình luận và lịch sử trạng thái) của một ticket. */
export function getTicketDetail(id: string, signal?: AbortSignal): Promise<TicketDetail> {
  return api<TicketDetail>(`/tickets/${encodeURIComponent(id)}`, { signal });
}

/** Tạo yêu cầu hỗ trợ mới (dành cho nhân viên). */
export function createTicket(payload: CreateTicketRequest): Promise<TicketDetail> {
  return api<TicketDetail>('/tickets', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Phân công hoặc hủy phân công kỹ thuật viên xử lý ticket (dành cho Admin). */
export function assignTicket(id: string, payload: AssignTicketRequest): Promise<TicketDetail> {
  return api<TicketDetail>(`/tickets/${encodeURIComponent(id)}/assign`, {
    method: 'PATCH',
    body: JSON.stringify(payload),
  });
}

/** Cập nhật trạng thái xử lý ticket (Admin hoặc Kỹ thuật viên được giao). */
export function updateTicketStatus(
  id: string,
  payload: UpdateTicketStatusRequest,
): Promise<TicketDetail> {
  return api<TicketDetail>(`/tickets/${encodeURIComponent(id)}/status`, {
    method: 'PATCH',
    body: JSON.stringify(payload),
  });
}

/** Nhân viên yêu cầu mở lại ticket đang ở trạng thái `Resolved`. */
export function reopenTicket(id: string, payload: ReopenTicketRequest): Promise<TicketDetail> {
  return api<TicketDetail>(`/tickets/${encodeURIComponent(id)}/reopen`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Thêm bình luận công khai hoặc ghi chú nội bộ vào ticket. */
export function addTicketComment(
  id: string,
  payload: AddTicketCommentRequest,
): Promise<TicketComment> {
  return api<TicketComment>(`/tickets/${encodeURIComponent(id)}/comments`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}
