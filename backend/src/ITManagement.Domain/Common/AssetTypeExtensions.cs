using ITManagement.Domain.Enums;

namespace ITManagement.Domain.Common;

/// <summary>
/// Các phương thức mở rộng tập trung cho <see cref="AssetType"/> (tuân thủ nguyên lý OCP/DRY).
/// </summary>
public static class AssetTypeExtensions
{
    /// <summary>
    /// Danh sách loại thiết bị có thể tham gia môi trường mô phỏng máy làm việc và khóa mã hóa.
    /// </summary>
    public static readonly AssetType[] SimulatableTypes =
    [
        AssetType.Desktop,
        AssetType.Laptop,
        AssetType.Server
    ];

    /// <summary>
    /// Kiểm tra loại thiết bị có hỗ trợ mô phỏng phiên làm việc và cấu hình máy hay không.
    /// </summary>
    public static bool IsSimulatable(this AssetType type) =>
        type is AssetType.Desktop or AssetType.Laptop or AssetType.Server;

    /// <summary>
    /// Kiểm tra trạng thái thiết bị có cho phép người dùng đăng nhập sử dụng hay không.
    /// </summary>
    public static bool IsUsableForSession(this AssetStatus status) =>
        status is AssetStatus.Available or AssetStatus.Assigned;
}
