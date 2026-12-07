import type { PagedResult } from '../types/api';
import type { AuditLogQuery, AuditLogRow } from '../types/file';
import { api } from './http';

/** Truy vấn nhật ký thao tác file có phân trang và bộ lọc dành cho quản trị viên. */
export function listAuditLogs(
  query: AuditLogQuery,
  signal?: AbortSignal,
): Promise<PagedResult<AuditLogRow>> {
  const params = new URLSearchParams({
    page: String(query.page),
    pageSize: String(query.pageSize),
  });
  if (query.from) params.set('from', query.from);
  if (query.to) params.set('to', query.to);
  if (query.action) params.set('action', query.action);
  if (query.actorId) params.set('actorId', query.actorId);
  return api<PagedResult<AuditLogRow>>(`/admin/audit-log?${params}`, { signal });
}
