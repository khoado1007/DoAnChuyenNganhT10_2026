namespace ITManagement.Domain.Entities.Simulation;

/// <summary>
/// Bản ghi sự kiện nhật ký kiểm toán mức ứng dụng (thao tác tệp, khóa máy, bàn giao thiết bị, quản trị tài khoản, quota...).
/// Lưu kèm ảnh chụp <see cref="TargetLabel"/> và <see cref="Details"/> bất biến tại thời điểm sự kiện xảy ra (tuyệt đối không lưu nội dung tệp hay bí mật).
/// </summary>
public sealed class AppAuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid ResourceId { get; set; }
    public string? TargetLabel { get; set; }
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
