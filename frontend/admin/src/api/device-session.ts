import type { DeviceSessionRef } from '../types/machine';

/** Kho lưu trữ tối thiểu phục vụ đọc/ghi/xóa tham chiếu phiên máy trong tab. */
export type MinimalStorage = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>;

/**
 * Tạo bộ lưu trữ tham chiếu phiên máy (`deviceId`, `sessionId`) trong `sessionStorage`.
 * Chỉ giữ mã tham chiếu phía client; API luôn xác minh quyền trước khi mở lại profile.
 */
export function createDeviceSessionStore(storage: MinimalStorage, key: string) {
  return {
    /** Đọc tham chiếu phiên hợp lệ (tùy chọn kiểm tra khớp `deviceId`). */
    read(deviceId?: string): DeviceSessionRef | null {
      try {
        const value = JSON.parse(storage.getItem(key) || 'null') as Partial<DeviceSessionRef> | null;
        if (
          typeof value?.deviceId === 'string' &&
          (!deviceId || value.deviceId === deviceId) &&
          typeof value.sessionId === 'string' &&
          value.sessionId.length > 0
        ) {
          return { deviceId: value.deviceId, sessionId: value.sessionId };
        }
      } catch {
        storage.removeItem(key);
      }
      return null;
    },

    /** Lưu tham chiếu phiên máy vào storage của tab hiện tại. */
    save(value: DeviceSessionRef): void {
      storage.setItem(key, JSON.stringify({ deviceId: value.deviceId, sessionId: value.sessionId }));
    },

    /** Xóa tham chiếu phiên máy khỏi storage. */
    clear(): void {
      storage.removeItem(key);
    },
  };
}
