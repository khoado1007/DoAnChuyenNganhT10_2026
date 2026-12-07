using System.ComponentModel.DataAnnotations;
using ITManagement.Domain.Enums;

namespace ITManagement.Application.Contracts.Assets;

/// <summary>Yêu cầu bàn giao thiết bị cho nhân viên.</summary>
public sealed record AssignAssetRequest(
    Guid UserId,
    [StringLength(1000)] string? Notes);

/// <summary>Yêu cầu đóng lượt bàn giao (hoàn trả hoặc thu hồi).</summary>
public sealed record CloseAssignmentRequest(
    Guid AssignmentId,
    [StringLength(1000)] string? Notes);

/// <summary>Thông tin một lượt bàn giao / hoàn trả / thu hồi thiết bị.</summary>
public sealed record AssignmentResponse(
    Guid Id,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    Guid UserId,
    string Username,
    DateTime AssignedAt,
    DateTime? ReturnedAt,
    AssignmentStatus Status,
    string AssignedBy,
    string Notes,
    string? ClosedBy,
    string? CloseNotes);
