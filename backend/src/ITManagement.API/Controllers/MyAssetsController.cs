using ITManagement.API.Responses;
using ITManagement.Application.Contracts.Assets;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>Truy vấn danh sách thiết bị đang được bàn giao cho chính nhân viên đang đăng nhập (SRP — tách khỏi <see cref="AssignmentsController"/>).</summary>
[ApiController]
[Authorize(Roles = "Employee")]
[Route("api/me/assets")]
public sealed class MyAssetsController(IAssignmentService assignments) : ControllerBase
{
    /// <summary>Liệt kê các thiết bị đang được giao cho nhân viên hiện tại.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<AssignmentResponse>>.Ok(await assignments.MineAsync(ct)));
}
