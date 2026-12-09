namespace ITManagement.Application.Contracts.Audit;

/// <summary>Một dòng nhật ký thao tác hệ thống trả về cho Admin (không chứa token hay nội dung tệp).</summary>
public sealed record AuditEventResponse(
    Guid Id,
    Guid? ActorId,
    string? ActorName,
    string Action,
    Guid ResourceId,
    DateTime CreatedAt,
    string? TargetLabel = null,
    string? Details = null);

/// <summary>Tham số lọc và phân trang nhật ký kiểm toán.</summary>
public sealed record AuditLogQuery(
    DateTimeOffset? From,
    DateTimeOffset? To,
    Guid? ActorId,
    string? Action,
    int Page = 1,
    int PageSize = 50);

/// <summary>Thông tin metadata tệp người dùng trên các máy mô phỏng dành cho Admin.</summary>
public sealed record AdminFileResponse(
    Guid Id,
    Guid ProfileId,
    Guid UserId,
    string? UserName,
    Guid AssetId,
    string? AssetName,
    string Folder,
    string Name,
    string Extension,
    long SizeBytes,
    string StorageBackend);

/// <summary>Tham số lọc và phân trang danh sách metadata tệp của Admin.</summary>
public sealed record AdminFileQuery(
    Guid? UserId,
    Guid? AssetId,
    string? Folder,
    int Page = 1,
    int PageSize = 50);
