/** Danh sách đuôi file chấp nhận trong thẻ `<input type="file">`. */
export const ALLOWED_UPLOAD_ACCEPT = '.doc,.docx,.xls,.xlsx,.ppt,.pptx,.pdf,.txt,.csv,.ini';

/** Biểu thức kiểm tra định dạng file được phép tải lên / lưu trữ trong profile mô phỏng (khớp `ServerFileValidator`). */
export const ALLOWED_UPLOAD_EXT_REGEX = /\.(docx?|xlsx?|pptx?|pdf|txt|csv)$/i;

/** Tên file cấu hình hệ thống đặc biệt duy nhất có đuôi `.ini` được phép lưu trữ. */
const SPECIAL_ALLOWED_FILENAME = 'desktop.ini';

/** Biểu thức kiểm tra định dạng văn bản được phép tạo mới và chỉnh sửa trực tiếp trên trình duyệt. */
export const EDITABLE_TEXT_EXT_REGEX = /\.(txt|csv)$/i;

/** Biểu thức kiểm tra định dạng PDF có thể xem trước trực tiếp bằng iframe. */
export const PDF_EXT_REGEX = /\.pdf$/i;

/** Giới hạn kỹ thuật tối đa cho mỗi file tải lên (8 MiB). */
export const MAX_UPLOAD_FILE_BYTES = 8 * 1024 * 1024;

/** Kích thước mỗi khối byte khi chuyển đổi sang chuỗi nhị phân (32 KiB) để tránh tràn call stack và nối chuỗi O(n²). */
const BASE64_CHUNK_SIZE = 0x8000;

/** Kiểm tra tên file có thuộc danh sách định dạng được phép hay không (chỉ nhận đúng `desktop.ini` với đuôi `.ini`). */
export function isAllowedUploadFile(filename: string): boolean {
  const trimmed = filename.trim();
  return (
    ALLOWED_UPLOAD_EXT_REGEX.test(trimmed) ||
    trimmed.toLowerCase() === SPECIAL_ALLOWED_FILENAME
  );
}

/** Mã hóa mảng byte sang chuỗi Base64 theo từng khối `0x8000` byte. */
export function encodeBytes(bytes: Uint8Array): string {
  const chunks: string[] = [];
  for (let offset = 0; offset < bytes.length; offset += BASE64_CHUNK_SIZE) {
    chunks.push(String.fromCharCode(...bytes.subarray(offset, offset + BASE64_CHUNK_SIZE)));
  }
  return btoa(chunks.join(''));
}

/** Kết quả xử lý nội dung file sau khi đọc từ profile máy. */
export type OpenedProfileFile =
  | { kind: 'text'; content: string }
  | { kind: 'pdf'; objectUrl: string }
  | { kind: 'download' };

/**
 * Giải mã nội dung Base64 và chọn cách mở phù hợp theo đuôi file:
 * - TXT/CSV: trả về văn bản UTF-8 để hiển thị trình soạn thảo.
 * - PDF: tạo Object URL để nhúng xem trước (người gọi chịu trách nhiệm `URL.revokeObjectURL`).
 * - Các định dạng khác: kích hoạt tải xuống tự động và giải phóng Object URL sau 1 giây.
 */
export function openProfileFileContent(base64: string, filename: string): OpenedProfileFile {
  const bytes = Uint8Array.from(atob(base64), char => char.charCodeAt(0));
  if (EDITABLE_TEXT_EXT_REGEX.test(filename)) {
    return { kind: 'text', content: new TextDecoder().decode(bytes) };
  }
  const isPdf = PDF_EXT_REGEX.test(filename);
  const blob = new Blob([bytes], { type: isPdf ? 'application/pdf' : 'application/octet-stream' });
  const objectUrl = URL.createObjectURL(blob);
  if (isPdf) {
    return { kind: 'pdf', objectUrl };
  }
  const link = document.createElement('a');
  link.href = objectUrl;
  link.download = filename;
  link.click();
  // Trì hoãn thu hồi Object URL để trình duyệt kịp khởi tạo lượt tải xuống.
  window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
  return { kind: 'download' };
}
