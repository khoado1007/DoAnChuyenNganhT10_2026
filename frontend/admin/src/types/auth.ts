/** Vai trò người dùng trong hệ thống. */
export type UserRole = 'Admin' | 'Technician' | 'Employee';

/** Trạng thái hoạt động của tài khoản người dùng. */
export type UserStatus = 'Active' | 'Locked' | 'Inactive';

/** Thông tin hồ sơ tài khoản trả về từ API. */
export interface UserResponse {
  id: string;
  username: string;
  email: string;
  fullName: string;
  department: string;
  role: UserRole;
  status: UserStatus;
  createdAt: string;
}

/** Dữ liệu gửi lên khi đăng nhập. */
export interface LoginRequest {
  username: string;
  password: string;
}

/** Phản hồi đăng nhập gồm access token và hồ sơ người dùng. */
export interface AuthResponse {
  accessToken: string;
  user: UserResponse;
}

/** Dữ liệu gửi lên khi nhân viên tự đổi mật khẩu. */
export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

/** Chính sách và trạng thái nhắc đổi mật khẩu của tài khoản hiện tại. */
export interface PasswordPolicy {
  required: boolean;
  deadline: string | null;
  reminderDay: number | null;
}
