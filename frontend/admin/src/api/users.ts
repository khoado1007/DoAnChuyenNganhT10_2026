import type { PagedResult } from '../types/api';
import type {
  CreateUserRequest,
  UpdateUserRequest,
  UserListQuery,
  UserResponse,
} from '../types/user';
import { api } from './http';

/** Lấy danh sách tài khoản có phân trang và tùy chọn tìm kiếm. */
export function listUsers(
  query: UserListQuery = {},
  signal?: AbortSignal,
): Promise<PagedResult<UserResponse>> {
  const params = new URLSearchParams();
  if (query.page !== undefined) params.set('page', String(query.page));
  params.set('pageSize', String(query.pageSize ?? 10));
  if (query.search !== undefined) params.set('search', query.search);
  return api<PagedResult<UserResponse>>(`/users?${params}`, { signal });
}

/**
 * Tải toàn bộ danh sách tài khoản bằng cách duyệt lần lượt từng trang (`pageSize = 100`).
 * Dùng cho các dropdown bộ lọc và phân công kỹ thuật viên của quản trị viên.
 */
export async function listAllUsers(signal?: AbortSignal): Promise<UserResponse[]> {
  const result: UserResponse[] = [];
  for (let page = 1; !signal?.aborted; page++) {
    const data = await listUsers({ page, pageSize: 100 }, signal);
    result.push(...data.items);
    if (result.length >= data.totalCount || data.items.length === 0) {
      break;
    }
  }
  return result;
}

/** Tạo tài khoản mới từ cổng quản trị. */
export function createUser(payload: CreateUserRequest): Promise<UserResponse> {
  return api<UserResponse>('/users', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Cập nhật thông tin, vai trò hoặc trạng thái của một tài khoản. */
export function updateUser(id: string, payload: UpdateUserRequest): Promise<UserResponse> {
  return api<UserResponse>(`/users/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

/** Đặt lại mật khẩu tài khoản về mật khẩu mặc định và thu hồi các phiên hiện tại. */
export function resetUserPassword(id: string): Promise<void> {
  return api(`/users/${encodeURIComponent(id)}/reset-password`, { method: 'POST' });
}
