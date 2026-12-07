import type { PagedResult } from '../types/api';
import type { AdminFile, AdminFileQuery } from '../types/file';
import { api } from './http';

/** Truy vấn danh sách metadata file (chỉ đọc) trong khu vực quản trị. */
export function listAdminFiles(
  query: AdminFileQuery,
  signal?: AbortSignal,
): Promise<PagedResult<AdminFile>> {
  const params = new URLSearchParams({
    page: String(query.page),
    pageSize: String(query.pageSize),
  });
  if (query.userId) params.set('userId', query.userId);
  if (query.assetId) params.set('assetId', query.assetId);
  if (query.folder) params.set('folder', query.folder);
  return api<PagedResult<AdminFile>>(`/admin/files?${params}`, { signal });
}
