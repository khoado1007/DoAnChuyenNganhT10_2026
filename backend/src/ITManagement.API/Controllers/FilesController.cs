using ITManagement.API.Responses;
using ITManagement.Application.Common.Models;
using ITManagement.Application.Contracts.Files;
using ITManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ITManagement.API.Controllers;

/// <summary>Tải lên, liệt kê, tải xuống và xóa tệp lưu trữ cá nhân của nhân viên.</summary>
[ApiController]
[Authorize(Roles = "Employee")]
[Route("api/files")]
public sealed class FilesController(IFileService files) : ControllerBase
{
    /// <summary>Lấy hạn mức dung lượng (byte) và phần còn lại của nhân viên hiện tại.</summary>
    [HttpGet("/api/me/storage-quota")]
    public async Task<ActionResult<ApiResponse<PersonalQuotaResponse>>> Quota(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(ApiResponse<PersonalQuotaResponse>.Ok(await files.GetQuotaAsync(ct)));
    }

    /// <summary>Tải một tệp duy nhất lên vùng lưu trữ riêng tư của nhân viên.</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(FileUploadLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = FileUploadLimits.MaxRequestBytes)]
    [ProducesResponseType(typeof(ApiResponse<FileResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status413RequestEntityTooLarge)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        if (Request.Form.Files.Count != 1)
        {
            return BadRequest(ApiResponse.Fail("Chỉ tải lên một file mỗi yêu cầu."));
        }

        await using var content = file.OpenReadStream();
        var result = await files.UploadAsync(file.FileName, content, ct);
        return CreatedAtAction(nameof(Download), new { id = result.Id }, ApiResponse<FileResponse>.Ok(result));
    }

    /// <summary>Liệt kê các tệp cá nhân thuộc nhân viên hiện tại (phân trang).</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<FileResponse>>>> List(
        [FromQuery] FileQuery query,
        CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<FileResponse>>.Ok(await files.ListAsync(query, ct)));

    /// <summary>Tải xuống nội dung tệp cá nhân kèm header bảo mật <c>no-store</c> và <c>nosniff</c>.</summary>
    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await files.DownloadAsync(id, ct);
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, "application/octet-stream", file.FileName);
    }

    /// <summary>Xóa mềm tệp cá nhân, hoàn trả dung lượng quota và dọn blob trên đĩa.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await files.DeleteAsync(id, ct);
        return NoContent();
    }
}
