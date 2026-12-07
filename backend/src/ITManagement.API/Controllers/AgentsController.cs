using ITManagement.API.Extensions;
using ITManagement.API.Responses;
using ITManagement.Application.Common.Exceptions;
using ITManagement.Application.Contracts.Agents;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ITManagement.API.Controllers;

/// <summary>
/// Quản lý vòng đời Agent (Admin) và tiếp nhận giao thức enroll, heartbeat, poll/authorize/result từ Agent máy trạm.
/// </summary>
[ApiController]
[Route("api/agents")]
[RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AgentsController(
    IAgentAdminService agentAdmin,
    IAgentProtocolService agentProtocol,
    IAgentOperationCallbackService operationCallbacks) : ControllerBase
{
    private const string AgentSchemePrefix = "Agent ";

    private string ExtractAgentCredential()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(AgentSchemePrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new AuthenticationRequiredException("Cần credential Agent.");
        }

        return header[AgentSchemePrefix.Length..];
    }

    /// <summary>Cấp phát token dùng một lần để đăng ký Agent mới cho thiết bị.</summary>
    [Authorize(Policy = "AdminOnly")]
    [HttpPost("enrollment-tokens")]
    public async Task<ActionResult<ApiResponse<EnrollmentIssued>>> Issue(IssueEnrollmentRequest request, CancellationToken ct) =>
        Ok(ApiResponse<EnrollmentIssued>.Ok(await agentAdmin.IssueAsync(request, ct)));

    /// <summary>Cấp phát token khôi phục để thay thế Agent hiện hành trên thiết bị.</summary>
    [Authorize(Policy = "AdminOnly")]
    [HttpPost("recovery-tokens")]
    public async Task<ActionResult<ApiResponse<EnrollmentIssued>>> IssueRecovery(IssueRecoveryRequest request, CancellationToken ct) =>
        Ok(ApiResponse<EnrollmentIssued>.Ok(await agentAdmin.IssueRecoveryAsync(request, ct)));

    /// <summary>Đăng ký Agent bằng token một lần và trả về credential ban đầu.</summary>
    [AllowAnonymous]
    [AgentAnonymousEnrollment]
    [EnableRateLimiting("agent-enrollment")]
    [HttpPost("enroll")]
    public async Task<ActionResult<ApiResponse<AgentEnrolled>>> Enroll(EnrollRequest request, CancellationToken ct) =>
        Ok(ApiResponse<AgentEnrolled>.Ok(await agentProtocol.EnrollAsync(request, ct)));

    /// <summary>Nhận heartbeat định kỳ kèm thông số phần cứng từ Agent.</summary>
    [AllowAnonymous]
    [AgentCredentialAuth]
    [EnableRateLimiting("agent-heartbeat")]
    [HttpPost("heartbeat")]
    public async Task<ActionResult<ApiResponse<HeartbeatAccepted>>> Heartbeat(HeartbeatRequest request, CancellationToken ct) =>
        Ok(ApiResponse<HeartbeatAccepted>.Ok(await agentProtocol.HeartbeatAsync(ExtractAgentCredential(), request, ct)));

    /// <summary>Liệt kê toàn bộ Agent đã đăng ký kèm trạng thái online/offline.</summary>
    [Authorize(Policy = "AdminOnly")]
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AgentResponse>>>> List(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<AgentResponse>>.Ok(await agentAdmin.ListAsync(ct)));

    /// <summary>Vô hiệu hóa Agent theo mã định danh.</summary>
    [Authorize(Policy = "AdminOnly")]
    [HttpPost("{id:guid}/disable")]
    public async Task<ActionResult<ApiResponse<bool>>> Disable(Guid id, CancellationToken ct)
    {
        await agentAdmin.DisableAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }

    /// <summary>Agent thăm dò (poll) lệnh thao tác hồ sơ đang chờ trong hàng đợi.</summary>
    [AllowAnonymous]
    [AgentCredentialAuth]
    [HttpPost("operations/poll")]
    public async Task<ActionResult<ApiResponse<AgentPollResponse>>> Poll(CancellationToken ct) =>
        Ok(ApiResponse<AgentPollResponse>.Ok(await operationCallbacks.PollOperationAsync(ExtractAgentCredential(), ct)));

    /// <summary>Agent xin xác nhận quyền thực thi lệnh trước khi ghi xuống đĩa cục bộ.</summary>
    [AllowAnonymous]
    [AgentCredentialAuth]
    [HttpPost("operations/{id:guid}/authorize")]
    public async Task<ActionResult<ApiResponse<AgentAuthorizeResponse>>> Authorize(
        Guid id,
        [FromBody] AgentAuthorizeRequest request,
        CancellationToken ct) =>
        Ok(ApiResponse<AgentAuthorizeResponse>.Ok(
            await operationCallbacks.AuthorizeOperationAsync(ExtractAgentCredential(), id, ct, request.ReconciliationId)));

    /// <summary>Agent nộp kết quả thực thi và danh sách tệp mới nhất sau khi hoàn tất lệnh.</summary>
    [AllowAnonymous]
    [AgentCredentialAuth]
    [HttpPost("operations/{id:guid}/result")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<object>>> SubmitResult(
        Guid id,
        [FromBody] AgentFileResult result,
        CancellationToken ct)
    {
        await operationCallbacks.HandleAgentResultAsync(ExtractAgentCredential(), id, result, ct);
        return Ok(ApiResponse<object>.Ok(new { accepted = true }));
    }
}
