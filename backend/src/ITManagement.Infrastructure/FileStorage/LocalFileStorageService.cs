using System.Text.RegularExpressions;
using ITManagement.Application.Common.Interfaces;
using ITManagement.Domain.Exceptions;
using Microsoft.Extensions.Configuration;

namespace ITManagement.Infrastructure.FileStorage;

/// <summary>
/// Lưu trữ tệp riêng tư trên hệ thống tệp cục bộ / Docker volume.
/// Khóa lưu trữ luôn là định danh ngẫu nhiên (<c>{userId:D}/{objectId:N}</c>); tên hiển thị của người dùng không bao giờ trở thành đường dẫn.
/// </summary>
public sealed partial class LocalFileStorageService : IFileStorageService
{
    private const int StreamBufferSize = 81920;
    private readonly string _root;

    [GeneratedRegex(@"\A(?:[a-fA-F0-9]{32}|[a-fA-F0-9]{8}(?:-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12})(?:\.[a-zA-Z0-9]{1,16})?\z")]
    private static partial Regex ValidObjectNameRegex();

    /// <summary>Khởi tạo dịch vụ lưu tệp cục bộ từ cấu hình <c>FileStorage:RootPath</c>.</summary>
    public LocalFileStorageService(IConfiguration config)
    {
        var configuredRoot = config["FileStorage:RootPath"]
            ?? throw new InvalidOperationException("FileStorage:RootPath không được cấu hình.");

        _root = Path.GetFullPath(configuredRoot);
        Directory.CreateDirectory(_root);
        StoragePathGuard.RejectReparsePoint(_root);
    }

    /// <summary>Giải quyết khóa lưu trữ thành đường dẫn tuyệt đối an toàn, chặn path traversal và symlink.</summary>
    private string ResolveSafePath(string key)
    {
        var parts = key.Replace('\\', '/').Split('/');
        if (parts.Length != 2
            || !Guid.TryParseExact(parts[0], "D", out _)
            || !ValidObjectNameRegex().IsMatch(parts[1]))
        {
            throw new ArgumentException("Storage key không hợp lệ.");
        }

        var directory = Path.Combine(_root, parts[0]);
        var path = Path.Combine(directory, parts[1]);

        StoragePathGuard.RejectReparsePoint(_root);
        StoragePathGuard.RejectReparsePoint(directory);
        StoragePathGuard.RejectReparsePoint(path);

        return path;
    }

    /// <inheritdoc />
    public async Task<string> SaveAsync(Guid userId, string fileName, Stream content, CancellationToken ct = default) =>
        (await SaveLimitedAsync(userId, fileName, content, long.MaxValue, ct)).StoragePath;

    /// <inheritdoc />
    public async Task<StoredFile> SaveLimitedAsync(
        Guid userId,
        string fileName,
        Stream content,
        long maxBytes,
        CancellationToken ct = default)
    {
        _ = fileName; // Tên hiển thị không bao giờ dùng làm tên tệp trên đĩa để tránh path traversal.
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        ct.ThrowIfCancellationRequested();

        var key = $"{userId:D}/{Guid.NewGuid():N}";
        var path = ResolveSafePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        path = ResolveSafePath(key);

        var created = false;
        try
        {
            await using var output = new FileStream(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                StreamBufferSize,
                FileOptions.Asynchronous);

            created = true;
            var buffer = new byte[StreamBufferSize];
            long totalBytes = 0;

            while (true)
            {
                var bytesRead = await content.ReadAsync(buffer.AsMemory(), ct);
                if (bytesRead == 0)
                {
                    break;
                }

                if (bytesRead > maxBytes - totalBytes)
                {
                    var attempted = totalBytes > long.MaxValue - bytesRead ? long.MaxValue : totalBytes + bytesRead;
                    throw new QuotaExceededException(attempted, maxBytes);
                }

                await output.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                totalBytes += bytesRead;
            }

            return new StoredFile(key, totalBytes);
        }
        catch
        {
            if (created)
            {
                File.Delete(path);
            }

            throw;
        }
    }

    /// <inheritdoc />
    public Task<StorageInventory> InspectAsync(Guid userId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        StoragePathGuard.RejectReparsePoint(_root);

        var directory = Path.Combine(_root, userId.ToString("D"));
        StoragePathGuard.RejectReparsePoint(directory);

        var keys = new List<string>();
        var skipped = 0;
        if (!Directory.Exists(directory))
        {
            return Task.FromResult(new StorageInventory(keys, skipped));
        }

        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var key = $"{userId:D}/{Path.GetFileName(entry)}";
                var path = ResolveSafePath(key);
                if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                {
                    skipped++;
                    continue;
                }

                keys.Add(key);
            }
            catch (Exception ex) when (ex is ArgumentException or FileNotFoundException)
            {
                skipped++;
            }
        }

        return Task.FromResult(new StorageInventory(keys, skipped));
    }

    /// <inheritdoc />
    public Task<Stream> ReadAsync(string storagePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Stream stream = new FileStream(
            ResolveSafePath(storagePath),
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            StreamBufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        return Task.FromResult(stream);
    }

    /// <inheritdoc />
    public Task DeleteAsync(string storagePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        File.Delete(ResolveSafePath(storagePath));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(string storagePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(File.Exists(ResolveSafePath(storagePath)));
    }
}
