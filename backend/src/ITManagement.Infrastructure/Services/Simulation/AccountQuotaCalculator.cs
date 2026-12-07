using ITManagement.Application.Contracts.Simulation;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Entities.User;
using ITManagement.Domain.Enums;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Tính toán hạn mức số lượng tệp dùng chung trên toàn bộ các máy của một tài khoản
/// và dựng đối tượng <see cref="ProfileSnapshot"/> trả về cho giao diện.
/// </summary>
internal interface IAccountQuotaCalculator
{
    /// <summary>Tính tổng số tệp đã dùng, đang giữ chỗ và còn lại của tài khoản (Admin/Technician được miễn quota).</summary>
    Task<QuotaSnapshot> GetQuotaAsync(Guid userId, CancellationToken ct);

    /// <summary>Dựng ảnh chụp hồ sơ gồm danh sách tệp, quota chung và nội dung Base64 tùy chọn (khi đọc tệp).</summary>
    Task<ProfileSnapshot> BuildSnapshotAsync(
        DeviceSession session,
        LocalProfile profile,
        AppUser user,
        Asset asset,
        string? contentBase64,
        CancellationToken ct);
}

/// <inheritdoc />
internal sealed class AccountQuotaCalculator(AppDbContext db) : IAccountQuotaCalculator
{
    /// <inheritdoc />
    public async Task<QuotaSnapshot> GetQuotaAsync(Guid userId, CancellationToken ct)
    {
        var totals = await db.AppUsers
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Role,
                Limit = u.FileCountLimit,
                Used = db.LocalProfiles.Where(p => p.UserId == u.Id).Sum(p => p.UsedFiles),
                Reserved = (from op in db.ProfileOperations
                            join p in db.LocalProfiles on op.ProfileId equals p.Id
                            where p.UserId == u.Id && op.CompletedAt == null
                            select op.ReservedFiles).Sum()
            })
            .SingleAsync(ct);

        // Admin và Technician được miễn giới hạn số lượng tệp trên máy mô phỏng.
        if (totals.Role != UserRole.Employee)
        {
            return new QuotaSnapshot(0, totals.Used, totals.Reserved, int.MaxValue, OverQuota: false, Exempt: true);
        }

        var remaining = Math.Max(0, totals.Limit - totals.Used - totals.Reserved);
        return new QuotaSnapshot(totals.Limit, totals.Used, totals.Reserved, remaining, totals.Used > totals.Limit);
    }

    /// <inheritdoc />
    public async Task<ProfileSnapshot> BuildSnapshotAsync(
        DeviceSession session,
        LocalProfile profile,
        AppUser user,
        Asset asset,
        string? contentBase64,
        CancellationToken ct)
    {
        var files = await db.ProfileFiles.AsNoTracking()
            .Where(f => f.ProfileId == profile.Id)
            .OrderBy(f => f.Folder)
            .ThenBy(f => f.Name)
            .Select(f => new LocalFileDto(f.Id, f.Name, f.Folder, f.SizeBytes, f.Extension))
            .ToListAsync(ct);

        var quota = await GetQuotaAsync(user.Id, ct);
        return new ProfileSnapshot(
            session.Id,
            asset.Id,
            profile.Id,
            AuthConstants.FormatDomainUsername(user.Username),
            asset.Name,
            files,
            quota,
            contentBase64);
    }
}
