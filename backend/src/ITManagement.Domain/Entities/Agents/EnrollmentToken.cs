namespace ITManagement.Domain.Entities.Agents;

/// <summary>
/// Mã thông báo dùng một lần để đăng ký mới hoặc khôi phục agent cho một thiết bị.
/// </summary>
public sealed class EnrollmentToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AssetId { get; set; }

    /// <summary>Chế độ vận hành được cấp cho token (<c>real</c> hoặc <c>simulated</c>).</summary>
    public string Mode { get; set; } = "real";

    /// <summary>Mã băm SHA-256 của token dùng một lần.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }
    public DateTime? ConsumedAt { get; set; }
}
