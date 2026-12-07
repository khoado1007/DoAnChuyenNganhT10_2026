using ITManagement.API.Responses;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>Quản trị hồ sơ máy cục bộ, hạn mức số tệp chung và đối soát Agent (chỉ Admin).</summary>
[ApiController]
[Route("api/profiles")]
[Authorize(Policy = "AdminOnly")]
[RequestSizeLimit(8192)]
public sealed class ProfilesController(
    IProfileAdminService profileAdmin,
    IProfileReconciliationService reconciliation) : ControllerBase
{
    /// <summary>Liệt kê toàn bộ hồ sơ máy của nhân viên kèm tổng số tệp đã dùng và hạn mức chung.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ProfileSummaryResponse>>>> List(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<ProfileSummaryResponse>>.Ok(await profileAdmin.ListProfilesAsync(ct)));

    /// <summary>Yêu cầu Agent đối soát lại danh sách tệp thực tế khi có thao tác ở trạng thái chưa rõ kết quả.</summary>
    [HttpPost("{id:guid}/reconcile")]
    public async Task<IActionResult> Reconcile(Guid id, CancellationToken ct)
    {
        await reconciliation.ReconcileAsync(id, ct);
        return Ok(ApiResponse<object>.Ok(new { reconciled = true }));
    }

    /// <summary>Xem 20 sự kiện lịch sử đối soát gần nhất của hồ sơ.</summary>
    [HttpGet("{id:guid}/reconciliation-history")]
    public async Task<IActionResult> ReconciliationHistory(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<ProfileReconciliationEvent>>.Ok(
            await reconciliation.ReconciliationHistoryAsync(id, ct)));

    /// <summary>Cập nhật hạn mức số lượng tệp chung trên toàn bộ các máy cho tài khoản sở hữu hồ sơ.</summary>
    [HttpPut("{id:guid}/quota")]
    public async Task<ActionResult<ApiResponse<object>>> SetQuota(
        Guid id,
        [FromBody] SetProfileQuotaRequest request,
        CancellationToken ct)
    {
        await profileAdmin.SetProfileQuotaAsync(id, request.MaxFiles, ct);
        return Ok(ApiResponse<object>.Ok(new { updated = true, maxFiles = request.MaxFiles }));
    }
}
