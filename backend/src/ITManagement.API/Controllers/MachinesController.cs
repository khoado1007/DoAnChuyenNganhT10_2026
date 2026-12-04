using ITManagement.API.Responses;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

[ApiController, Route("api/machines"), RequestSizeLimit(8192)]
public sealed class MachinesController(IDeviceSessionService sessions, IProfileOperationService profiles, IMachineLockService locks) : ControllerBase
{
    private const string MachineRoles = "Employee,Admin,Technician";

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(ApiResponse<object>.Ok(await sessions.MachinesAsync(ct)));

    [HttpGet("{id:guid}/lock"), Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> GetLock(Guid id, CancellationToken ct)
        => Ok(ApiResponse<MachineLockResponse>.Ok(await locks.GetAsync(id, ct)));

    [HttpPost("{id:guid}/lock"), Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Lock(Guid id, [FromBody] LockMachineRequest? request, CancellationToken ct)
        => Ok(ApiResponse<MachineLockResponse>.Ok(await locks.LockAsync(id, request ?? new(), ct)));

    [HttpPost("{id:guid}/unlock"), Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Unlock(Guid id, CancellationToken ct)
        => Ok(ApiResponse<MachineLockResponse>.Ok(await locks.UnlockAsync(id, ct)));

    [HttpPost("{id:guid}/sessions"), Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct) => Ok(ApiResponse<object>.Ok(await sessions.StartAsync(id, ct)));

    public sealed record PageEvent(long Sequence, bool Leaving);

    [HttpPost("{id:guid}/page"), Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> PageState(Guid id, [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        [FromBody] PageEvent change, CancellationToken ct)
    {
        await sessions.UpdatePageAsync(id, sessionId, change.Sequence, change.Leaving, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/logout"), Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> Logout(Guid id, [FromHeader(Name = "X-Device-Session")] Guid sessionId, CancellationToken ct)
    {
        await sessions.EndAsync(id, sessionId, ct);
        return Ok(ApiResponse<object>.Ok(new { ended = true }));
    }

    [HttpGet("{id:guid}/profile"), Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> GetProfile(Guid id, [FromHeader(Name = "X-Device-Session")] Guid sessionId, CancellationToken ct)
        => Ok(ApiResponse<ProfileSnapshot>.Ok(await profiles.GetProfileSnapshotAsync(id, sessionId, ct)));

    [HttpGet("{id:guid}/file-details"), Authorize(Roles = MachineRoles)]
    public async Task<IActionResult> FileDetails(Guid id, [FromHeader(Name = "X-Device-Session")] Guid sessionId,
        CancellationToken ct, [FromQuery] int filesPage = 1, [FromQuery] int historyPage = 1)
        => Ok(ApiResponse<MachineFileDetails>.Ok(await profiles.GetMachineFileDetailsAsync(id, sessionId, filesPage, historyPage, ct)));

    [HttpPost("{id:guid}/files/operations"), Authorize(Roles = MachineRoles), RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Operate(Guid id, [FromHeader(Name = "X-Device-Session")] Guid sessionId, [FromBody] FileActionRequest request, CancellationToken ct)
        => Ok(ApiResponse<ProfileSnapshot>.Ok(await profiles.ExecuteOperationAsync(id, sessionId, request, ct)));
}
