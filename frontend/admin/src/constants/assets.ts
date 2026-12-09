import type { AssetStatus, AssetType, MachineLockState } from '../types/asset';
import type { AssignmentStatus } from '../types/assignment';

/** Nhãn tiếng Việt cho từng loại thiết bị / tài sản. */
export const ASSET_TYPE_LABELS: Record<AssetType, string> = {
  Desktop: 'Máy tính bàn',
  Laptop: 'Máy tính xách tay',
  Server: 'Máy chủ',
  Printer: 'Máy in',
  NetworkDevice: 'Thiết bị mạng',
  Other: 'Khác',
};

/** Danh sách tùy chọn Select cho loại tài sản. */
export const ASSET_TYPE_OPTIONS: { value: AssetType; label: string }[] = [
  { value: 'Desktop', label: ASSET_TYPE_LABELS.Desktop },
  { value: 'Laptop', label: ASSET_TYPE_LABELS.Laptop },
  { value: 'Server', label: ASSET_TYPE_LABELS.Server },
  { value: 'Printer', label: ASSET_TYPE_LABELS.Printer },
  { value: 'NetworkDevice', label: ASSET_TYPE_LABELS.NetworkDevice },
  { value: 'Other', label: ASSET_TYPE_LABELS.Other },
];

/** Nhãn vòng đời tài sản hiển thị trong trang quản trị Tài sản (`AssetsPage`). */
export const ASSET_STATUS_LABELS: Record<AssetStatus, string> = {
  Available: 'Sẵn sàng',
  Assigned: 'Đã cấp phát',
  UnderMaintenance: 'Bảo trì',
  Retired: 'Ngừng sử dụng',
  Disabled: 'Vô hiệu hóa',
};

/** Màu Tag Ant Design theo vòng đời tài sản (nguồn duy nhất cho `AssetStatusTag`). */
export const ASSET_STATUS_COLORS: Record<AssetStatus, string> = {
  Available: 'green',
  Assigned: 'blue',
  UnderMaintenance: 'orange',
  Retired: 'default',
  Disabled: 'red',
};

/**
 * Nhãn trạng thái tài sản trong không gian làm việc máy (`MachineWorkspace`).
 * Giữ nguyên cách diễn đạt `'Đã bàn giao'` và `'Mô phỏng'` theo giao diện người dùng hiện có.
 */
export const MACHINE_WORKSPACE_STATUS_LABELS: Record<string, string> = {
  simulated: 'Mô phỏng',
  Available: 'Sẵn sàng',
  Assigned: 'Đã bàn giao',
  UnderMaintenance: 'Bảo trì',
  Retired: 'Ngừng sử dụng',
  Disabled: 'Vô hiệu hóa',
};

/** Danh sách tùy chọn Select cho bộ lọc và biểu mẫu vòng đời tài sản. */
export const ASSET_STATUS_OPTIONS: { value: AssetStatus; label: string }[] = [
  { value: 'Available', label: ASSET_STATUS_LABELS.Available },
  { value: 'Assigned', label: ASSET_STATUS_LABELS.Assigned },
  { value: 'UnderMaintenance', label: ASSET_STATUS_LABELS.UnderMaintenance },
  { value: 'Retired', label: ASSET_STATUS_LABELS.Retired },
  { value: 'Disabled', label: ASSET_STATUS_LABELS.Disabled },
];

/** Nhãn trạng thái của từng lượt bàn giao / cấp phát tài sản. */
export const ASSIGNMENT_STATUS_LABELS: Record<AssignmentStatus, string> = {
  Active: 'Đang sử dụng',
  Returned: 'Đã trả',
  Revoked: 'Đã thu hồi',
};

/** Các loại tài sản hỗ trợ mô phỏng desktop, khai báo cấu hình và khóa bảo mật. */
export const SIMULATABLE_ASSET_TYPES: readonly AssetType[] = ['Desktop', 'Laptop', 'Server'];

/** Kiểm tra một loại tài sản có thuộc nhóm máy hỗ trợ mô phỏng và khóa máy hay không. */
export const isSimulatableAssetType = (type: AssetType): boolean =>
  SIMULATABLE_ASSET_TYPES.includes(type);

/** Các trạng thái vòng đời khiến máy không còn khả dụng để đăng nhập mô phỏng. */
export const UNAVAILABLE_MACHINE_STATUSES: readonly AssetStatus[] = [
  'Disabled',
  'Retired',
  'UnderMaintenance',
];

/** Thông tin hiển thị Tag trạng thái khóa máy (nhãn gọn cho bảng và nhãn chi tiết cho modal). */
export const LOCK_STATE_TAGS: Record<MachineLockState, { label: string; detailedLabel: string; color: string }> = {
  Unlocked: { label: 'Đang mở', detailedLabel: 'Đang mở', color: 'green' },
  Locking: { label: 'Đang khóa…', detailedLabel: 'Đang khóa…', color: 'orange' },
  Locked: { label: 'Đã khóa', detailedLabel: 'Đã khóa (AES-256-GCM)', color: 'red' },
  Unlocking: { label: 'Đang mở khóa…', detailedLabel: 'Đang mở khóa…', color: 'gold' },
};
