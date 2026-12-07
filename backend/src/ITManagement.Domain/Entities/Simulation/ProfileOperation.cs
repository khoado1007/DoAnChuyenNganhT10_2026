using ITManagement.Domain.Common;

namespace ITManagement.Domain.Entities.Simulation;

/// <summary>
/// Bản ghi lệnh thao tác tệp trong hồ sơ mô phỏng (phục vụ idempotency, kiểm soát quota và nhật ký).
/// </summary>
public sealed class ProfileOperation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Mã yêu cầu duy nhất do client gửi để nhận diện và chống thực thi trùng lặp khi retry.</summary>
    public Guid RequestId { get; set; }

    public Guid ProfileId { get; set; }
    public Guid SessionId { get; set; }
    public Guid AgentId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string State { get; set; } = ProfileOperationStates.Pending;
    public string CommandJson { get; set; } = string.Empty;
    public string? FileName { get; set; }

    /// <summary>Mã băm SHA-256 của payload yêu cầu để phát hiện tái sử dụng RequestId với nội dung khác.</summary>
    public string RequestHash { get; set; } = string.Empty;

    public string? ErrorCode { get; set; }

    /// <summary>Số suất quota tạm giữ trong lúc lệnh chờ Agent hoàn tất (0 hoặc 1).</summary>
    public int ReservedFiles { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
