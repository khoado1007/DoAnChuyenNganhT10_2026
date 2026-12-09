import type { FileDialogAction, ProfileFolder, WritableProfileFolder } from '../types/machine';
import type { StorageBackend } from '../types/quota';

/** Các thư mục làm việc cho phép ghi file trong profile máy. */
export const WRITABLE_FOLDERS: readonly WritableProfileFolder[] = ['Desktop', 'Documents'];

/** Nhãn hiển thị cho từng thư mục trong profile. */
export const FOLDER_LABELS: Record<ProfileFolder, string> = {
  Desktop: 'Desktop',
  Documents: 'Documents',
  RecycleBin: 'Thùng rác',
};

/** Màu Tag Ant Design theo tên thư mục ở trang Metadata file. */
export const FOLDER_COLORS: Record<string, string> = {
  Desktop: 'blue',
  Documents: 'cyan',
  RecycleBin: 'default',
};

/** Tùy chọn Select chỉ gồm các thư mục được phép ghi (Desktop, Documents). */
export const WRITABLE_FOLDER_OPTIONS: { value: WritableProfileFolder; label: string }[] =
  WRITABLE_FOLDERS.map(value => ({ value, label: FOLDER_LABELS[value] }));

/** Tùy chọn Select đầy đủ gồm cả Thùng rác (`RecycleBin`). */
export const FOLDER_OPTIONS: { value: ProfileFolder; label: string }[] = [
  ...WRITABLE_FOLDER_OPTIONS,
  { value: 'RecycleBin', label: FOLDER_LABELS.RecycleBin },
];

/** Chuyển tên thư mục kỹ thuật sang nhãn tiếng Việt (`RecycleBin` -> `'Thùng rác'`). */
export const folderLabel = (folder: string): string =>
  folder === 'RecycleBin' ? FOLDER_LABELS.RecycleBin : folder;

/** Nhãn kho lưu trữ hiển thị ở trang Quota tài khoản. */
export const STORAGE_BACKEND_LABELS: Record<StorageBackend, string> = {
  Server: 'Server mô phỏng',
  Agent: 'Agent cũ',
};

/** Màu Tag Ant Design theo kho lưu trữ ở trang Metadata file. */
export const STORAGE_BACKEND_COLORS: Record<string, string> = {
  Server: 'geekblue',
  Agent: 'purple',
};

/** Nhãn trạng thái chờ xử lý / đối soát cho profile Agent cũ. */
export const PENDING_STATE_LABELS: Record<string, string> = {
  Reconciling: 'Đang đối soát',
  Unknown: 'Cần đối soát',
};

/** Tiêu đề nút và modal cho các thao tác file trên Desktop mô phỏng. */
export const FILE_DIALOG_ACTION_LABELS: Record<FileDialogAction, string> = {
  create: 'Tạo tài liệu',
  rename: 'Đổi tên',
  move: 'Di chuyển',
  copy: 'Sao chép',
};

/** Nhãn tiếng Việt cho từng loại sự kiện trong lịch sử file trên máy (`MachineFileDetails`). */
export const MACHINE_FILE_ACTION_LABELS: Record<string, string> = {
  create: 'Tạo file',
  write: 'Cập nhật',
  rename: 'Đổi tên',
  move: 'Di chuyển',
  copy: 'Sao chép',
  delete: 'Chuyển vào thùng rác',
  restore: 'Khôi phục',
  purge: 'Xóa vĩnh viễn',
};
