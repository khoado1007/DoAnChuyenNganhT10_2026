using System.Linq.Expressions;
using ITManagement.Domain.Common;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;

namespace ITManagement.Domain.Entities.User;

/// <summary>
/// Kết quả đánh giá trạng thái nhắc đổi mật khẩu định kỳ 7 ngày cho tài khoản Employee.
/// </summary>
public readonly record struct PasswordChangeNotice(bool Required, DateTime? Deadline, int? ReminderDay);

public partial class AppUser
{
    private const int PasswordChangePeriodDays = 7;

    /// <summary>
    /// Bắt đầu một chu kỳ bắt buộc đổi mật khẩu mới (chỉ áp dụng cho vai trò Employee).
    /// Thời điểm đếm ngược 7 ngày chỉ bắt đầu kể từ lần đăng nhập đầu tiên.
    /// </summary>
    public void BeginPasswordChangeCycle()
    {
        RequiresPasswordChange = Role == UserRole.Employee;
        PasswordFirstLoginAt = null;
        PasswordReminderDay = 0;
        // Cấp lại mật khẩu cho tài khoản bị khóa vẫn giữ nguyên lý do khóa hiện có.
    }

    /// <summary>
    /// Cập nhật trạng thái tài khoản; nếu mở khóa tài khoản bị khóa do quá hạn mật khẩu
    /// thì khởi động lại chu kỳ đổi mật khẩu mới.
    /// </summary>
    public void SetAccountStatus(UserStatus status)
    {
        if (PasswordExpiredLock && status == UserStatus.Active)
        {
            BeginPasswordChangeCycle();
            PasswordExpiredLock = false;
        }

        Status = status;
    }

    /// <summary>
    /// Ghi nhận mốc đăng nhập đầu tiên của chu kỳ đổi mật khẩu (nếu chưa có).
    /// </summary>
    public void RecordPasswordLogin(DateTime utcNow)
    {
        if (Role == UserRole.Employee && RequiresPasswordChange)
        {
            PasswordFirstLoginAt ??= utcNow;
        }
    }

    /// <summary>
    /// Đánh dấu người dùng đã hoàn tất đổi mật khẩu và xóa cờ khóa quá hạn.
    /// </summary>
    public void CompletePasswordChange()
    {
        RequiresPasswordChange = false;
        PasswordFirstLoginAt = null;
        PasswordReminderDay = 0;
        PasswordExpiredLock = false;
    }

    /// <summary>
    /// Tính hạn chót và mốc ngày cần hiển thị thông báo nhắc đổi mật khẩu (ngày 1, 5, 6, 7).
    /// </summary>
    public PasswordChangeNotice GetPasswordChangeNotice(DateTime utcNow)
    {
        if (Role != UserRole.Employee || !RequiresPasswordChange)
        {
            return new(false, null, null);
        }

        if (PasswordFirstLoginAt is not DateTime firstLogin)
        {
            return new(true, null, null);
        }

        // Dữ liệu thời gian từ cơ sở dữ liệu có thể mang DateTimeKind.Unspecified dù luôn lưu theo UTC.
        var start = firstLogin.EnsureUtc();
        var reminderDay = (utcNow - start).Days switch
        {
            >= 6 => 7,
            5 => 6,
            4 => 5,
            _ => 1
        };

        return new(
            Required: true,
            Deadline: start.AddDays(PasswordChangePeriodDays),
            ReminderDay: reminderDay > PasswordReminderDay ? reminderDay : null);
    }

    /// <summary>
    /// Xác nhận người dùng đã bỏ qua/đọc thông báo nhắc đổi mật khẩu của ngày <paramref name="day"/>.
    /// Trả <c>false</c> nếu tài khoản không còn hoạt động hoặc đã quá hạn.
    /// </summary>
    public bool TryAcknowledgePasswordReminder(int day, DateTime utcNow)
    {
        var notice = GetPasswordChangeNotice(utcNow);
        if (Status != UserStatus.Active || notice.Deadline <= utcNow)
        {
            return false;
        }

        if (day == PasswordReminderDay)
        {
            return true;
        }

        if (day != notice.ReminderDay)
        {
            throw new BusinessRuleException("Thông báo đã thay đổi. Hãy tải lại.");
        }

        PasswordReminderDay = day;
        return true;
    }

    /// <summary>
    /// Biểu thức lọc EF Core tìm các tài khoản Employee đang hoạt động nhưng đã quá hạn 7 ngày đổi mật khẩu.
    /// </summary>
    public static Expression<Func<AppUser, bool>> WithExpiredPassword(DateTime utcNow)
    {
        var cutoff = utcNow.AddDays(-PasswordChangePeriodDays);
        return user => user.Role == UserRole.Employee
            && user.Status == UserStatus.Active
            && user.RequiresPasswordChange
            && user.PasswordFirstLoginAt <= cutoff;
    }
}
