namespace ITManagement.Domain.Entities.Agents;

/// <summary>
/// Agent máy trạm đã đăng ký gắn với một tài sản (<see cref="AssetId"/>).
/// </summary>
public sealed class RegisteredAgent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AssetId { get; set; }
    public Guid InstanceId { get; set; }

    /// <summary>Chế độ vận hành của agent (ví dụ: <c>real</c>, <c>simulated</c>).</summary>
    public string Mode { get; set; } = "real";

    /// <summary>Mã băm SHA-256 của thông tin xác thực agent (không lưu bản rõ).</summary>
    public string CredentialHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime? DisabledAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedReason { get; set; }
    public DateTime? LastSeenAt { get; set; }

    /// <summary>Số thứ tự heartbeat gần nhất để chống phát lại (replay attack).</summary>
    public long LastSequence { get; set; }

    public string Hostname { get; set; } = string.Empty;
    public string Os { get; set; } = string.Empty;
    public string Cpu { get; set; } = string.Empty;
    public long RamBytes { get; set; }
    public string AgentVersion { get; set; } = string.Empty;
}
