namespace ITManagement.Application.Common.Interfaces;

/// <summary>
/// Abstraction mã hóa hai chiều (Envelope Encryption + AES-256-GCM) phục vụ tính năng khóa bảo mật máy.
/// </summary>
public interface IMachineCrypto
{
    /// <summary>Sinh DEK ngẫu nhiên 256-bit cho máy và bọc bằng khóa chủ (KEK) kèm AAD theo <paramref name="assetId"/>.</summary>
    (byte[] Dek, string WrappedKey) CreateEnvelopeKey(Guid assetId);

    /// <summary>Giải bọc DEK từ chuỗi Base64 đã lưu trên bản ghi tài sản.</summary>
    byte[] UnwrapEnvelopeKey(string? wrappedKey, Guid assetId);

    /// <summary>Mã hóa nội dung tệp của một hồ sơ nhân viên với nonce ngẫu nhiên 96-bit và AAD chống tráo blob.</summary>
    byte[] Encrypt(ReadOnlySpan<byte> dek, Guid assetId, Guid profileId, ReadOnlySpan<byte> plaintext);

    /// <summary>Giải mã và xác thực tính toàn vẹn nội dung tệp đã mã hóa.</summary>
    byte[] Decrypt(ReadOnlySpan<byte> dek, Guid assetId, Guid profileId, ReadOnlySpan<byte> encrypted);
}
