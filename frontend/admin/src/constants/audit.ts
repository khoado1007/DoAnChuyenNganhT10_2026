/** Nhãn tiếng Việt cho từng loại thao tác trong nhật ký kiểm toán quản trị (file, khóa máy & quản trị). */
export const AUDIT_ACTION_LABELS: Record<string, string> = {
  ServerFileCreate: 'Tạo file',
  ServerFileWrite: 'Ghi file',
  ServerFileRename: 'Đổi tên file',
  ServerFileCopy: 'Sao chép file',
  ServerFileMove: 'Di chuyển file',
  ServerFileDelete: 'Chuyển vào thùng rác',
  ServerFileRestore: 'Khôi phục file',
  ServerFilePurge: 'Xóa vĩnh viễn file',
  MachineLocked: 'Khóa bảo mật máy',
  MachineUnlocked: 'Mở khóa bảo mật máy',
  AssetAssigned: 'Bàn giao thiết bị',
  AssetReturned: 'Hoàn trả thiết bị',
  AssetRevoked: 'Thu hồi thiết bị',
  ProfileQuotaUpdated: 'Cập nhật quota',
  UserCreated: 'Tạo tài khoản',
  UserUpdated: 'Cập nhật tài khoản',
  UserPasswordReset: 'Reset mật khẩu',
};

/** Màu Tag Ant Design cho từng loại thao tác trong nhật ký kiểm toán quản trị. */
export const AUDIT_ACTION_COLORS: Record<string, string> = {
  ServerFileCreate: 'blue',
  ServerFileWrite: 'cyan',
  ServerFileRename: 'gold',
  ServerFileCopy: 'geekblue',
  ServerFileMove: 'purple',
  ServerFileDelete: 'orange',
  ServerFileRestore: 'volcano',
  ServerFilePurge: 'red',
  MachineLocked: 'magenta',
  MachineUnlocked: 'green',
  AssetAssigned: 'blue',
  AssetReturned: 'green',
  AssetRevoked: 'red',
  ProfileQuotaUpdated: 'geekblue',
  UserCreated: 'cyan',
  UserUpdated: 'gold',
  UserPasswordReset: 'volcano',
};

/** Tùy chọn Select dùng để lọc theo loại thao tác trong nhật ký kiểm toán. */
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
