namespace ITManagement.Domain.Entities.Simulation;

/// <summary>
/// Nội dung nhị phân (<c>bytea</c>) của tệp mô phỏng được lưu trực tiếp trong PostgreSQL
/// để bảo toàn dữ liệu qua các lần sleep/redeploy trên hạ tầng đám mây (Render Free + Neon).
/// </summary>
public sealed class ProfileFileBlob
{
    /// <summary>Khóa blob định danh duy nhất (GUID 32 ký tự viết thường không dấu gạch).</summary>
    public string StorageKey { get; set; } = string.Empty;

    public Guid AssetId { get; set; }
    public Guid UserId { get; set; }
    public Guid ProfileId { get; set; }
    public byte[] Content { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
