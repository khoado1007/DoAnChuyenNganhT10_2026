namespace ITManagement.Application.Common.Interfaces;

/// <summary>
/// Abstraction kho lưu trữ blob bất biến cho hồ sơ máy mô phỏng chạy ở chế độ Server.
/// Tên tệp của người dùng chỉ là metadata, tuyệt đối không làm đường dẫn hệ thống tệp.
/// </summary>
public interface IServerProfileStorage
{
    /// <summary>Kích thước tối đa cho tệp gốc chưa mã hóa (8 MiB).</summary>
    int MaxPlaintextBytes { get; }

    /// <summary>Kích thước tối đa cho blob đã mã hóa AES-256-GCM (bao gồm header/nonce/tag).</summary>
    int MaxCiphertextBytes { get; }

    /// <summary>Ghi bền vững (flush to disk) blob gốc mới và trả về khóa GUID 32 ký tự.</summary>
    Task<string> WriteAsync(Guid deviceId, Guid userId, Guid profileId, byte[] bytes, CancellationToken ct);

    /// <summary>Ghi bền vững blob theo ngưỡng dung lượng chỉ định (phục vụ mã hóa/giải mã khóa máy).</summary>
    Task<string> WriteRawAsync(Guid deviceId, Guid userId, Guid profileId, byte[] bytes, int maxAllowedBytes, CancellationToken ct);

    /// <summary>Đọc toàn bộ nội dung blob gốc từ kho server.</summary>
    Task<byte[]> ReadAsync(Guid deviceId, Guid userId, Guid profileId, string? key, CancellationToken ct);

    /// <summary>Đọc toàn bộ nội dung blob theo ngưỡng dung lượng chỉ định (phục vụ giải mã).</summary>
    Task<byte[]> ReadRawAsync(Guid deviceId, Guid userId, Guid profileId, string? key, int maxAllowedBytes, CancellationToken ct);

    /// <summary>Xóa blob khỏi kho lưu trữ nếu tồn tại.</summary>
    Task DeleteIfExistsAsync(Guid deviceId, Guid userId, Guid profileId, string? key, CancellationToken ct = default);

    /// <summary>Dọn các blob mồ côi trong phạm vi hồ sơ không còn nằm trong tập <paramref name="referencedKeys"/>.</summary>
    Task PurgeUnreferencedAsync(Guid deviceId, Guid userId, Guid profileId, IReadOnlySet<string> referencedKeys, CancellationToken ct = default);
}
