using System.Security.Cryptography;
using System.Text;
using ITManagement.Application.Common.Interfaces;
using ITManagement.Domain.Exceptions;
using Microsoft.Extensions.Configuration;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Mã hóa đối xứng hai chiều có xác thực toàn vẹn (AES-256-GCM) theo mô hình Envelope Encryption:
/// mỗi lần khóa máy sinh một DEK ngẫu nhiên 256-bit, bọc bằng khóa chủ của máy chủ (KEK suy dẫn qua HKDF-SHA256)
/// kèm AAD theo máy, và mã hóa từng blob nhân viên với nonce ngẫu nhiên 96-bit kèm AAD (<c>assetId + profileId</c>).
/// <para>
/// Giữ nguyên các thành viên tĩnh (<see cref="OverheadBytes"/>, <see cref="EncryptBlob"/>, <see cref="DecryptBlob"/>)
/// để tương thích ngược với bộ kiểm thử tích hợp hiện hành, đồng thời triển khai <see cref="IMachineCrypto"/> cho DIP.
/// </para>
/// </summary>
public sealed class MachineCrypto : IMachineCrypto
{
    private const byte FormatVersion = 0x01;
    private const int NonceBytes = 12;
    private const int TagBytes = 16;
    private const int KeyBytes = 32;

    /// <summary>Số byte phụ trội của mỗi blob/envelope đã mã hóa (1 byte version + 12 byte nonce + 16 byte GCM tag).</summary>
    public const int OverheadBytes = 1 + NonceBytes + TagBytes;

    private readonly byte[] _kek;

    /// <summary>Khởi tạo khóa chủ KEK từ <c>MachineLock:MasterKey</c> (hoặc biến môi trường <c>MACHINE_LOCK_MASTER_KEY</c>).</summary>
    public MachineCrypto(IConfiguration configuration)
    {
        var raw = string.IsNullOrWhiteSpace(configuration["MachineLock:MasterKey"])
            ? configuration["MACHINE_LOCK_MASTER_KEY"]
            : configuration["MachineLock:MasterKey"];

        if (string.IsNullOrWhiteSpace(raw) || raw.Trim().StartsWith("CHANGE_", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "MachineLock:MasterKey must be configured with at least 32 bytes of non-placeholder secret material.");
        }

        var trimmed = raw.Trim();
        byte[] ikm;
        var decoded = new byte[64];

        if (Convert.TryFromBase64String(trimmed, decoded, out var written) && written == KeyBytes)
        {
            ikm = decoded[..KeyBytes];
        }
        else if (Encoding.UTF8.GetByteCount(trimmed) >= KeyBytes)
        {
            ikm = Encoding.UTF8.GetBytes(trimmed);
        }
        else
        {
            CryptographicOperations.ZeroMemory(decoded);
            throw new InvalidOperationException(
                "MachineLock:MasterKey must be a 32-byte Base64 key or at least 32 UTF-8 bytes.");
        }

        try
        {
            _kek = HKDF.DeriveKey(
                HashAlgorithmName.SHA256,
                ikm,
                KeyBytes,
                salt: null,
                info: "ITDesk.MachineLock.KEK.v1"u8.ToArray());
        }
        finally
        {
            CryptographicOperations.ZeroMemory(decoded);
            CryptographicOperations.ZeroMemory(ikm);
        }
    }

    /// <inheritdoc />
    public (byte[] Dek, string WrappedKey) CreateEnvelopeKey(Guid assetId)
    {
        var dek = RandomNumberGenerator.GetBytes(KeyBytes);
        var envelope = new byte[OverheadBytes + KeyBytes];
        envelope[0] = FormatVersion;

        var nonce = envelope.AsSpan(1, NonceBytes);
        var tag = envelope.AsSpan(1 + NonceBytes, TagBytes);
        var ciphertext = envelope.AsSpan(OverheadBytes, KeyBytes);
        RandomNumberGenerator.Fill(nonce);

        Span<byte> aad = stackalloc byte[16];
        assetId.TryWriteBytes(aad);

        using var aes = new AesGcm(_kek, TagBytes);
        aes.Encrypt(nonce, dek, ciphertext, tag, aad);
        return (dek, Convert.ToBase64String(envelope));
    }

