import type { PagedResult } from '../types/api';
import type {
  AssetResponse,
  AssetSearchQuery,
  CreateAssetRequest,
  UpdateAssetRequest,
} from '../types/asset';
import type {
  AssignAssetRequest,
  AssignmentResponse,
  CloseAssignmentRequest,
} from '../types/assignment';
import type {
  BulkSoftwareRequest,
  BulkSoftwareResult,
  MachineInformation,
  MachineSpecification,
} from '../types/machine-information';
import { api } from './http';

/** Lấy toàn bộ danh mục tài sản (dùng cho dropdown bộ lọc, Agent và thêm phần mềm hàng loạt). */
export function listAssets(signal?: AbortSignal): Promise<AssetResponse[]> {
  return api<AssetResponse[]>('/assets', { signal });
}

/** Tìm kiếm và lọc danh mục tài sản có phân trang. */
export function searchAssets(
  query: AssetSearchQuery,
  signal?: AbortSignal,
): Promise<PagedResult<AssetResponse>> {
  const params = new URLSearchParams({
    page: String(query.page ?? 1),
    pageSize: String(query.pageSize ?? 10),
    search: query.search ?? '',
  });
  if (query.status) {
    params.set('status', query.status);
  }
  return api<PagedResult<AssetResponse>>(`/assets/search?${params}`, { signal });
}

/** Lấy thông tin chi tiết mới nhất của một tài sản theo mã định danh. */
export function getAsset(id: string, signal?: AbortSignal): Promise<AssetResponse> {
  return api<AssetResponse>(`/assets/${encodeURIComponent(id)}`, { signal });
}

/** Tạo tài sản mới trong danh mục. */
export function createAsset(payload: CreateAssetRequest): Promise<AssetResponse> {
  return api<AssetResponse>('/assets', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Cập nhật thông tin và vòng đời của một tài sản hiện có. */
export function updateAsset(id: string, payload: UpdateAssetRequest): Promise<AssetResponse> {
  return api<AssetResponse>(`/assets/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

/** Lấy danh sách tài sản đang được bàn giao cho người dùng hiện tại. */
export function getMyAssets(signal?: AbortSignal): Promise<AssignmentResponse[]> {
  return api<AssignmentResponse[]>('/me/assets', { signal });
}

/** Lấy lịch sử cấp phát / trả / thu hồi của một tài sản. */
export function listAssignments(
  assetId: string,
  signal?: AbortSignal,
): Promise<AssignmentResponse[]> {
  return api<AssignmentResponse[]>(`/assets/${encodeURIComponent(assetId)}/assignments`, { signal });
}

/** Ghi nhận cấp phát (bàn giao) tài sản cho một nhân viên. */
export function assignAsset(
  assetId: string,
  payload: AssignAssetRequest,
): Promise<AssignmentResponse> {
  return api<AssignmentResponse>(`/assets/${encodeURIComponent(assetId)}/assign`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Xác nhận nhân viên đã trả tài sản. */
export function returnAsset(
  assetId: string,
  payload: CloseAssignmentRequest,
): Promise<AssignmentResponse> {
  return api<AssignmentResponse>(`/assets/${encodeURIComponent(assetId)}/return`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Thu hồi tài sản đang cấp phát và đóng các phiên liên quan. */
export function revokeAsset(
  assetId: string,
  payload: CloseAssignmentRequest,
): Promise<AssignmentResponse> {
  return api<AssignmentResponse>(`/assets/${encodeURIComponent(assetId)}/revoke`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Lấy cấu hình phần cứng và danh sách phần mềm mô phỏng của tài sản. */
export function getMachineSpecification(
  assetId: string,
  signal?: AbortSignal,
): Promise<MachineSpecification> {
  return api<MachineSpecification>(`/assets/${encodeURIComponent(assetId)}/specification`, {
    signal,
  });
}

/** Lưu cấu hình phần cứng và danh sách phần mềm mô phỏng (kèm `revision` kiểm soát xung đột). */
export function updateMachineSpecification(
  assetId: string,
  payload: MachineSpecification,
): Promise<MachineInformation> {
  return api<MachineInformation>(`/assets/${encodeURIComponent(assetId)}/specification`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

/** Thêm cùng một danh sách phần mềm mô phỏng vào nhiều máy được chọn. */
export function addBulkSoftware(payload: BulkSoftwareRequest): Promise<BulkSoftwareResult> {
  return api<BulkSoftwareResult>('/assets/software/bulk', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}
