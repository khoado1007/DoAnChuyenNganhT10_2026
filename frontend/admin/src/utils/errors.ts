/**
 * Trích xuất thông điệp lỗi an toàn từ giá trị bắt được trong khối `catch`.
 * Tránh ép kiểu `as Error` không an toàn khi ngoại lệ không phải thực thể `Error`.
 */
export function getErrorMessage(cause: unknown, fallback = 'Đã xảy ra lỗi không xác định.'): string {
  if (cause instanceof Error && cause.message) {
    return cause.message;
  }
  if (typeof cause === 'string' && cause.trim()) {
    return cause;
  }
  return fallback;
}
