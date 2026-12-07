/** Trạng thái vòng đời của yêu cầu hỗ trợ (ticket). */
export type TicketStatus = 'Open' | 'Assigned' | 'InProgress' | 'Resolved' | 'Closed' | 'Cancelled';

/** Mức độ ưu tiên của ticket. */
export type TicketPriority = 'Low' | 'Medium' | 'High' | 'Critical';

/** Danh mục phân loại sự cố của ticket. */
export type TicketCategory = 'Hardware' | 'Software' | 'Network' | 'Account' | 'Storage' | 'Other';

/** Dòng dữ liệu ticket hiển thị trong bảng danh sách. */
export interface TicketListItem {
  id: string;
  ticketNumber: string;
  title: string;
  category: TicketCategory;
  priority: TicketPriority;
  status: TicketStatus;
  createdByName: string;
  assignedToName?: string | null;
  createdAt: string;
  updatedAt: string | null;
  assetId?: string | null;
  assetCode?: string | null;
  assetName?: string | null;
}

/** Bình luận hoặc ghi chú nội bộ gắn với một ticket. */
export interface TicketComment {
  id: string;
  authorUsername: string;
  content: string;
  isInternal: boolean;
  createdAt: string;
}

/** Bản ghi lịch sử thay đổi trạng thái hoặc phân công ticket. */
export interface TicketHistory {
  fromStatus: TicketStatus;
  toStatus: TicketStatus;
  changedByUsername: string;
  note: string | null;
  changedAt: string;
}

/** Thông tin chi tiết đầy đủ của một ticket. */
export interface TicketDetail extends TicketListItem {
  description: string;
  createdByUserId: string;
  assignedToUserId?: string | null;
  assignedToName: string | null;
  resolvedAt: string | null;
  resolution: string | null;
  comments: TicketComment[];
  history: TicketHistory[];
}

/** Bộ lọc trạng thái / danh mục / ưu tiên / tìm kiếm cho danh sách ticket. */
export interface TicketFilters {
  search: string;
  status: TicketStatus | '';
  category: TicketCategory | '';
  priority: TicketPriority | '';
}

/** Tham số truy vấn API danh sách ticket. */
export interface TicketListQuery {
  page?: number;
  pageSize?: number;
  search?: string;
  status?: TicketStatus | '';
  category?: TicketCategory | '';
  priority?: TicketPriority | '';
  assetId?: string;
}

/** Payload tạo ticket mới của nhân viên. */
export interface CreateTicketRequest {
  title: string;
  description: string;
  category: TicketCategory;
  priority: TicketPriority;
  assetId?: string | null;
}

/** Payload phân công hoặc hủy phân công kỹ thuật viên. */
export interface AssignTicketRequest {
  assignedToUserId: string | null;
  note: string | null;
}

/** Payload chuyển trạng thái xử lý ticket. */
export interface UpdateTicketStatusRequest {
  status: TicketStatus;
  resolution?: string | null;
  note: string | null;
}

/** Payload nhân viên mở lại ticket đã xử lý. */
export interface ReopenTicketRequest {
  note: string;
}

/** Payload thêm bình luận hoặc ghi chú nội bộ vào ticket. */
export interface AddTicketCommentRequest {
  content: string;
  isInternal?: boolean;
}
