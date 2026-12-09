namespace ITManagement.Application.Common.Interfaces;

/// <summary>
/// Abstraction ghi nhận sự kiện kiểm toán ứng dụng vào giao dịch hiện tại (SRP + DIP).
/// Lưu kèm ảnh chụp <c>targetLabel</c> và <c>details</c> đọc được bằng tiếng người, tuyệt đối không lưu mật khẩu/token hay nội dung tệp.
/// </summary>
public interface IAuditRecorder
{
    /// <summary>Thêm một bản ghi sự kiện kiểm toán vào DbContext hiện hành để commit nguyên tử cùng giao dịch nghiệp vụ.</summary>
    void Record(
        Guid? actorId,
        string action,
        Guid resourceId,
        string? targetLabel = null,
        string? details = null,
        DateTime? createdAt = null);
}
