namespace ITManagement.Application.Common.Options;

/// <summary>
/// Cấu hình vận hành môi trường mô phỏng máy làm việc (ánh xạ từ section <c>Simulation</c>).
/// </summary>
public sealed class SimulationOptions
{
    public const string SectionName = "Simulation";

    /// <summary>
    /// <c>true</c> để điều phối thao tác tệp qua Agent máy trạm;
    /// <c>false</c> (mặc định triển khai web) để lưu trực tiếp trên kho tệp của máy chủ.
    /// </summary>
    public bool UseAgent { get; set; }

    /// <summary>
    /// Chiến lược lưu trữ blob mô phỏng ở chế độ Server: <c>Database</c> (mặc định, lưu <c>bytea</c> bền vững trên PostgreSQL)
    /// hoặc <c>Disk</c> (lưu tệp cục bộ tại <see cref="StorageRoot"/>).
    /// </summary>
    public string BlobStorage { get; set; } = "Database";

    /// <summary>
    /// Thư mục gốc chứa blob tài liệu mô phỏng khi chạy ở chế độ Server với <c>BlobStorage = Disk</c>.
    /// </summary>
    public string? StorageRoot { get; set; }
}
