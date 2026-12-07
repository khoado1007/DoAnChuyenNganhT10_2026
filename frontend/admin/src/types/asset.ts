/** Phân loại thiết bị / tài sản CNTT. */
export type AssetType = 'Desktop' | 'Laptop' | 'Server' | 'Printer' | 'NetworkDevice' | 'Other';

/** Trạng thái vòng đời của tài sản. */
export type AssetStatus = 'Available' | 'Assigned' | 'UnderMaintenance' | 'Retired' | 'Disabled';

/** Trạng thái khóa bảo mật và mã hóa dữ liệu trên máy trạm. */
export type MachineLockState = 'Unlocked' | 'Locking' | 'Locked' | 'Unlocking';

/** Dữ liệu chi tiết chung khi tạo hoặc cập nhật tài sản. */
export interface AssetDetailsInput {
  name: string;
  type?: AssetType;
  serialNumber?: string;
  manufacturer?: string;
  model?: string;
  location?: string;
  notes?: string;
}

/** Dữ liệu gửi lên khi tạo tài sản mới. */
export interface CreateAssetRequest extends AssetDetailsInput {
  assetCode: string;
}

/** Dữ liệu gửi lên khi cập nhật tài sản hiện có. */
export interface UpdateAssetRequest extends AssetDetailsInput {
  type: AssetType;
  status: AssetStatus;
}

/** Tham số tìm kiếm và lọc danh sách tài sản. */
export interface AssetSearchQuery {
  page?: number;
  pageSize?: number;
  search?: string;
  status?: AssetStatus;
}

/** Thông tin tài sản trả về từ API. */
export interface AssetResponse {
  id: string;
  assetCode: string;
  name: string;
  type: AssetType;
  status: AssetStatus;
  serialNumber: string;
  manufacturer: string;
  model: string;
  location: string;
  notes: string;
  createdAt: string;
  updatedAt: string | null;
  lockState?: MachineLockState;
  lockedAt?: string | null;
  lockReason?: string | null;
}

/** Tóm tắt thông tin khóa máy trả về từ endpoint lock/unlock. */
export interface MachineLockResponse {
  assetId: string;
  lockState: MachineLockState;
  locked: boolean;
  lockedAt: string | null;
  lockedById: string | null;
  lockedByName: string | null;
  reason: string | null;
  encryptedFiles: number;
}
