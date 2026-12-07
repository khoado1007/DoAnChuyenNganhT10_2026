/** Loại kho lưu trữ của một profile máy. */
export type StorageBackend = 'Server' | 'Agent';

/** Thông tin quota và tình trạng sử dụng file của một profile. */
export interface ProfileQuota {
  profileId: string;
  userId?: string;
  username: string;
  deviceId?: string;
  deviceName: string;
  maxFiles: number;
  usedFiles: number;
  reservedFiles?: number;
  pendingState?: string | null;
  storageBackend?: StorageBackend;
}

/** Nhóm tất cả profile theo từng tài khoản để quản lý quota dùng chung. */
export interface AccountQuota {
  username: string;
  profiles: ProfileQuota[];
  used: number;
  reserved: number;
}

/** Bản ghi lịch sử đối soát quota cho profile Agent cũ. */
export interface ReconciliationAudit {
  createdAt: string;
  action: string;
  actor: string | null;
}
