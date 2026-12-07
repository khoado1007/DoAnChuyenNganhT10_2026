import type { ProfileQuota, ReconciliationAudit } from '../types/quota';
import { api } from './http';

/** Lấy danh sách profile và thông tin quota hiện hành của các tài khoản nhân viên. */
export function listProfiles(signal?: AbortSignal): Promise<ProfileQuota[]> {
  return api<ProfileQuota[]>('/profiles', { signal });
}

/** Cập nhật hạn mức tổng số file (`maxFiles`) cho tài khoản gắn với profile. */
export function updateProfileQuota(profileId: string, maxFiles: number): Promise<void> {
  return api(`/profiles/${encodeURIComponent(profileId)}/quota`, {
    method: 'PUT',
    body: JSON.stringify({ maxFiles }),
  });
}

/** Yêu cầu đối soát metadata file cho profile Agent cũ khi thao tác bị gián đoạn. */
export function reconcileProfile(profileId: string): Promise<void> {
  return api(`/profiles/${encodeURIComponent(profileId)}/reconcile`, {
    method: 'POST',
    body: '{}',
  });
}

/** Lấy lịch sử các lượt đối soát quota của một profile Agent cũ. */
export function getReconciliationHistory(
  profileId: string,
  signal?: AbortSignal,
): Promise<ReconciliationAudit[]> {
  return api<ReconciliationAudit[]>(
    `/profiles/${encodeURIComponent(profileId)}/reconciliation-history`,
    { signal },
  );
}
