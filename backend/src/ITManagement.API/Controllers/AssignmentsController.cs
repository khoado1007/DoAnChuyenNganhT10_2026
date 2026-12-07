using ITManagement.API.Responses;
using ITManagement.Application.Contracts.Assets;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>Quản lý bàn giao, hoàn trả, thu hồi và lịch sử cấp phát thiết bị (Admin).</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
[Route("api/assets/{assetId:guid}")]
[RequestSizeLimit(8192)]
public sealed class AssignmentsController(IAssignmentService assignments) : ControllerBase
{
    /// <summary>Bàn giao thiết bị cho một nhân viên đang hoạt động.</summary>
    [HttpPost("assign")]
    public async Task<IActionResult> Assign(Guid assetId, AssignAssetRequest request, CancellationToken ct) =>
        Ok(ApiResponse<AssignmentResponse>.Ok(await assignments.AssignAsync(assetId, request, ct)));

    /// <summary>Ghi nhận nhân viên hoàn trả thiết bị.</summary>
    [HttpPost("return")]
    public async Task<IActionResult> Return(Guid assetId, CloseAssignmentRequest request, CancellationToken ct) =>
        Ok(ApiResponse<AssignmentResponse>.Ok(await assignments.CloseAsync(assetId, request, revoke: false, ct)));

    /// <summary>Thu hồi thiết bị đang được bàn giao.</summary>
    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke(Guid assetId, CloseAssignmentRequest request, CancellationToken ct) =>
        Ok(ApiResponse<AssignmentResponse>.Ok(await assignments.CloseAsync(assetId, request, revoke: true, ct)));

    /// <summary>Xem toàn bộ lịch sử bàn giao của thiết bị.</summary>
    [HttpGet("assignments")]
    public async Task<IActionResult> History(Guid assetId, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<AssignmentResponse>>.Ok(await assignments.HistoryAsync(assetId, ct)));
}
