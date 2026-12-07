namespace ITManagement.Domain.Entities.Simulation;

/// <summary>
/// Phiên làm việc của một người dùng trên máy mô phỏng.
/// Tại mỗi thời điểm, mỗi máy chỉ có tối đa một phiên còn hiệu lực.
/// </summary>
public sealed class DeviceSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public Guid UserId { get; set; }
    public Guid AssetId { get; set; }

    /// <summary>Phiên bản bảo mật của tài khoản tại thời điểm tạo phiên; đổi mật khẩu/khóa sẽ vô hiệu hóa phiên cũ.</summary>
    public int SecurityVersion { get; set; }

    /// <summary>Hạn gốc tối đa của phiên (mặc định 8 giờ).</summary>
    public DateTime ExpiresAt { get; set; }

    public DateTime? EndedAt { get; set; }

    /// <summary>Số thứ tự tín hiệu đóng/mở tab trình duyệt để bỏ qua beacon đến trễ.</summary>
    public long PageSequence { get; set; }

    /// <summary>Thời điểm hết hạn ân hạn (60 giây) sau khi trình duyệt gửi sự kiện rời trang.</summary>
    public DateTime? TabClosesAt { get; set; }

    /// <summary>Kiểm tra phiên đã hết hạn gốc hoặc quá thời gian ân hạn rời trang hay chưa.</summary>
    public bool IsExpired(DateTime now) => ExpiresAt <= now || TabClosesAt <= now;
}
