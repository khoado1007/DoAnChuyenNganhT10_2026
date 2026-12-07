using System.Text.Json;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Metadata điều khiển cho một lần yêu cầu đối soát hồ sơ với Agent (lưu trong <c>ProfileOperation.CommandJson</c>).
/// Tuyệt đối không lưu nội dung tệp hay credential tại đây.
/// </summary>
internal sealed record ReconciliationAttempt(Guid Id, Guid ActorId, DateTime RequestedAt, int Version = 1);

/// <summary>
/// Tiện ích kiểm tra tính hợp lệ, thay thế danh sách tệp (<c>ProfileFiles</c>) từ Agent
/// và đọc/ghi <see cref="ReconciliationAttempt"/> — loại bỏ mã trùng lặp giữa callback và đối soát.
/// </summary>
internal static class ProfileInventoryHelper
{
    private const int MaxInventoryFiles = 10_000;
    private const string InvalidFileNameChars = "<>\"|?*";

    /// <summary>Đọc metadata đối soát từ <c>CommandJson</c>; trả <c>null</c> nếu không phải lệnh đối soát hợp lệ.</summary>
    public static ReconciliationAttempt? ReadAttempt(ProfileOperation operation)
    {
        if (string.IsNullOrEmpty(operation.CommandJson))
        {
            return null;
        }

        try
        {
            var attempt = JsonSerializer.Deserialize<ReconciliationAttempt>(operation.CommandJson);
            return attempt is { Version: 1 } && attempt.Id != Guid.Empty && attempt.ActorId != Guid.Empty
                ? attempt
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Kiểm tra tính toàn vẹn, đường dẫn an toàn và tính duy nhất của danh sách tệp do Agent báo về.</summary>
    public static bool IsValidInventory(LocalFileDto[]? files)
    {
        if (files is null || files.Length > MaxInventoryFiles)
        {
            return false;
        }

        var ids = new HashSet<Guid>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            if (file is null
                || file.FileId == Guid.Empty
                || file.SizeBytes < 0
                || !ProfileFolders.IsAnyKnownFolder(file.Folder)
                || string.IsNullOrWhiteSpace(file.Name)
                || file.Name.Length > 512
                || file.Extension is null
                || file.Extension.Length > 32
                || file.Name.StartsWith('/')
                || file.Name.Contains('\\')
                || file.Name.Contains(':')
                || file.Name.Any(char.IsControl)
                || file.Name.Split('/').Any(part => part is "" or "." or ".." || part.EndsWith('.') || part.EndsWith(' '))
                || file.Name.Any(ch => InvalidFileNameChars.Contains(ch))
                || !string.Equals(file.Extension, Path.GetExtension(file.Name).ToLowerInvariant(), StringComparison.Ordinal))
            {
                return false;
            }

            if (!ids.Add(file.FileId) || !paths.Add($"{file.Folder}/{file.Name}"))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Đồng bộ lại toàn bộ bảng <c>profile_files</c> và <c>UsedFiles</c> cho hồ sơ từ snapshot Agent.</summary>
    public static async Task ReplaceInventoryAsync(
        AppDbContext db,
        LocalProfile profile,
        LocalFileDto[] files,
        CancellationToken ct)
    {
        profile.Ready = true;
        profile.UsedFiles = files.Count(f => ProfileFolders.IsWorkspaceFolder(f.Folder));

        var existingFiles = await db.ProfileFiles.Where(f => f.ProfileId == profile.Id).ToListAsync(ct);
        db.ProfileFiles.RemoveRange(existingFiles);

        foreach (var file in files)
        {
            db.ProfileFiles.Add(new ProfileFile
            {
                Id = file.FileId != Guid.Empty ? file.FileId : Guid.NewGuid(),
                ProfileId = profile.Id,
                Name = file.Name,
                Folder = file.Folder,
                Extension = file.Extension,
                SizeBytes = file.SizeBytes
            });
        }
    }
}
