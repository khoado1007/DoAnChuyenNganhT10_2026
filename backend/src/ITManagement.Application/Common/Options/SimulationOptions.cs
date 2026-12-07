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
    /// Thư mục gốc chứa blob tài liệu mô phỏng khi chạy ở chế độ Server.
    /// </summary>
    public string? StorageRoot { get; set; }
}
