using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Common.Options;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.FileStorage;
using Microsoft.Extensions.Options;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Kho lưu trữ blob bất biến cho hồ sơ máy mô phỏng chạy ở chế độ Server (<c>Simulation:UseAgent = false</c>).
/// Dữ liệu được tách theo <c>{root}/{deviceId:N}/{userId:N}/{profileId:N}/{blobKey:N}</c>;
/// tên tệp người dùng chỉ nằm trong metadata PostgreSQL.
/// </summary>
internal sealed class ServerProfileStorage(IOptionsMonitor<SimulationOptions> options) : IServerProfileStorage
{
    private const int StreamBufferSize = 81920;

    /// <summary>Giới hạn dung lượng tối đa cho tệp gốc chưa mã hóa (8 MiB).</summary>
    public const int MaxBytes = 8 * 1024 * 1024;

    /// <summary>Giới hạn dung lượng tối đa cho blob đã mã hóa AES-256-GCM.</summary>
    public const int MaxEncryptedBytes = MaxBytes + MachineCrypto.OverheadBytes;

    /// <inheritdoc />
    public int MaxPlaintextBytes => MaxBytes;

    /// <inheritdoc />
    public int MaxCiphertextBytes => MaxEncryptedBytes;

    private string Root => Path.GetFullPath(
        options.CurrentValue.StorageRoot
        ?? Path.Combine(Directory.GetCurrentDirectory(), "storage", "simulation"));

    private string ResolveProfileDirectory(Guid deviceId, Guid userId, Guid profileId)
    {
        var root = Root;
        if (root.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => segment.Equals("wwwroot", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Simulation storage must be outside wwwroot.");
        }

        var directory = Path.Combine(root, deviceId.ToString("N"), userId.ToString("N"), profileId.ToString("N"));
        for (string? current = directory; current is not null; current = Path.GetDirectoryName(current))
        {
            StoragePathGuard.RejectSimulationReparsePoint(current);
        }

        return directory;
    }

    private string ResolveBlobPath(Guid deviceId, Guid userId, Guid profileId, string key)
    {
        if (!Guid.TryParseExact(key, "N", out _))
        {
            throw new SimulationException(409, "STORAGE_METADATA_INVALID", "Tham chiếu file không hợp lệ.");
        }

        var path = Path.Combine(ResolveProfileDirectory(deviceId, userId, profileId), key);
        StoragePathGuard.RejectSimulationReparsePoint(path);
        return path;
    }

    /// <inheritdoc />
    public Task<string> WriteAsync(Guid deviceId, Guid userId, Guid profileId, byte[] bytes, CancellationToken ct) =>
        WriteRawAsync(deviceId, userId, profileId, bytes, MaxBytes, ct);

    /// <inheritdoc />
    public async Task<string> WriteRawAsync(
        Guid deviceId,
        Guid userId,
        Guid profileId,
        byte[] bytes,
        int maxAllowedBytes,
        CancellationToken ct)
    {
        if (bytes.Length > maxAllowedBytes)
        {
            throw new SimulationException(413, "FILE_TOO_LARGE", "File tối đa 8 MiB.");
        }

        var key = Guid.NewGuid().ToString("N");
        var path = ResolveBlobPath(deviceId, userId, profileId, key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ResolveBlobPath(deviceId, userId, profileId, key);

        await using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            StreamBufferSize,
            FileOptions.Asynchronous);

        await stream.WriteAsync(bytes, ct);
        await stream.FlushAsync(ct);
        stream.Flush(flushToDisk: true);

        // PostgreSQL chỉ công bố khóa sau khi ghi bền vững xuống đĩa; nếu transaction rollback, blob mồ côi sẽ được dọn sau.
        return key;
    }

    /// <inheritdoc />
    public Task<byte[]> ReadAsync(Guid deviceId, Guid userId, Guid profileId, string? key, CancellationToken ct) =>
        ReadRawAsync(deviceId, userId, profileId, key, MaxBytes, ct);

    /// <inheritdoc />
    public async Task<byte[]> ReadRawAsync(
        Guid deviceId,
        Guid userId,
        Guid profileId,
        string? key,
        int maxAllowedBytes,
        CancellationToken ct)
    {
        if (key is null)
        {
            throw new SimulationException(409, "FILE_NOT_ON_SERVER", "File cũ chưa được chuyển vào vùng lưu trữ server.");
        }

        var path = ResolveBlobPath(deviceId, userId, profileId, key);
        try
        {
            await using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                StreamBufferSize,
                FileOptions.Asynchronous);

            if (stream.Length > maxAllowedBytes)
            {
                throw new SimulationException(413, "FILE_TOO_LARGE", "File tối đa 8 MiB.");
            }

            var bytes = new byte[checked((int)stream.Length)];
            await stream.ReadExactlyAsync(bytes, ct);
            return bytes;
        }
        catch (FileNotFoundException)
        {
            throw new SimulationException(
                409,
                "STORAGE_FILE_MISSING",
                "Không tìm thấy nội dung file trong kho lưu trữ. Metadata được giữ để kiểm tra.");
        }
        catch (DirectoryNotFoundException)
        {
            throw new SimulationException(
                409,
                "STORAGE_FILE_MISSING",
                "Kho lưu trữ chưa sẵn sàng. Metadata được giữ để kiểm tra.");
        }
    }

    /// <inheritdoc />
    public void DeleteIfExists(Guid deviceId, Guid userId, Guid profileId, string? key)
    {
        if (key is null)
        {
            return;
        }

        var path = ResolveBlobPath(deviceId, userId, profileId, key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <inheritdoc />
    public void PurgeUnreferenced(Guid deviceId, Guid userId, Guid profileId, IReadOnlySet<string> referencedKeys)
    {
        var directory = ResolveProfileDirectory(deviceId, userId, profileId);
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var entry in Directory.EnumerateFiles(directory))
        {
            var name = Path.GetFileName(entry);
            if (!Guid.TryParseExact(name, "N", out _) || referencedKeys.Contains(name))
            {
                continue;
            }

            var safePath = ResolveBlobPath(deviceId, userId, profileId, name);
            if (File.Exists(safePath))
            {
                File.Delete(safePath);
            }
        }
    }
}
