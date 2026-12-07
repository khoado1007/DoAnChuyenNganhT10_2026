namespace ITManagement.Domain.Entities.Simulation;

/// <summary>
/// Bản ghi sự kiện nhật ký kiểm toán mức ứng dụng (thao tác tệp, khóa máy, đối soát hồ sơ, agent...).
/// </summary>
public sealed class AppAuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid ResourceId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
