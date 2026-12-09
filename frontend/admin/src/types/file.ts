/** Metadata một file trong profile nhân viên ở trang quản trị (chỉ đọc, không chứa nội dung). */
export interface AdminFile {
  id: string;
  profileId: string;
  userId: string;
  userName: string | null;
  assetId: string;
  assetName: string | null;
  folder: string;
  name: string;
  extension: string;
  sizeBytes: number;
  storageBackend: string;
}

/** Tham số lọc và phân trang danh sách metadata file. */
export interface AdminFileQuery {
  page: number;
  pageSize: number;
  userId?: string;
  assetId?: string;
  folder?: string;
}

/** Bản ghi nhật ký kiểm toán dành cho quản trị viên (file, khóa máy và quản trị). */
export interface AuditLogRow {
  id: string;
  actorId: string | null;
  actorName: string | null;
  action: string;
  resourceId: string;
  createdAt: string;
  targetLabel?: string | null;
  details?: string | null;
}

/** Tham số lọc và phân trang nhật ký thao tác file. */
export interface AuditLogQuery {
  page: number;
  pageSize: number;
  from?: string;
  to?: string;
  action?: string;
  actorId?: string;
}
