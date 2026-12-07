/** Nhãn tiếng Việt cho từng loại thao tác trong nhật ký file quản trị. */
export const AUDIT_ACTION_LABELS: Record<string, string> = {
  ServerFileCreate: 'Tạo file',
  ServerFileWrite: 'Ghi file',
  ServerFileRename: 'Đổi tên file',
  ServerFileCopy: 'Sao chép file',
  ServerFileMove: 'Di chuyển file',
  ServerFileDelete: 'Xóa file',
  ServerFileRestore: 'Khôi phục file',
};

/** Màu Tag Ant Design cho từng loại thao tác trong nhật ký file quản trị. */
export const AUDIT_ACTION_COLORS: Record<string, string> = {
  ServerFileCreate: 'blue',
  ServerFileWrite: 'cyan',
  ServerFileRename: 'gold',
  ServerFileCopy: 'geekblue',
  ServerFileMove: 'purple',
  ServerFileDelete: 'red',
  ServerFileRestore: 'volcano',
};

/** Tùy chọn Select dùng để lọc theo loại thao tác file. */
export const AUDIT_ACTION_OPTIONS = Object.entries(AUDIT_ACTION_LABELS).map(([value, label]) => ({
  value,
  label,
}));

/** Nhãn tiếng Việt cho các sự kiện trong nhật ký đối soát quota của Agent cũ. */
export const RECONCILIATION_ACTION_LABELS: Record<string, string> = {
  ProfileReconciliationRequested: 'Yêu cầu đối soát',
  ProfileReconciliationCompleted: 'Hoàn tất đối soát',
  ProfileReconciliationFailed: 'Đối soát chưa thành công',
};
