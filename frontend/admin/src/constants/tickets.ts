import type { TicketCategory, TicketFilters, TicketPriority, TicketStatus } from '../types/ticket';

/** Các trạng thái chính hiển thị trong bộ lọc ticket (khớp luồng hoạt động của backend). */
export const TICKET_STATUSES: readonly TicketStatus[] = ['Open', 'InProgress', 'Resolved', 'Closed'];

/** Danh sách đầy đủ các danh mục sự cố hợp lệ. */
export const TICKET_CATEGORIES: readonly TicketCategory[] = [
  'Hardware',
  'Software',
  'Network',
  'Account',
  'Storage',
  'Other',
];

/** Danh sách đầy đủ các mức độ ưu tiên hợp lệ. */
export const TICKET_PRIORITIES: readonly TicketPriority[] = ['Low', 'Medium', 'High', 'Critical'];

/** Nhãn tiếng Việt tương ứng với từng trạng thái ticket. */
export const TICKET_STATUS_LABELS: Record<TicketStatus, string> = {
  Open: 'Đang mở',
  Assigned: 'Đã phân công',
  InProgress: 'Đang xử lý',
  Resolved: 'Đã xử lý',
  Closed: 'Đã đóng',
  Cancelled: 'Đã hủy',
};

/** Màu Tag Ant Design tương ứng với từng trạng thái ticket. */
export const TICKET_STATUS_COLORS: Record<TicketStatus, string> = {
  Open: 'gold',
  Assigned: 'cyan',
  InProgress: 'blue',
  Resolved: 'green',
  Closed: 'default',
  Cancelled: 'red',
};

/** Nhãn tiếng Việt tương ứng với từng mức ưu tiên ticket. */
export const TICKET_PRIORITY_LABELS: Record<TicketPriority, string> = {
  Low: 'Thấp',
  Medium: 'Trung bình',
  High: 'Cao',
  Critical: 'Khẩn cấp',
};

/** Màu Tag Ant Design tương ứng với từng mức ưu tiên ticket. */
export const TICKET_PRIORITY_COLORS: Record<TicketPriority, string> = {
  Low: 'default',
  Medium: 'blue',
  High: 'orange',
  Critical: 'red',
};

/** Nhãn tiếng Việt tương ứng với từng danh mục ticket. */
export const TICKET_CATEGORY_LABELS: Record<TicketCategory, string> = {
  Hardware: 'Phần cứng',
  Software: 'Phần mềm',
  Network: 'Mạng',
  Account: 'Tài khoản',
  Storage: 'Lưu trữ',
  Other: 'Khác',
};

/** Tùy chọn Select cho bộ lọc trạng thái ticket. */
export const TICKET_STATUS_OPTIONS = TICKET_STATUSES.map(value => ({
  value,
  label: TICKET_STATUS_LABELS[value],
}));

/** Tùy chọn Select cho danh mục sự cố. */
export const TICKET_CATEGORY_OPTIONS = TICKET_CATEGORIES.map(value => ({
  value,
  label: TICKET_CATEGORY_LABELS[value],
}));

/** Tùy chọn Select cho mức ưu tiên ticket. */
export const TICKET_PRIORITY_OPTIONS = TICKET_PRIORITIES.map(value => ({
  value,
  label: TICKET_PRIORITY_LABELS[value],
}));

/** Giá trị mặc định (rỗng) cho bộ lọc danh sách ticket. */
export const EMPTY_TICKET_FILTERS: TicketFilters = {
  search: '',
  status: '',
  category: '',
  priority: '',
};

/** Số lượng ticket mặc định trên mỗi trang. */
export const TICKET_PAGE_SIZE = 20;

/** Lấy nhãn tiếng Việt của trạng thái ticket. */
export const statusLabel = (status: TicketStatus): string => TICKET_STATUS_LABELS[status] ?? status;

/** Lấy màu Tag Ant Design theo trạng thái ticket. */
export const statusColor = (status: TicketStatus): string => TICKET_STATUS_COLORS[status] ?? 'default';

/** Lấy nhãn tiếng Việt của mức ưu tiên ticket. */
export const priorityLabel = (priority: TicketPriority): string => TICKET_PRIORITY_LABELS[priority] ?? priority;

/** Lấy màu Tag Ant Design theo mức ưu tiên ticket. */
export const priorityColor = (priority: TicketPriority): string => TICKET_PRIORITY_COLORS[priority] ?? 'default';

/** Lấy nhãn tiếng Việt của danh mục ticket. */
export const categoryLabel = (category: TicketCategory): string => TICKET_CATEGORY_LABELS[category] ?? category;

/** Thông tin bước chuyển trạng thái tiếp theo cho Admin hoặc Kỹ thuật viên. */
export interface NextTicketAction {
  status: TicketStatus;
  label: string;
  needsResolution: boolean;
}

/**
 * Xác định bước chuyển trạng thái tiếp theo hợp lệ.
 * Backend chỉ hỗ trợ luồng tuyến tính `Open -> InProgress -> Resolved -> Closed`,
 * kèm ngoại lệ mở lại `Resolved -> InProgress` (được xử lý bởi nút riêng và endpoint reopen).
 */
export function nextTicketAction(status: TicketStatus): NextTicketAction | null {
  switch (status) {
    case 'Open':
      return { status: 'InProgress', label: 'Bắt đầu xử lý', needsResolution: false };
    case 'InProgress':
      return { status: 'Resolved', label: 'Hoàn tất xử lý', needsResolution: true };
    case 'Resolved':
      return { status: 'Closed', label: 'Đóng ticket', needsResolution: false };
    default:
      return null;
  }
}
