/** Mã định danh duy nhất cho từng phân mục trong khu vực quản trị `/admin/*`. */
export type AdminSection =
  | 'overview'
  | 'users'
  | 'assets'
  | 'agents'
  | 'quotas'
  | 'tickets'
  | 'audit-log'
  | 'files-admin';

/** Khóa biểu tượng trừu tượng dùng để ánh xạ sang icon Ant Design trong `AdminLayout`. */
export type AdminSectionIconKey = 'appstore' | 'file-search' | 'laptop' | 'team';

/** Siêu dữ liệu đăng ký tập trung cho mỗi phân mục quản trị. */
export interface AdminSectionMeta {
  key: AdminSection;
  title: string;
  group: string;
  iconKey: AdminSectionIconKey;
  /** Khi `true`, phân mục vẫn truy cập được qua URL nhưng không hiện trên thanh điều hướng bên. */
  hiddenInNav?: boolean;
}

/**
 * Sổ đăng ký trung tâm cho toàn bộ phân mục quản trị (nguồn duy nhất cho router, sidebar và tiêu đề).
 * Thứ tự các mục hiển thị khớp chính xác thanh điều hướng hiện tại; `/admin/agents` được giữ ẩn trên menu.
 */
export const ADMIN_SECTIONS: readonly AdminSectionMeta[] = [
  { key: 'overview', title: 'Tổng quan', group: 'KHÔNG GIAN LÀM VIỆC', iconKey: 'appstore' },
  { key: 'tickets', title: 'Yêu cầu hỗ trợ', group: 'DỊCH VỤ CNTT', iconKey: 'file-search' },
  { key: 'assets', title: 'Tài sản', group: 'QUẢN LÝ TÀI SẢN', iconKey: 'laptop' },
  { key: 'quotas', title: 'Quota tài khoản', group: 'QUẢN TRỊ', iconKey: 'laptop' },
  { key: 'users', title: 'Tài khoản', group: 'QUẢN TRỊ', iconKey: 'team' },
  { key: 'audit-log', title: 'Nhật ký thao tác', group: 'QUẢN TRỊ', iconKey: 'file-search' },
  { key: 'files-admin', title: 'Metadata file', group: 'QUẢN TRỊ', iconKey: 'file-search' },
  { key: 'agents', title: 'Agent', group: 'QUẢN TRỊ', iconKey: 'laptop', hiddenInNav: true },
];

/** Danh sách phân mục hiển thị trên thanh điều hướng bên trái. */
export const ADMIN_NAV_SECTIONS: readonly AdminSectionMeta[] = ADMIN_SECTIONS.filter(
  section => !section.hiddenInNav,
);

/** Bảng tra cứu nhanh siêu dữ liệu theo mã phân mục. */
export const ADMIN_SECTION_MAP: Record<AdminSection, AdminSectionMeta> = Object.fromEntries(
  ADMIN_SECTIONS.map(section => [section.key, section]),
) as Record<AdminSection, AdminSectionMeta>;

const ADMIN_SECTION_SET = new Set<string>(ADMIN_SECTIONS.map(section => section.key));

/** Type guard kiểm tra một đoạn đường dẫn có phải phân mục quản trị hợp lệ hay không. */
export function isAdminSection(value: string): value is AdminSection {
  return ADMIN_SECTION_SET.has(value);
}
