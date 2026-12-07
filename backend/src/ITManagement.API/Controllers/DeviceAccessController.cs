using ITManagement.API.Responses;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>Quản trị quyền truy cập thiết bị tường minh cho người dùng (Admin).</summary>
[ApiController]
[Route("api/assets/{id:guid}/access")]
[Authorize(Policy = "AdminOnly")]
[RequestSizeLimit(8192)]
public sealed class DeviceAccessController(IDeviceAccessService deviceAccess) : ControllerBase
{
    /// <summary>Liệt kê người dùng hiện được cấp quyền truy cập thiết bị.</summary>
    [HttpGet]
    public async Task<IActionResult> List(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await deviceAccess.AccessAsync(id, ct)));

    /// <summary>Cấp quyền truy cập thiết bị cho một nhân viên.</summary>
    [HttpPut("{userId:guid}")]
    public async Task<IActionResult> Grant(Guid id, Guid userId, CancellationToken ct)
    {
        await deviceAccess.SetAccessAsync(id, userId, grant: true, ct);
        return Ok(ApiResponse<object>.Ok(new { granted = true }));
    }

    /// <summary>Thu hồi quyền truy cập thiết bị và đóng ngay phiên đang mở của người dùng trên máy.</summary>
    [HttpDelete("{userId:guid}")]
    public async Task<IActionResult> Revoke(Guid id, Guid userId, CancellationToken ct)
    {
        await deviceAccess.SetAccessAsync(id, userId, grant: false, ct);
        return Ok(ApiResponse<object>.Ok(new { revoked = true }));
    }
}
