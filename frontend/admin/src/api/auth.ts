import type {
  AuthResponse,
  ChangePasswordRequest,
  LoginRequest,
  PasswordPolicy,
  UserResponse,
} from '../types/auth';
import { api, clearSession, deviceSessions, getToken, sessionExpiredEvent, setToken } from './http';

export { clearSession, deviceSessions, getToken, sessionExpiredEvent };

/**
 * Đăng nhập bằng tên đăng nhập và mật khẩu, đồng thời lưu access token vào session của tab.
 * @param values Thông tin xác thực do người dùng cung cấp.
 */
export async function login(values: LoginRequest): Promise<UserResponse> {
  const result = await api<AuthResponse>('/auth/login', {
    method: 'POST',
    body: JSON.stringify(values),
  });
  deviceSessions.clear();
  setToken(result.accessToken);
  return result.user;
}

/** Lấy hồ sơ người dùng của phiên hiện tại; hỗ trợ hủy request qua `AbortSignal`. */
export function getCurrentUser(signal?: AbortSignal): Promise<UserResponse> {
  return api<UserResponse>('/auth/me', { signal });
}

/** Đổi mật khẩu của nhân viên đang đăng nhập. */
export function changePassword(values: ChangePasswordRequest): Promise<void> {
  return api('/auth/change-password', {
    method: 'POST',
    body: JSON.stringify(values),
  });
}

/** Kiểm tra chính sách và mốc nhắc đổi mật khẩu của tài khoản hiện tại. */
export function getPasswordPolicy(signal?: AbortSignal): Promise<PasswordPolicy> {
  return api<PasswordPolicy>('/auth/password-policy', { signal });
}

/** Ghi nhận người dùng bỏ qua lời nhắc đổi mật khẩu cho ngày chỉ định. */
export function skipPasswordReminder(day: number): Promise<void> {
  return api('/auth/password-reminder', {
    method: 'POST',
    body: JSON.stringify({ day }),
  });
}
