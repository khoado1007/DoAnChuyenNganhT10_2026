using System.ComponentModel.DataAnnotations;
using ITManagement.Domain.Enums;

namespace ITManagement.Application.Contracts.Assets;

/// <summary>Yêu cầu tạo thiết bị CNTT mới.</summary>
public sealed record CreateAssetRequest(
    [Required, StringLength(50)] string AssetCode,
    [Required, StringLength(200)] string Name,
    [EnumDataType(typeof(AssetType))] AssetType Type = AssetType.Desktop,
    [StringLength(100)] string SerialNumber = "",
    [StringLength(100)] string Manufacturer = "",
    [StringLength(100)] string Model = "",
    [StringLength(200)] string Location = "",
    [StringLength(1000)] string Notes = "");

/// <summary>Yêu cầu cập nhật thông tin và trạng thái thiết bị CNTT.</summary>
public sealed record UpdateAssetRequest(
    [Required, StringLength(200)] string Name,
    [EnumDataType(typeof(AssetType))] AssetType Type,
    [EnumDataType(typeof(AssetStatus))] AssetStatus Status,
    [StringLength(100)] string SerialNumber = "",
    [StringLength(100)] string Manufacturer = "",
    [StringLength(100)] string Model = "",
    [StringLength(200)] string Location = "",
    [StringLength(1000)] string Notes = "");

/// <summary>Tham số tìm kiếm, lọc trạng thái và phân trang danh sách thiết bị.</summary>
public sealed record AssetQuery(
    [Range(1, 100000)] int Page = 1,
    [Range(1, 100)] int PageSize = 20,
    [StringLength(100)] string? Search = null,
    [EnumDataType(typeof(AssetStatus))] AssetStatus? Status = null);

/// <summary>Dữ liệu rút gọn của thiết bị phục vụ dropdown/bộ lọc và khai báo phần mềm hàng loạt.</summary>
public sealed record AssetLookupResponse(Guid Id, string AssetCode, string Name, AssetType Type, string Status);

/// <summary>Thông tin chi tiết thiết bị CNTT kèm trạng thái khóa bảo mật.</summary>
public sealed record AssetResponse(
    Guid Id,
    string AssetCode,
    string Name,
    AssetType Type,
    AssetStatus Status,
    string SerialNumber,
    string Manufacturer,
    string Model,
    string Location,
    string Notes,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    MachineLockState LockState = MachineLockState.Unlocked,
    DateTime? LockedAt = null,
    string? LockReason = null);
