using System.ComponentModel.DataAnnotations;

namespace ITManagement.Application.Contracts.Files;

/// <summary>Tham số phân trang danh sách tệp lưu trữ cá nhân.</summary>
public sealed class FileQuery
{
    [Range(1, 100000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

/// <summary>Thông tin metadata một tệp lưu trữ cá nhân.</summary>
public sealed record FileResponse(
    Guid Id,
    string DisplayName,
    long SizeBytes,
    DateTime UploadedAt,
    string VirtualFolder);

/// <summary>Luồng nội dung và tên tệp đã làm sạch dùng khi tải xuống.</summary>
public sealed record FileDownload(Stream Content, string FileName);

/// <summary>Hằng số giới hạn kích thước tải lên tệp cá nhân (10 MiB nội dung, 11 MiB multipart request).</summary>
public static class FileUploadLimits
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    public const long MaxRequestBytes = 11 * 1024 * 1024;
}

/// <summary>Thông tin hạn mức dung lượng lưu trữ cá nhân của nhân viên.</summary>
public sealed record PersonalQuotaResponse(
    long QuotaBytes,
    long UsedBytes,
    long AvailableBytes,
    long MaxFileBytes);
