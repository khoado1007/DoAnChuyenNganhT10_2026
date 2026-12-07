using System.ComponentModel.DataAnnotations;

namespace ITManagement.Application.Contracts.Agents;

/// <summary>Yêu cầu cấp token dùng một lần để đăng ký Agent mới (hoặc thay thế Agent hiện có).</summary>
public sealed record IssueEnrollmentRequest(
    Guid AssetId,
    [Required, RegularExpression("^(real|simulated)$")] string Mode,
    bool ReplaceExisting = false,
    [StringLength(200)] string? Reason = null);

/// <summary>Yêu cầu cấp token khôi phục để thay thế credential của Agent cũ trên thiết bị.</summary>
public sealed record IssueRecoveryRequest(
    Guid AssetId,
    [Required, RegularExpression("^(real|simulated)$")] string Mode,
    [StringLength(200)] string? Reason = null);

/// <summary>Payload Agent gửi lên khi đăng ký lần đầu bằng token 64 ký tự hex.</summary>
public sealed record EnrollRequest(
    [Required, StringLength(64, MinimumLength = 64)] string Token,
    Guid InstanceId,
    [Required, RegularExpression("^(real|simulated)$")] string Mode,
    [Range(1, 1)] int ProtocolVersion);

/// <summary>Gói tin heartbeat định kỳ từ Agent kèm số thứ tự chống replay và thông số phần cứng.</summary>
public sealed record HeartbeatRequest(
    [Range(1, long.MaxValue)] long Sequence,
    [Range(1, 1)] int ProtocolVersion,
    [Required, StringLength(200)] string Hostname,
    [Required, StringLength(200)] string Os,
    [Required, StringLength(200)] string Cpu,
    [Range(1, long.MaxValue)] long RamBytes,
    [Required, StringLength(40)] string AgentVersion);

/// <summary>Token đăng ký một lần trả về cho Admin (không lưu bản rõ trong DB).</summary>
public sealed record EnrollmentIssued(string Token, DateTime ExpiresAt);

/// <summary>Credential trả về một lần cho Agent sau khi đăng ký thành công.</summary>
public sealed record AgentEnrolled(Guid AgentId, string Credential, int HeartbeatIntervalSeconds = 30);

/// <summary>Xác nhận máy chủ đã tiếp nhận heartbeat của Agent.</summary>
public sealed record HeartbeatAccepted(DateTime? LastSeenAt, long LastSequence, int HeartbeatIntervalSeconds = 30);

/// <summary>Thông tin tổng hợp của một Agent hiển thị trên trang quản trị.</summary>
public sealed record AgentResponse(
    Guid Id,
    Guid AssetId,
    Guid InstanceId,
    string AssetCode,
    string AssetStatus,
    string Mode,
    string Policy,
    string Connectivity,
    DateTime? LastSeenAt,
    string Hostname,
    string Os,
    string Cpu,
    long RamBytes,
    string AgentVersion,
    DateTime? RevokedAt = null,
    string? RevokedReason = null);
