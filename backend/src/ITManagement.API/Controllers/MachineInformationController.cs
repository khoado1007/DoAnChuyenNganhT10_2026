using ITManagement.API.Responses;
using ITManagement.Application.Contracts.Assets;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ITManagement.API.Controllers;

/// <summary>Quản lý cấu hình phần cứng và danh sách App/Service mô phỏng (cho cả Admin và phiên máy người dùng).</summary>
[ApiController]
public sealed class MachineInformationController(
    IMachineInventoryAdminService adminInventory,
    IMachineWorkspaceInfoService workspaceInfo) : ControllerBase
{
    private const string MachineRoles = "Employee,Admin,Technician";

    /// <summary>Lấy thông tin cấu hình máy cho phiên làm việc hiện tại (ẩn đường dẫn cài đặt nhạy cảm).</summary>
    [HttpGet("api/machines/{id:guid}/information")]
    [Authorize(Roles = MachineRoles)]
    public async Task<ActionResult<ApiResponse<MachineInformationResponse>>> GetForSession(
        Guid id,
        [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        CancellationToken ct) =>
        Ok(ApiResponse<MachineInformationResponse>.Ok(await workspaceInfo.GetForSessionAsync(id, sessionId, ct)));

    /// <summary>Lấy đầy đủ thông tin cấu hình và phần mềm của thiết bị (chỉ Admin).</summary>
    [HttpGet("api/assets/{id:guid}/specification")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<ApiResponse<MachineInformationResponse>>> Get(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<MachineInformationResponse>.Ok(await adminInventory.GetAsync(id, ct)));

    /// <summary>Cập nhật cấu hình phần cứng và danh sách App/Service (tối đa 8 MiB, kiểm soát revision).</summary>
    [HttpPut("api/assets/{id:guid}/specification")]
    [Authorize(Policy = "AdminOnly")]
    [RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<MachineInformationResponse>>> Update(
        Guid id,
        UpdateMachineSpecificationRequest request,
        CancellationToken ct) =>
        Ok(ApiResponse<MachineInformationResponse>.Ok(await adminInventory.UpdateAsync(id, request, ct)));

    /// <summary>Gỡ một mục phần mềm khỏi máy sau khi Admin xác nhận tài khoản trực tiếp tại máy.</summary>
    [HttpPost("api/machines/{id:guid}/software/{softwareId:guid}/remove")]
    [Authorize(Roles = MachineRoles)]
    [EnableRateLimiting("software-approval")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<ApiResponse<MachineInformationResponse>>> RemoveSoftware(
        Guid id,
        Guid softwareId,
        [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        RemoveMachineSoftwareRequest request,
        CancellationToken ct) =>
        Ok(ApiResponse<MachineInformationResponse>.Ok(
            await workspaceInfo.RemoveSoftwareAsync(id, sessionId, softwareId, request, ct)));

    /// <summary>Khai báo hàng loạt cùng một danh sách phần mềm cho tối đa 50 máy.</summary>
    [HttpPost("api/assets/software/bulk")]
    [Authorize(Policy = "AdminOnly")]
    [RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<BulkMachineSoftwareResponse>>> AddSoftwareBulk(
        BulkMachineSoftwareRequest request,
        CancellationToken ct) =>
        Ok(ApiResponse<BulkMachineSoftwareResponse>.Ok(await adminInventory.AddSoftwareBulkAsync(request, ct)));
}
