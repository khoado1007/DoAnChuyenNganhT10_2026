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

    /// <inheritdoc />
    public int MaxPlaintextBytes => ProfileBlobLimits.MaxPlaintextBytes;

    /// <inheritdoc />
    public int MaxCiphertextBytes => ProfileBlobLimits.MaxEncryptedBytes;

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
        var validKey = ProfileBlobLimits.ValidateKey(key);
        var path = Path.Combine(ResolveProfileDirectory(deviceId, userId, profileId), validKey);
        StoragePathGuard.RejectSimulationReparsePoint(path);
        return path;
    }

    /// <inheritdoc />
    public Task<string> WriteAsync(Guid deviceId, Guid userId, Guid profileId, byte[] bytes, CancellationToken ct) =>
        WriteRawAsync(deviceId, userId, profileId, bytes, MaxPlaintextBytes, ct);

    /// <inheritdoc />
    public async Task<string> WriteRawAsync(
        Guid deviceId,
        Guid userId,
        Guid profileId,
        byte[] bytes,
        int maxAllowedBytes,
        CancellationToken ct)
    {
        ProfileBlobLimits.EnsureWithinLimit(bytes.Length, maxAllowedBytes);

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
        ReadRawAsync(deviceId, userId, profileId, key, MaxPlaintextBytes, ct);

    /// <inheritdoc />
    public async Task<byte[]> ReadRawAsync(
        Guid deviceId,
        Guid userId,
        Guid profileId,
        string? key,
        int maxAllowedBytes,
        CancellationToken ct)
    {
        var validKey = ProfileBlobLimits.ValidateKey(key);
        var path = ResolveBlobPath(deviceId, userId, profileId, validKey);
        try
        {
            await using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                StreamBufferSize,
                FileOptions.Asynchronous);

            ProfileBlobLimits.EnsureWithinLimit(stream.Length, maxAllowedBytes);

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
    public Task DeleteIfExistsAsync(Guid deviceId, Guid userId, Guid profileId, string? key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (key is null)
        {
            return Task.CompletedTask;
        }

        var path = ResolveBlobPath(deviceId, userId, profileId, key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task PurgeUnreferencedAsync(
        Guid deviceId,
        Guid userId,
        Guid profileId,
        IReadOnlySet<string> referencedKeys,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var directory = ResolveProfileDirectory(deviceId, userId, profileId);
        if (!Directory.Exists(directory))
        {
            return Task.CompletedTask;
        }

        foreach (var entry in Directory.EnumerateFiles(directory))
        {
            ct.ThrowIfCancellationRequested();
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

        return Task.CompletedTask;
    }
}