    /// <inheritdoc />
    public byte[] UnwrapEnvelopeKey(string? wrappedKey, Guid assetId)
    {
        if (string.IsNullOrWhiteSpace(wrappedKey))
        {
            throw new SimulationException(409, "MACHINE_LOCK_KEY_MISSING", "Máy đang khóa nhưng thiếu khóa bọc dữ liệu.");
        }

        byte[] envelope;
        try
        {
            envelope = Convert.FromBase64String(wrappedKey);
        }
        catch (FormatException)
        {
            throw new SimulationException(409, "MACHINE_LOCK_KEY_INVALID", "Định dạng khóa bọc của máy không hợp lệ.");
        }

        if (envelope.Length != OverheadBytes + KeyBytes || envelope[0] != FormatVersion)
        {
            throw new SimulationException(409, "MACHINE_LOCK_KEY_INVALID", "Phiên bản hoặc kích thước khóa bọc không hợp lệ.");
        }

        var dek = new byte[KeyBytes];
        Span<byte> aad = stackalloc byte[16];
        assetId.TryWriteBytes(aad);

        try
        {
            using var aes = new AesGcm(_kek, TagBytes);
            aes.Decrypt(
                envelope.AsSpan(1, NonceBytes),
                envelope.AsSpan(OverheadBytes, KeyBytes),
                envelope.AsSpan(1 + NonceBytes, TagBytes),
                dek,
                aad);
            return dek;
        }
        catch (CryptographicException)
        {
            CryptographicOperations.ZeroMemory(dek);
            throw new SimulationException(
                409,
                "MACHINE_LOCK_KEY_INVALID",
                "Không giải mã được khóa dữ liệu của máy. Kiểm tra khóa chủ trên máy chủ.");
        }
    }

    /// <inheritdoc />
    public byte[] Encrypt(ReadOnlySpan<byte> dek, Guid assetId, Guid profileId, ReadOnlySpan<byte> plaintext) =>
        EncryptBlob(dek, assetId, profileId, plaintext);

    /// <inheritdoc />
    public byte[] Decrypt(ReadOnlySpan<byte> dek, Guid assetId, Guid profileId, ReadOnlySpan<byte> encrypted) =>
        DecryptBlob(dek, assetId, profileId, encrypted);

    /// <summary>Mã hóa blob bằng AES-256-GCM với nonce ngẫu nhiên 96-bit và AAD (<c>assetId + profileId</c>).</summary>
    public static byte[] EncryptBlob(ReadOnlySpan<byte> dek, Guid assetId, Guid profileId, ReadOnlySpan<byte> plaintext)
    {
        var output = new byte[OverheadBytes + plaintext.Length];
        output[0] = FormatVersion;

        var nonce = output.AsSpan(1, NonceBytes);
        var tag = output.AsSpan(1 + NonceBytes, TagBytes);
        var ciphertext = output.AsSpan(OverheadBytes, plaintext.Length);
        RandomNumberGenerator.Fill(nonce);

        Span<byte> aad = stackalloc byte[32];
        assetId.TryWriteBytes(aad[..16]);
        profileId.TryWriteBytes(aad[16..]);

        using var aes = new AesGcm(dek, TagBytes);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, aad);
        return output;
    }

    /// <summary>Giải mã và xác thực tag toàn vẹn của blob đã mã hóa AES-256-GCM.</summary>
    public static byte[] DecryptBlob(ReadOnlySpan<byte> dek, Guid assetId, Guid profileId, ReadOnlySpan<byte> encrypted)
    {
        if (encrypted.Length < OverheadBytes || encrypted[0] != FormatVersion)
        {
            throw new SimulationException(409, "ENCRYPTED_BLOB_CORRUPTED", "Định dạng dữ liệu mã hóa trên máy không hợp lệ.");
        }

        var plaintextLength = encrypted.Length - OverheadBytes;
        var output = new byte[plaintextLength];

        Span<byte> aad = stackalloc byte[32];
        assetId.TryWriteBytes(aad[..16]);
        profileId.TryWriteBytes(aad[16..]);

        try
        {
            using var aes = new AesGcm(dek, TagBytes);
            aes.Decrypt(
                encrypted.Slice(1, NonceBytes),
                encrypted.Slice(OverheadBytes, plaintextLength),
                encrypted.Slice(1 + NonceBytes, TagBytes),
                output,
                aad);
            return output;
        }
        catch (CryptographicException)
        {
            CryptographicOperations.ZeroMemory(output);
            throw new SimulationException(
                409,
                "ENCRYPTED_BLOB_CORRUPTED",
                "Nội dung file mã hóa đã bị thay đổi hoặc không khớp khóa.");
        }
    }
}
