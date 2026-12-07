/**
 * Chuẩn hóa chuỗi thời gian từ API về định dạng UTC có hậu tố `Z` nếu chưa có múi giờ.
 * Backend .NET đôi khi trả DateTime UTC không kèm `Z`; thêm `Z` để trình duyệt đổi đúng sang giờ nội địa.
 */
export function asUtcIso(value: string): string {
  if (value.endsWith('Z') || value.includes('+') || /[+-]\d{2}:?\d{2}$/.test(value)) {
    return value;
  }
  return `${value}Z`;
}

/** Định dạng chuỗi thời điểm UTC từ API sang ngày giờ tiếng Việt (`vi-VN`). */
export function formatDateTime(value: string): string {
  return new Date(asUtcIso(value)).toLocaleString('vi-VN');
}

/** Định dạng dung lượng byte sang chuỗi ngắn gọn (B, KB, MB). */
export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1048576) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / 1048576).toFixed(1)} MB`;
}

/** Chuyển mốc thời gian ISO sang giá trị `YYYY-MM-DDTHH:mm` theo múi giờ cục bộ cho input `datetime-local`. */
export function toLocalIsoDate(value: string | null): string | undefined {
  if (!value) return undefined;
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return undefined;
  return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}

/** Chuẩn hóa chuỗi tùy chọn: cắt khoảng trắng hai đầu, trả `null` nếu rỗng. */
export function toOptionalText(value?: string | null): string | null {
  const trimmed = value?.trim();
  return trimmed ? trimmed : null;
}
