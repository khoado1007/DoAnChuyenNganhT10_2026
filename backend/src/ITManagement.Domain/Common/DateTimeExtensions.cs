namespace ITManagement.Domain.Common;

/// <summary>
/// Tiện ích chuẩn hóa <see cref="DateTime"/> về múi giờ UTC (tránh lặp lại ở nhiều service).
/// </summary>
public static class DateTimeExtensions
{
    /// <summary>
    /// Đảm bảo giá trị thời gian có <see cref="DateTimeKind.Utc"/>.
    /// PostgreSQL/driver có thể trả <see cref="DateTimeKind.Unspecified"/> dù dữ liệu luôn lưu theo UTC.
    /// </summary>
    public static DateTime EnsureUtc(this DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    /// <summary>
    /// Đảm bảo giá trị thời gian nullable có <see cref="DateTimeKind.Utc"/>.
    /// </summary>
    public static DateTime? EnsureUtc(this DateTime? value) =>
        value.HasValue ? value.Value.EnsureUtc() : null;
}
