using System.ComponentModel.DataAnnotations;

namespace ITManagement.Application.Contracts.Files;

/// <summary>Tham số phân trang danh sách hạn mức dung lượng lưu trữ.</summary>
public sealed class QuotaQuery
{
    [Range(1, 100000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

/// <summary>Yêu cầu Admin cập nhật hạn mức dung lượng lưu trữ cá nhân (tối đa 1 TiB).</summary>
public sealed class UpdateQuotaRequest
{
    public const long MaxQuotaBytes = 1L << 40;

    [Required, Range(typeof(long), "0", "1099511627776")]
    public long? QuotaBytes { get; init; }
}

/// <summary>Yêu cầu đối soát dung lượng lưu trữ (<c>Apply = false</c> chỉ xem trước, <c>true</c> áp dụng dọn dẹp).</summary>
public sealed class ReconcileStorageRequest
{
    public bool Apply { get; init; }
}

/// <summary>Thông tin hạn mức dung lượng lưu trữ của một người dùng.</summary>
public sealed record QuotaResponse(
    Guid UserId,
    string Username,
    long QuotaBytes,
    long UsedBytes,
    long AvailableBytes);

/// <summary>Báo cáo kết quả đối soát giữa metadata PostgreSQL và blob thực tế trên đĩa.</summary>
public sealed record ReconcileStorageResponse(
    bool Applied,
    long RecordedUsedBytes,
    long CalculatedUsedBytes,
    int OrphanFiles,
    int TombstoneFiles,
    int MissingLiveFiles,
    int InvalidMetadata,
    int SkippedEntries,
    bool CleanupBlocked,
    int DeletedFiles,
    int CleanupFailures);
