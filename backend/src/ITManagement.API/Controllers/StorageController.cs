using ITManagement.API.Responses;
using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Files;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>Quản trị hạn mức dung lượng lưu trữ cá nhân và đối soát vùng lưu trữ (chỉ Admin).</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
[Route("api/storage/quotas")]
[RequestSizeLimit(8192)]
public sealed class StorageController(IStorageAdminService storage) : ControllerBase
{
    /// <summary>Liệt kê hạn mức và dung lượng lưu trữ đã sử dụng của các tài khoản.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] QuotaQuery query, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<QuotaResponse>>.Ok(await storage.ListAsync(query, ct)));

    /// <summary>Cập nhật hạn mức dung lượng tối đa (0..1 TiB) cho một tài khoản.</summary>
    [HttpPut("{userId:guid}")]
    public async Task<IActionResult> Update(Guid userId, UpdateQuotaRequest request, CancellationToken ct) =>
        Ok(ApiResponse<QuotaResponse>.Ok(await storage.UpdateAsync(userId, request.QuotaBytes!.Value, ct)));

    /// <summary>Đối soát metadata, dung lượng đã dùng và dọn blob mồ côi/tombstone (khi <c>Apply = true</c>).</summary>
    [HttpPost("{userId:guid}/reconcile")]
    public async Task<IActionResult> Reconcile(Guid userId, ReconcileStorageRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ReconcileStorageResponse>.Ok(await storage.ReconcileAsync(userId, request.Apply, ct)));
}
