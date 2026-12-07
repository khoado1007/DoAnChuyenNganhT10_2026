namespace ITManagement.Domain.Entities.Simulation;

/// <summary>
/// Metadata một tệp trong hồ sơ máy mô phỏng (Desktop, Documents hoặc RecycleBin).
/// </summary>
public sealed class ProfileFile
{
    public Guid Id { get; set; }
    public Guid ProfileId { get; set; }

    /// <summary>Khóa tham chiếu blob bất biến trên kho tệp server (null khi dùng chế độ Agent).</summary>
    public string? StorageKey { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Folder { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    /// <summary>
    /// Cờ cho biết blob hiện đang được mã hóa AES-256-GCM do máy bị khóa bảo mật.
    /// Giúp tiến trình khóa/mở khóa tự phục hồi an toàn nếu server dừng giữa chừng.
    /// </summary>
    public bool Encrypted { get; set; }
}
