using ITManagement.Domain.Exceptions;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Quy tắc kích thước và kiểm tra khóa blob dùng chung giữa mọi nhà cung cấp <c>IServerProfileStorage</c>
/// (Database, Disk, ...), tránh ghép chặt giữa các implementation cụ thể (DIP/SRP).
/// </summary>
internal static class ProfileBlobLimits
{
    /// <summary>Giới hạn dung lượng tối đa cho tệp gốc chưa mã hóa (8 MiB).</summary>
    public const int MaxPlaintextBytes = 8 * 1024 * 1024;

    /// <summary>Giới hạn dung lượng tối đa cho blob đã mã hóa AES-256-GCM.</summary>
    public const int MaxEncryptedBytes = MaxPlaintextBytes + MachineCrypto.OverheadBytes;

    /// <summary>Xác thực khóa blob phải là GUID 32 ký tự hex không dấu gạch nối.</summary>
    public static string ValidateKey(string? key)
    {
        if (key is null)
        {
            throw new SimulationException(409, "FILE_NOT_ON_SERVER", "File cũ chưa được chuyển vào vùng lưu trữ server.");
        }

        if (!Guid.TryParseExact(key, "N", out _))
        {
            throw new SimulationException(409, "STORAGE_METADATA_INVALID", "Tham chiếu file không hợp lệ.");
        }

        return key;
    }

    /// <summary>Đảm bảo kích thước dữ liệu không vượt quá ngưỡng cho phép.</summary>
    public static void EnsureWithinLimit(long byteLength, int maxAllowedBytes)
    {
        if (byteLength > maxAllowedBytes)
        {
            throw new SimulationException(413, "FILE_TOO_LARGE", "File tối đa 8 MiB.");
        }
    }
}
