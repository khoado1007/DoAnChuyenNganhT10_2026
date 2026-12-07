using ITManagement.Domain.Exceptions;

namespace ITManagement.Infrastructure.FileStorage;

/// <summary>
/// Các hàm bảo vệ đường dẫn lưu trữ dùng chung: chặn symlink/reparse point và xác thực khóa thuộc đúng chủ sở hữu.
/// </summary>
internal static class StoragePathGuard
{
    /// <summary>
    /// Kiểm tra đường dẫn không phải symlink hoặc reparse point; ném <see cref="ArgumentException"/> nếu vi phạm.
    /// </summary>
    public static void RejectReparsePoint(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new ArgumentException("Storage không cho phép liên kết hoặc reparse point.");
            }
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    /// <summary>
    /// Kiểm tra đường dẫn mô phỏng không phải reparse point; ném <see cref="SimulationException"/> (<c>409 STORAGE_LINK_REJECTED</c>) nếu vi phạm.
    /// </summary>
    public static void RejectSimulationReparsePoint(string path)
    {
        if ((File.Exists(path) || Directory.Exists(path))
            && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            throw new SimulationException(409, "STORAGE_LINK_REJECTED", "Vùng lưu trữ không được chứa liên kết thư mục/file.");
        }
    }

    /// <summary>
    /// Kiểm tra định dạng khóa lưu trữ cá nhân <c>{ownerGuid:D}/{objectId}</c> có khớp đúng <paramref name="expectedOwnerId"/>.
    /// </summary>
    public static bool IsOwnedStorageKey(string storagePath, Guid? expectedOwnerId)
    {
        if (expectedOwnerId is not Guid expected)
        {
            return false;
        }

        var parts = storagePath.Replace('\\', '/').Split('/');
        return parts.Length == 2
            && Guid.TryParseExact(parts[0], "D", out var owner)
            && owner == expected;
    }
}
