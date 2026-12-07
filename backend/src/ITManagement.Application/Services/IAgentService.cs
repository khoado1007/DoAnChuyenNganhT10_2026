using ITManagement.Application.Contracts.Agents;

namespace ITManagement.Application.Services;

/// <summary>Nghiệp vụ quản trị Agent dành cho Admin (cấp token, liệt kê, vô hiệu hóa — ISP).</summary>
public interface IAgentAdminService
{
    /// <summary>Cấp token dùng một lần để đăng ký agent mới cho thiết bị.</summary>
    Task<EnrollmentIssued> IssueAsync(IssueEnrollmentRequest request, CancellationToken ct);

    /// <summary>Cấp token khôi phục đăng ký agent (thu hồi agent cũ khi agent mới enroll).</summary>
    Task<EnrollmentIssued> IssueRecoveryAsync(IssueRecoveryRequest request, CancellationToken ct);

    /// <summary>Liệt kê toàn bộ agent đã đăng ký kèm trạng thái thiết bị.</summary>
    Task<IReadOnlyList<AgentResponse>> ListAsync(CancellationToken ct);

    /// <summary>Vô hiệu hóa agent theo mã định danh.</summary>
    Task DisableAsync(Guid id, CancellationToken ct);
}

/// <summary>Giao thức kết nối trực tiếp từ Agent máy trạm (enroll và heartbeat — ISP).</summary>
public interface IAgentProtocolService
{
    /// <summary>Đăng ký agent bằng token hợp lệ và trả về thông tin xác thực một lần.</summary>
    Task<AgentEnrolled> EnrollAsync(EnrollRequest request, CancellationToken ct);

    /// <summary>Xác thực agent và tiếp nhận heartbeat kèm thông số phần cứng.</summary>
    Task<HeartbeatAccepted> HeartbeatAsync(string credential, HeartbeatRequest request, CancellationToken ct);
}
