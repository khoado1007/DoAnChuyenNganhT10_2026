import type { PagedResult } from './api';

/** Thư mục cho phép tạo, chỉnh sửa, di chuyển hoặc sao chép file trong profile. */
export type WritableProfileFolder = 'Desktop' | 'Documents';

/** Tất cả thư mục hiển thị trong File Manager mô phỏng. */
export type ProfileFolder = WritableProfileFolder | 'RecycleBin';

/** Thông tin tóm tắt một máy công ty có thể chọn đăng nhập. */
export interface Machine {
  id: string;
  assetCode: string;
  name: string;
  mode: string;
  locked?: boolean;
}

/** Tham chiếu tối thiểu của phiên làm việc trên một máy cụ thể. */
export interface DeviceSessionRef {
  deviceId: string;
  sessionId: string;
}

/** Thông tin phiên làm việc đầy đủ sau khi đăng nhập máy. */
export interface DeviceSession extends DeviceSessionRef {
  profileId: string;
  domainId: string;
  deviceName: string;
}

/** Metadata một file nằm trong profile cá nhân trên máy. */
export interface ProfileFile {
  fileId: string;
  name: string;
  folder: string;
  sizeBytes: number;
  extension: string;
}

/** Trạng thái hạn mức số lượng file của tài khoản trên toàn hệ thống. */
export interface ProfileQuotaSummary {
  maxFiles: number;
  usedFiles: number;
  reservedFiles: number;
  remainingFiles: number;
  overQuota: boolean;
  exempt?: boolean;
}

/** Ảnh chụp profile trả về sau khi khôi phục phiên hoặc thực thi thao tác file. */
export interface MachineProfile extends DeviceSession {
  files: ProfileFile[];
  quota: ProfileQuotaSummary;
  contentBase64?: string | null;
}

interface BaseFileOperation {
  /** Mã idempotency giúp thử lại an toàn khi gặp lỗi mạng không rõ kết quả. */
  requestId?: string;
}

/** Hợp nhất phân biệt theo `kind` cho mọi thao tác file trên profile mô phỏng. */
export type FileOperation =
  | (BaseFileOperation & { kind: 'ensure'; folder: WritableProfileFolder })
  | (BaseFileOperation & { kind: 'list'; folder: ProfileFolder })
  | (BaseFileOperation & { kind: 'create'; folder: WritableProfileFolder; name: string; contentBase64: string })
  | (BaseFileOperation & { kind: 'read'; fileId: string })
  | (BaseFileOperation & { kind: 'write'; fileId: string; contentBase64: string })
  | (BaseFileOperation & { kind: 'rename'; fileId: string; newName: string })
  | (BaseFileOperation & { kind: 'move'; fileId: string; targetFolder: WritableProfileFolder })
  | (BaseFileOperation & { kind: 'copy'; fileId: string; newName: string; targetFolder: WritableProfileFolder })
  | (BaseFileOperation & { kind: 'delete'; fileId: string })
  | (BaseFileOperation & { kind: 'restore'; fileId: string; targetFolder: WritableProfileFolder })
  | (BaseFileOperation & { kind: 'purge'; fileId: string });

/** Hành động mở hộp thoại nhập tên/thư mục đích trong File Manager. */
export type FileDialogAction = 'create' | 'rename' | 'move' | 'copy';

/** Dòng thông tin file tổng hợp trên một máy (tab Chi tiết). */
export interface MachineFileInfo {
  name: string;
  extension: string;
  folder: string;
  sizeBytes: number;
  owner: string;
}

/** Dòng lịch sử thao tác file trên một máy (tab Chi tiết). */
export interface MachineFileEvent {
  fileName: string | null;
  kind: string;
  completedAt: string;
  owner: string;
}

/** Phản hồi phân trang danh sách file và lịch sử file của máy. */
export interface MachineFileDetailsResponse {
  files: PagedResult<MachineFileInfo>;
  history: PagedResult<MachineFileEvent>;
}

/** Thông tin xác nhận của Admin khi nhân viên yêu cầu xóa phần mềm mô phỏng. */
export interface RemoveSoftwareApproval {
  adminUsername: string;
  adminPassword: string;
  revision: string;
}
