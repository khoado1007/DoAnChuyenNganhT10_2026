using ITManagement.API.Responses;
using ITManagement.Application.Contracts.Dashboard;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>Số liệu tổng quan hệ thống dành cho trang quản trị (chỉ Admin).</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = "AdminOnly")]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    /// <summary>Lấy thống kê tổng số tài khoản, thiết bị, thiết bị đã giao, agent và hồ sơ.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminOverviewResponse>>> Get(CancellationToken ct) =>
        Ok(ApiResponse<AdminOverviewResponse>.Ok(await dashboard.GetOverviewAsync(ct)));
}
