using System.ComponentModel.DataAnnotations;

namespace ITManagement.Application.Contracts.Simulation;

/// <summary>Thông tin tóm tắt máy hiển thị trên trang chọn máy.</summary>
public sealed record MachineResponse(Guid Id, string AssetCode, string Name, string Mode, bool Locked = false);

/// <summary>Thông tin người dùng được cấp quyền truy cập tường minh một thiết bị.</summary>
public sealed record DeviceAccessResponse(Guid UserId, string Username, string FullName);

/// <summary>Thông tin phiên làm việc đang mở trên máy mô phỏng.</summary>
public sealed record DeviceSessionResponse(
    Guid SessionId,
    Guid DeviceId,
    Guid ProfileId,
    string DomainId,
    string DeviceName,
    DateTime ExpiresAt);

/// <summary>Tín hiệu beacon rời trang / quay lại trang từ trình duyệt để kiểm soát ân hạn 60 giây.</summary>
public sealed record MachinePageEventRequest(long Sequence, bool Leaving);

/// <summary>Yêu cầu thao tác tệp trong hồ sơ mô phỏng (kèm <c>RequestId</c> đảm bảo idempotency).</summary>
public sealed record FileActionRequest(
    [Required, StringLength(24)] string Kind,
    Guid RequestId,
    string? Folder = null,
    string? Name = null,
    string? NewName = null,
    string? TargetFolder = null,
    Guid? FileId = null,
    string? ContentBase64 = null);

/// <summary>Metadata tệp cục bộ trả về trong ảnh chụp hồ sơ.</summary>
public sealed record LocalFileDto(Guid FileId, string Name, string Folder, long SizeBytes, string Extension);

/// <summary>Kết quả thực thi lệnh tệp do Agent gửi về sau khi thao tác trên máy trạm.</summary>
public sealed record AgentFileResult(
    bool Success,
    string? ErrorCode,
    LocalFileDto[] Files,
    string? ContentBase64 = null,
    Guid? ReconciliationId = null);

/// <summary>Gói lệnh thao tác tệp được xếp hàng gửi xuống Agent máy trạm.</summary>
public sealed record AgentFileCommand(
    Guid OperationId,
    Guid DeviceId,
    Guid UserId,
    Guid ProfileId,
    string Kind,
    string? Folder,
    string? Name,
    string? NewName,
    string? TargetFolder,
    Guid? FileId,
    string? ContentBase64,
    int MaxFiles,
    DateTime ExpiresAt,
    bool RecoveryOnly = false,
    Guid? ReconciliationId = null);

/// <summary>Ảnh chụp hạn mức số lượng tệp dùng chung của tài khoản trên mọi máy.</summary>
public sealed record QuotaSnapshot(
    int MaxFiles,
    int UsedFiles,
    int ReservedFiles,
    int RemainingFiles,
    bool OverQuota,
    bool Exempt = false);

/// <summary>Ảnh chụp đầy đủ hồ sơ làm việc trên máy (danh sách tệp, quota và nội dung Base64 nếu là lệnh đọc).</summary>
public sealed record ProfileSnapshot(
    Guid SessionId,
    Guid DeviceId,
    Guid ProfileId,
    string DomainId,
    string DeviceName,
    IReadOnlyList<LocalFileDto> Files,
    QuotaSnapshot Quota,
    string? ContentBase64 = null);

/// <summary>Yêu cầu Admin cập nhật hạn mức số tệp chung của tài khoản (0..10.000).</summary>
public sealed record SetProfileQuotaRequest([Range(0, 10000)] int MaxFiles);

/// <summary>Dòng tổng hợp một hồ sơ cục bộ trên trang quản trị Quota.</summary>
public sealed record ProfileSummaryResponse(
    Guid ProfileId,
    Guid UserId,
    string Username,
    string FullName,
    Guid DeviceId,
    string DeviceName,
    string AssetCode,
    int MaxFiles,
    int UsedFiles,
    bool Ready,
    DateTime CreatedAt,
    string? PendingState = null,
    int ReservedFiles = 0,
    string StorageBackend = "Agent");

/// <summary>Một bản ghi lịch sử đối soát hồ sơ với Agent.</summary>
public sealed record ProfileReconciliationEvent(DateTime CreatedAt, string Action, string? Actor);

/// <summary>Payload Agent gửi khi xin xác nhận thực thi lệnh.</summary>
public sealed record AgentAuthorizeRequest(Guid? ReconciliationId = null);

/// <summary>Phản hồi thăm dò hàng đợi lệnh của Agent.</summary>
public sealed record AgentPollResponse(AgentFileCommand? Operation);

/// <summary>Phản hồi cho phép hoặc từ chối Agent thực thi lệnh.</summary>
public sealed record AgentAuthorizeResponse(bool Allowed, string? Reason = null);

/// <summary>Yêu cầu Admin khóa bảo mật máy kèm lý do tùy chọn.</summary>
public sealed record LockMachineRequest([StringLength(500)] string? Reason = null);

/// <summary>Trạng thái khóa bảo mật và số tệp Employee đang mã hóa của thiết bị.</summary>
public sealed record MachineLockResponse(
    Guid AssetId,
    string LockState,
    bool Locked,
    DateTime? LockedAt,
    Guid? LockedById,
    string? LockedByName,
    string? Reason,
    int EncryptedFiles);
