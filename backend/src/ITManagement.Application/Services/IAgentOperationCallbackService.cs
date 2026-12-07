using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Application.Services;

/// <summary>
/// Giao thức callback dành riêng cho Agent máy trạm khi lấy lệnh, xin phép và báo kết quả thao tác tệp (ISP).
/// </summary>
public interface IAgentOperationCallbackService
{
    /// <summary>Agent thăm dò lệnh thao tác tệp tiếp theo đang chờ trên máy của mình.</summary>
    Task<AgentPollResponse> PollOperationAsync(string agentCredential, CancellationToken ct);

    /// <summary>Agent xác nhận quyền thực thi trước khi ghi xuống hệ thống tệp cục bộ.</summary>
    Task<AgentAuthorizeResponse> AuthorizeOperationAsync(string agentCredential, Guid operationId, CancellationToken ct, Guid? reconciliationId = null);

    /// <summary>Agent gửi kết quả thực thi và danh sách tệp mới nhất sau khi hoàn tất lệnh.</summary>
    Task HandleAgentResultAsync(string agentCredential, Guid operationId, AgentFileResult result, CancellationToken ct);
}
