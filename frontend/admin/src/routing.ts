import { isAdminSection, type AdminSection } from './constants/admin-sections';
import type { UserRole } from './types/auth';

export type { AdminSection };

/** Kết quả phân giải đường dẫn sau khi kiểm tra vai trò người dùng. */
export type Route =
  | { kind: 'admin'; section: AdminSection }
  | { kind: 'portal' | 'forbidden' | 'not-found' };

/** Đường dẫn mặc định chuyển hướng từ trang gốc `/` khi người dùng chưa đăng nhập. */
export const anonymousLandingPath = '/employee';

/** Kiểm tra đường dẫn có thuộc khu vực quản trị `/admin` hay không. */
export const isAdminPath = (pathname: string): boolean =>
  pathname === '/admin' || pathname.startsWith('/admin/');

/** Kiểm tra đường dẫn có thuộc luồng chọn máy và desktop mô phỏng hay không. */
export const isMachinePath = (path: string): boolean =>
  ['/', '/employee', '/employee/', '/machines'].includes(path) || path.startsWith('/machines/');

/** Trích xuất `deviceId` từ đường dẫn `/machines/:deviceId/...`; trả chuỗi rỗng nếu không có. */
export const parseMachineDeviceId = (pathname: string): string =>
  pathname.startsWith('/machines/') ? pathname.split('/')[2] ?? '' : '';

/** Chính sách cổng đăng nhập phía UI; quyền truy cập API thực tế vẫn do backend kiểm tra. */
export const canUseLoginPortal = (admin: boolean, role: UserRole): boolean =>
  admin ? role === 'Admin' : role === 'Employee' || role === 'Technician';

/** Trả về đường dẫn trang chủ tương ứng với vai trò người dùng. */
export const homeForRole = (role: UserRole): string => `/${role.toLowerCase()}`;

/**
 * Phân giải đường dẫn và kiểm tra quyền truy cập theo vai trò.
 * @param path Đường dẫn cần kiểm tra.
 * @param role Vai trò của người dùng hiện tại.
 */
export function resolveRoute(path: string, role: UserRole): Route {
  const normalized = path.replace(/\/+$/, '') || '/';
  const segments = normalized.split('/').filter(Boolean);
  const group = segments[0];

  if (!['admin', 'employee', 'technician'].includes(group)) {
    return { kind: 'not-found' };
  }
  if (`/${group}` !== homeForRole(role)) {
    return { kind: 'forbidden' };
  }
  if (role !== 'Admin') {
    const isPortalRoute =
      segments.length === 1 || (segments.length === 2 && segments[1] === 'tickets');
    return { kind: isPortalRoute ? 'portal' : 'not-found' };
  }

  const section = segments[1] || 'overview';
  if (segments.length > 2 || !isAdminSection(section)) {
    return { kind: 'not-found' };
  }
  return { kind: 'admin', section };
}

/**
 * Chọn điểm đến sau đăng nhập, chỉ giữ lại đường dẫn ban đầu nếu người dùng có quyền truy cập.
 * @param path Đường dẫn ban đầu trước khi đăng nhập.
 * @param role Vai trò của người dùng vừa đăng nhập.
 */
export function destinationAfterLogin(path: string, role: UserRole): string {
  const route = resolveRoute(path, role);
  return route.kind === 'admin' || route.kind === 'portal' ? path : homeForRole(role);
}
