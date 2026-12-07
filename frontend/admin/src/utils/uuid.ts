/** Giao diện tối thiểu của Web Crypto dùng để sinh UUID v4. */
export interface CryptoUuidSource {
  randomUUID?: () => string;
  getRandomValues?: (values: Uint8Array) => Uint8Array;
}

/**
 * Tạo chuỗi UUID v4 bằng Web Crypto.
 * Hỗ trợ fallback qua `getRandomValues` cho trình duyệt chưa cài đặt `randomUUID()`.
 */
export function createUuid(source: CryptoUuidSource | undefined = globalThis.crypto): string {
  if (typeof source?.randomUUID === 'function') {
    return source.randomUUID();
  }
  if (typeof source?.getRandomValues !== 'function') {
    throw new Error('Trình duyệt không hỗ trợ bộ sinh số ngẫu nhiên bảo mật.');
  }

  const bytes = source.getRandomValues(new Uint8Array(16));
  // Đặt version 4 (0100) và variant RFC 4122 (10xx).
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = Array.from(bytes, value => value.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}
