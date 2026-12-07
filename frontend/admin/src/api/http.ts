import { isDemoMode } from '../demo/mode';
import { createApiClient } from './client';
import { createDeviceSessionStore } from './device-session';

const TOKEN_STORAGE_KEY = isDemoMode ? 'itdesk.previewAccessToken' : 'itdesk.accessToken';
const DEVICE_SESSION_STORAGE_KEY = isDemoMode ? 'itdesk.previewDeviceSession' : 'itdesk.deviceSession';

/** Tên sự kiện `window` được phát khi máy chủ trả HTTP 401 cho token đang dùng. */
export const sessionExpiredEvent = 'itdesk:session-expired';

/** Kho lưu tham chiếu phiên làm việc trên máy công ty theo từng tab trình duyệt. */
export const deviceSessions = createDeviceSessionStore(sessionStorage, DEVICE_SESSION_STORAGE_KEY);

/** Đọc access token đang lưu trong `sessionStorage` của tab hiện tại. */
export const getToken = (): string | null => sessionStorage.getItem(TOKEN_STORAGE_KEY);

/** Lưu access token mới vào `sessionStorage` của tab hiện tại. */
export const setToken = (token: string): void => {
  sessionStorage.setItem(TOKEN_STORAGE_KEY, token);
};

/** Xóa access token và tham chiếu phiên máy để kết thúc phiên cục bộ. */
export function clearSession(): void {
  sessionStorage.removeItem(TOKEN_STORAGE_KEY);
  deviceSessions.clear();
}

/**
 * Chuẩn hóa base URL để khi người dùng cấu hình domain Render có hoặc không có `/api`
 * ở cuối đều trỏ đúng tiền tố API.
 */
const rawApiBase = (import.meta.env.VITE_API_BASE_URL || '/api').trim().replace(/\/+$/, '');
const apiBaseUrl =
  /^https?:\/\//i.test(rawApiBase) && !rawApiBase.endsWith('/api')
    ? `${rawApiBase}/api`
    : rawApiBase;

/** Promise singleton giữ instance demo fetch trong bộ nhớ, tránh khởi tạo trùng khi request song song. */
let demoFetchPromise: Promise<typeof fetch> | null = null;

/**
 * Tải lười (lazy import) `demo/server` chỉ khi `isDemoMode === true`,
 * giúp Vite tách toàn bộ mã máy chủ demo khỏi bundle sản phẩm chính.
 */
async function lazyDemoFetch(input: RequestInfo | URL, init?: RequestInit): Promise<Response> {
  if (!demoFetchPromise) {
    demoFetchPromise = import('../demo/server').then(module => module.createDemoFetch());
  }
  const demoFetch = await demoFetchPromise;
  return demoFetch(input, init);
}

/**
 * Thực thể HTTP client dùng nội bộ trong tầng `src/api/`.
 * Các trang và hook bên ngoài phải gọi qua hàm dịch vụ theo domain thay vì dùng trực tiếp `api`.
 */
export const api = createApiClient(
  apiBaseUrl,
  getToken,
  () => {
    clearSession();
    window.dispatchEvent(new Event(sessionExpiredEvent));
  },
  isDemoMode ? lazyDemoFetch : fetch,
);
