import type { PagedResult } from '../types/api';
import type { UserResponse } from '../types/auth';

/** Ngữ cảnh đã phân tích của một request gửi vào máy chủ demo trong bộ nhớ. */
export interface DemoRequestContext {
  url: URL;
  path: string;
  method: string;
  headers: Headers;
  body: Record<string, unknown>;
  actor: UserResponse | undefined;
}

/** Tạo `Response` JSON thành công theo đúng bao thư `ApiResponse<T>`. */
export function ok(data: unknown, status = 200, message = ''): Response {
  return Response.json({ success: status < 400, data, message, errors: null }, { status });
}

/** Tạo `Response` JSON báo lỗi theo đúng bao thư `ApiResponse<null>`. */
export function fail(message: string, status = 400): Response {
  return ok(null, status, message);
}

/**
 * Đọc body JSON an toàn; trả về `{ ok: false }` nếu chuỗi JSON không hợp lệ
 * thay vì ném ngoại lệ `SyntaxError` chưa xử lý.
 */
export function safeJsonBody(raw: BodyInit | null | undefined): { ok: true; value: Record<string, unknown> } | { ok: false } {
  if (!raw) {
    return { ok: true, value: {} };
  }
  try {
    const parsed: unknown = JSON.parse(String(raw));
    if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
      return { ok: true, value: parsed as Record<string, unknown> };
    }
    return { ok: true, value: {} };
  } catch {
    return { ok: false };
  }
}

/** Lọc theo từ khóa `search` (tùy chọn) và phân trang danh sách bản ghi demo. */
export function paginate<T extends object>(
  rows: T[],
  url: URL,
  options: { defaultPageSize?: number; useSearch?: boolean } = {},
): PagedResult<T> {
  const { defaultPageSize = 10, useSearch = true } = options;
  const search = useSearch ? (url.searchParams.get('search') ?? '').toLocaleLowerCase('vi') : '';
  const selected = search
    ? rows.filter(row => JSON.stringify(row).toLocaleLowerCase('vi').includes(search))
    : rows;
  const pageSize = Math.min(100, Math.max(1, Number(url.searchParams.get('pageSize')) || defaultPageSize));
  const page = Math.max(1, Number(url.searchParams.get('page')) || 1);
  return {
    items: selected.slice((page - 1) * pageSize, page * pageSize),
    totalCount: selected.length,
    page,
    pageSize,
    totalPages: Math.ceil(selected.length / pageSize),
    hasNextPage: page * pageSize < selected.length,
    hasPreviousPage: page > 1,
  };
}
