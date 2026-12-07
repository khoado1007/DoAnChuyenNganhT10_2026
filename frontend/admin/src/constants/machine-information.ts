import type { Software, SoftwareKind } from '../types/machine-information';

/** Nhãn tiếng Việt cho các trường thông tin tài sản trong tab Chi tiết máy. */
export const ASSET_DETAIL_LABELS = {
  assetCode: 'Mã tài sản',
  name: 'Tên máy',
  status: 'Trạng thái mô phỏng',
  serialNumber: 'Serial',
  manufacturer: 'Hãng sản xuất',
  model: 'Model',
  createdAt: 'Ngày tạo',
  updatedAt: 'Cập nhật gần nhất',
} as const;

/** Nhãn tiếng Việt cho các trường cấu hình phần cứng / hệ điều hành mô phỏng. */
export const specificationLabels = {
  operatingSystem: 'Hệ điều hành',
  processor: 'Bộ xử lý',
  memoryGb: 'RAM (GB)',
  diskTotalGb: 'Tổng ổ đĩa (GB)',
  diskFreeGb: 'Ổ đĩa còn trống (GB)',
  diskEncryption: 'Mã hóa ổ đĩa',
  collectorVersion: 'Phiên bản bộ thu thập',
  privateIp: 'IP nội bộ',
  publicIp: 'IP công khai',
  lastRestartedAt: 'Khởi động lại gần nhất',
} as const;

/** Định dạng giá trị thuộc tính máy, hiển thị `'Chưa khai báo'` nếu trống hoặc `Có`/`Không` với boolean. */
export function displayValue(value: unknown): string {
  if (value === null || value === undefined || value === '') {
    return 'Chưa khai báo';
  }
  if (typeof value === 'boolean') {
    return value ? 'Có' : 'Không';
  }
  return String(value);
}

/** Định dạng giá trị ngày giờ thuộc tính máy sang `vi-VN`, trả về `'Chưa khai báo'` nếu rỗng. */
export function displayDate(value: unknown): string {
  return value ? new Date(String(value)).toLocaleString('vi-VN') : 'Chưa khai báo';
}

/** Danh sách tùy chọn Select cho phân loại phần mềm khai báo trên máy. */
export const softwareKinds: { value: SoftwareKind; label: string }[] = [
  { value: 'App', label: 'Ứng dụng (App)' },
  { value: 'Service', label: 'Dịch vụ (Service)' },
];

/** Chuyển mã phân loại phần mềm (`App` / `Service`) sang nhãn hiển thị tiếng Việt. */
export function softwareKindLabel(kind: Software['kind']): string {
  return softwareKinds.find(option => option.value === kind)?.label ?? 'Chưa phân loại';
}
