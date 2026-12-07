import type { UserRole, UserStatus } from './auth';

export type { UserResponse, UserRole, UserStatus } from './auth';

/** Dữ liệu tạo tài khoản mới từ cổng quản trị. */
export interface CreateUserRequest {
  username: string;
  email: string;
  fullName: string;
  password: string;
  department: string;
  role: UserRole;
}

/** Dữ liệu cập nhật thông tin, vai trò hoặc trạng thái tài khoản. */
export interface UpdateUserRequest {
  email: string;
  fullName: string;
  department: string;
  role: UserRole;
  status: UserStatus;
}

/** Tham số truy vấn danh sách tài khoản có phân trang. */
export interface UserListQuery {
  page?: number;
  pageSize?: number;
  search?: string;
}
