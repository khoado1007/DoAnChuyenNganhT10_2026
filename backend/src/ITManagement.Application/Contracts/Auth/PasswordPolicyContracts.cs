namespace ITManagement.Application.Contracts.Auth;

/// <summary>Trạng thái chính sách đổi mật khẩu 7 ngày cho tài khoản nhân viên hiện tại.</summary>
public sealed record PasswordPolicyResponse(bool Required, DateTime? Deadline, int? ReminderDay);

/// <summary>Yêu cầu xác nhận đã xem/bỏ qua thông báo nhắc đổi mật khẩu theo mốc ngày.</summary>
public sealed record PasswordReminderRequest(int Day);
