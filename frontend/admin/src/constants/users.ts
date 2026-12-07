import type { UserRole, UserStatus } from '../types/auth';

/** Mật khẩu mặc định khi quản trị viên tạo mới hoặc đặt lại tài khoản. */
export const INITIAL_USER_PASSWORD = '12345Az@';

/** Nhãn tiếng Việt tương ứng với từng vai trò người dùng. */
export const USER_ROLE_LABELS: Record<UserRole, string> = {
  Admin: 'Quản trị viên',
  Technician: 'Kỹ thuật viên',
  Employee: 'Nhân viên',
};

/** Màu Tag Ant Design theo vai trò người dùng. */
export const USER_ROLE_COLORS: Record<UserRole, string> = {
  Admin: 'gold',
  Technician: 'cyan',
  Employee: 'default',
};

/** Danh sách vai trò quản trị viên có thể gán khi tạo hoặc chỉnh sửa tài khoản. */
export const ASSIGNABLE_ROLE_OPTIONS: { value: Exclude<UserRole, 'Admin'>; label: string }[] = [
  { value: 'Employee', label: USER_ROLE_LABELS.Employee },
  { value: 'Technician', label: USER_ROLE_LABELS.Technician },
];

/** Nhãn tiếng Việt tương ứng với từng trạng thái tài khoản. */
export const USER_STATUS_LABELS: Record<UserStatus, string> = {
  Active: 'Hoạt động',
  Locked: 'Đã khóa',
  Inactive: 'Ngừng hoạt động',
};

/** Màu Tag Ant Design theo trạng thái tài khoản. */
export const USER_STATUS_COLORS: Record<UserStatus, string> = {
  Active: 'green',
  Locked: 'default',
  Inactive: 'default',
};

/** Danh sách tùy chọn Select cho trạng thái tài khoản. */
export const USER_STATUS_OPTIONS: { value: UserStatus; label: string }[] = [
  { value: 'Active', label: USER_STATUS_LABELS.Active },
  { value: 'Locked', label: USER_STATUS_LABELS.Locked },
  { value: 'Inactive', label: USER_STATUS_LABELS.Inactive },
];
