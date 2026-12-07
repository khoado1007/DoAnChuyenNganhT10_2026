namespace ITManagement.Domain.Entities.Asset;

/// <summary>
/// Thông tin cấu hình phần cứng và danh sách phần mềm mô phỏng do Admin khai báo cho một thiết bị.
/// Không truy vấn trực tiếp phần cứng của máy chủ vận hành.
/// </summary>
public sealed class MachineSpecification
{
    public Guid AssetId { get; set; }
    public string? OperatingSystem { get; set; }
    public string? Processor { get; set; }
    public decimal? MemoryGb { get; set; }
    public decimal? DiskTotalGb { get; set; }
    public decimal? DiskFreeGb { get; set; }
    public bool? DiskEncryption { get; set; }
    public string? CollectorVersion { get; set; }
    public string? PrivateIp { get; set; }
    public string? PublicIp { get; set; }
    public DateTime? LastRestartedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Danh sách App/Service được tuần tự hóa dạng mảng JSON.</summary>
    public string SoftwareJson { get; set; } = "[]";
}
