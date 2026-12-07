using ITManagement.API.Responses;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>
/// Quản lý chọn máy, khóa/mở khóa bảo mật máy, phiên làm việc và không gian tệp Desktop/Documents mô phỏng.
/// </summary>
[ApiController]
[Route("api/machines")]
[RequestSizeLimit(8192)]
public sealed class MachinesController(
    IDeviceSessionService sessions,
    IProfileWorkspaceService workspace,
    IMachineLockService locks) : ControllerBase
{
    private const string MachineRoles = "Employee,Admin,Technician";

    /// <summary>Liệt kê các máy đủ điều kiện hiển thị tại trang chọn máy (công khai).</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await sessions.MachinesAsync(ct)));

    /// <summary>Xem trạng thái khóa bảo mật và số tệp đang mã hóa của máy (Admin).</summary>
    [HttpGet("{id:guid}/lock")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> GetLock(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<MachineLockResponse>.Ok(await locks.GetAsync(id, ct)));

    /// <summary>Khóa bảo mật máy, đóng phiên Employee và mã hóa dữ liệu Employee bằng AES-256-GCM (Admin).</summary>
    [HttpPost("{id:guid}/lock")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Lock(Guid id, [FromBody] LockMachineRequest? request, CancellationToken ct) =>
        Ok(ApiResponse<MachineLockResponse>.Ok(await locks.LockAsync(id, request ?? new(), ct)));

    /// <summary>Giải mã toàn bộ tệp Employee và mở khóa máy (Admin).</summary>
    [HttpPost("{id:guid}/unlock")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Unlock(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<MachineLockResponse>.Ok(await locks.UnlockAsync(id, ct)));

    /// <summary>Mở phiên làm việc mới trên máy cho người dùng hiện tại.</summary>
    [HttpPost("{id:guid}/sessions")]
    [Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await sessions.StartAsync(id, ct)));

    /// <summary>Nhận tín hiệu rời trang / quay lại trang từ trình duyệt để đặt hoặc hủy ân hạn 60 giây.</summary>
    [HttpPost("{id:guid}/page")]
    [Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> PageState(
        Guid id,
        [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        [FromBody] MachinePageEventRequest change,
        CancellationToken ct)
    {
        await sessions.UpdatePageAsync(id, sessionId, change.Sequence, change.Leaving, ct);
        return NoContent();
    }

    /// <summary>Đăng xuất và giải phóng phiên làm việc trên máy ngay lập tức.</summary>
    [HttpPost("{id:guid}/logout")]
    [Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> Logout(
        Guid id,
        [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        CancellationToken ct)
    {
        await sessions.EndAsync(id, sessionId, ct);
        return Ok(ApiResponse<object>.Ok(new { ended = true }));
    }

    /// <summary>Lấy ảnh chụp hồ sơ tệp và hạn mức hiện tại của người dùng trên máy.</summary>
    [HttpGet("{id:guid}/profile")]
    [Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> GetProfile(
        Guid id,
        [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        CancellationToken ct) =>
        Ok(ApiResponse<ProfileSnapshot>.Ok(await workspace.GetProfileSnapshotAsync(id, sessionId, ct)));

    /// <summary>Xem bảng chỉ đọc toàn bộ tệp và lịch sử thay đổi tệp trên máy (có phân trang).</summary>
    [HttpGet("{id:guid}/file-details")]
    [Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> FileDetails(
        Guid id,
        [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        CancellationToken ct,
        [FromQuery] int filesPage = 1,
        [FromQuery] int historyPage = 1) =>
        Ok(ApiResponse<MachineFileDetails>.Ok(
            await workspace.GetMachineFileDetailsAsync(id, sessionId, filesPage, historyPage, ct)));

    /// <summary>Thực thi một thao tác tệp (tạo, đọc, sửa, đổi tên, di chuyển, sao chép, xóa, khôi phục).</summary>
    [HttpPost("{id:guid}/files/operations")]
    [Authorize(Roles = MachineRoles)]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Operate(
        Guid id,
        [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        [FromBody] FileActionRequest request,
        CancellationToken ct) =>
        Ok(ApiResponse<ProfileSnapshot>.Ok(await workspace.ExecuteOperationAsync(id, sessionId, request, ct)));
}
