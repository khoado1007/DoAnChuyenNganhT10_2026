using ITManagement.Application.Common.Models;

namespace ITManagement.Application.Contracts.Simulation;

/// <summary>Thông tin chỉ đọc của một tệp thuộc người dùng bất kỳ trên máy mô phỏng.</summary>
public sealed record MachineFileInfo(string Name, string Extension, string Folder, long SizeBytes, string Owner);

/// <summary>Sự kiện thay đổi tệp đã hoàn tất trên máy mô phỏng.</summary>
public sealed record MachineFileEvent(string? FileName, string Kind, DateTime CompletedAt, string Owner);

/// <summary>Tổng hợp phân trang danh sách tệp và lịch sử thay đổi tệp trên một máy.</summary>
public sealed record MachineFileDetails(PagedResult<MachineFileInfo> Files, PagedResult<MachineFileEvent> History);
