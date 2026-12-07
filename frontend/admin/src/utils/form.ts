import type { FormInstance } from 'antd';
import { ApiError } from '../api/client';

/**
 * Gắn chi tiết lỗi xác thực theo từng trường từ `ApiError.errors` vào biểu mẫu Ant Design.
 * @param form Thực thể Form của Ant Design.
 * @param cause Ngoại lệ bắt được từ lệnh gọi API.
 * @param fields Danh sách tên trường hợp lệ trên biểu mẫu.
 */
export function applyApiFieldErrors<T extends object>(
  form: FormInstance<T>,
  cause: unknown,
  fields: readonly (keyof T & string)[],
): void {
  if (!(cause instanceof ApiError) || !cause.errors) return;
  const fieldErrors = fields
    .filter(name => Boolean(cause.errors?.[name]))
    .map(name => ({ name: name as never, errors: cause.errors![name] }));
  if (fieldErrors.length > 0) {
    form.setFields(fieldErrors);
  }
}

/**
 * Tạo callback đóng modal chỉ cho phép thực thi khi không có thao tác đang chạy (`busy === false`).
 */
export function modalCloseGuard(busy: boolean, onClose: () => void): () => void {
  return () => {
    if (!busy) {
      onClose();
    }
  };
}
