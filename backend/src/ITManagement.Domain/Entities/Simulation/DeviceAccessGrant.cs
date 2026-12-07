namespace ITManagement.Domain.Entities.Simulation;

/// <summary>
/// Bản ghi cấp quyền truy cập tường minh cho một người dùng trên một thiết bị (dùng khi vận hành qua Agent).
/// </summary>
public sealed class DeviceAccessGrant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid AssetId { get; set; }
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAt { get; set; }
}
