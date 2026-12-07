using System.Collections.Frozen;
using ITManagement.Domain.Common;
using ITManagement.Domain.Exceptions;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Kiểm tra tên tệp, phần mở rộng, thư mục hợp lệ và giải mã nội dung Base64 cho chế độ mô phỏng Server.
/// Dùng <see cref="FrozenSet{T}"/> tĩnh để tránh cấp phát mảng lặp lại trên mỗi request (OCP/Performance).
/// </summary>
internal static class ServerFileValidator
{
    private const int MaxFileNameLength = 200;
    private const string ForbiddenFileNameChars = "<>:\"/\\|?*";
    private const string SpecialAllowedFileName = "desktop.ini";

    private static readonly FrozenSet<string> AllowedExtensions = new[]
    {
        ".txt", ".csv", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> EditableTextExtensions = new[]
    {
        ".txt", ".csv"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> ReservedWindowsNames = new[]
    {
        "CON", "PRN", "AUX", "NUL"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Tạo ngoại lệ lỗi thao tác tệp không hợp lệ (<c>422 INVALID_FILE_OPERATION</c>).</summary>
    public static SimulationException InvalidFile(string message) =>
        new(422, "INVALID_FILE_OPERATION", message);

    /// <summary>Kiểm tra phần mở rộng có cho phép chỉnh sửa nội dung văn bản trực tiếp (TXT/CSV) hay không.</summary>
    public static bool IsEditableTextExtension(string extension) =>
        EditableTextExtensions.Contains(extension);

    /// <summary>Xác thực tên tệp hợp lệ (không đường dẫn, không tên dành riêng Windows, đúng phần mở rộng được phép).</summary>
    public static string ValidateFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)
            || name.Length > MaxFileNameLength
            || name != name.Trim()
            || name.EndsWith('.')
            || name.Any(ch => char.IsControl(ch) || ForbiddenFileNameChars.Contains(ch)))
        {
            throw InvalidFile("Tên file không hợp lệ; không nhập đường dẫn.");
        }

        var stem = name.Split('.')[0].ToUpperInvariant();
        if (ReservedWindowsNames.Contains(stem) || IsReservedSerialOrParallelPort(stem))
        {
            throw InvalidFile("Tên file được hệ điều hành dành riêng.");
        }

        var extension = Path.GetExtension(name);
        if (!AllowedExtensions.Contains(extension)
            && !name.Equals(SpecialAllowedFileName, StringComparison.OrdinalIgnoreCase))
        {
            throw InvalidFile("Chỉ nhận tài liệu Office, PDF, TXT, CSV hoặc desktop.ini.");
        }

        return name;
    }

    /// <summary>Xác thực thư mục làm việc phải là <c>Desktop</c> hoặc <c>Documents</c>.</summary>
    public static string ValidateWorkspaceFolder(string? folder) =>
        ProfileFolders.IsWorkspaceFolder(folder)
            ? folder!
            : throw InvalidFile("Chỉ dùng Desktop hoặc Documents.");

    /// <summary>Giải mã chuỗi Base64 với giới hạn dung lượng tối đa <paramref name="maxBytes"/> (mặc định 8 MiB).</summary>
    public static byte[] DecodeBase64Content(string? value, int maxBytes)
    {
        if (value is null)
        {
            return [];
        }

        var maxEncodedLength = ((maxBytes + 2) / 3) * 4;
        if (value.Length > maxEncodedLength)
        {
            throw new SimulationException(413, "FILE_TOO_LARGE", "File tối đa 8 MiB.");
        }

        try
        {
            var bytes = Convert.FromBase64String(value);
            if (bytes.Length > maxBytes)
            {
                throw new SimulationException(413, "FILE_TOO_LARGE", "File tối đa 8 MiB.");
            }

            return bytes;
        }
        catch (FormatException)
        {
            throw InvalidFile("Nội dung Base64 không hợp lệ.");
        }
    }

    private static bool IsReservedSerialOrParallelPort(string upperStem) =>
        upperStem.Length == 4
        && (upperStem.StartsWith("COM", StringComparison.Ordinal) || upperStem.StartsWith("LPT", StringComparison.Ordinal))
        && char.IsDigit(upperStem[3]);
}
