using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Triển khai <see cref="IProfileAdminService"/> phục vụ Admin xem danh sách hồ sơ và điều chỉnh hạn mức số tệp chung theo tài khoản.
/// </summary>
internal sealed class ProfileAdminService(
    AppDbContext db,
    ICurrentUserService current,
    IAuditRecorder auditRecorder,
    TimeProvider clock) : IProfileAdminService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ProfileSummaryResponse>> ListProfilesAsync(CancellationToken ct)
    {
        if (current.Role != UserRole.Admin)
        {
            throw SimulationAccessRules.Forbidden("Chỉ Quản trị viên mới có quyền xem danh sách Profile.");
        }

        return await (from p in db.LocalProfiles.AsNoTracking()
                      join u in db.AppUsers.AsNoTracking() on p.UserId equals u.Id
                      join a in db.Assets.AsNoTracking() on p.AssetId equals a.Id
                      where u.Role == UserRole.Employee
                      orderby p.CreatedAt descending
                      select new ProfileSummaryResponse(
                          p.Id,
                          u.Id,
                          u.Username,
                          u.FullName,
                          a.Id,
                          a.Name,
                          a.AssetCode,
                          u.FileCountLimit,
                          p.UsedFiles,
                          p.Ready,
                          p.CreatedAt,
                          db.ProfileOperations
                              .Where(o => o.ProfileId == p.Id && o.CompletedAt == null)
                              .Select(o => o.State)
                              .FirstOrDefault(),
                          db.ProfileOperations
                              .Where(o => o.ProfileId == p.Id && o.CompletedAt == null)
                              .Sum(o => o.ReservedFiles),
                          p.StorageBackend))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task SetProfileQuotaAsync(Guid profileId, int maxFiles, CancellationToken ct)
    {
        if (current.Role != UserRole.Admin)
        {
            throw SimulationAccessRules.Forbidden("Chỉ Quản trị viên mới có quyền điều chỉnh Quota.");
        }

        if (maxFiles < 0)
        {
            throw new SimulationException(400, "INVALID_QUOTA", "Hạn mức tệp không được âm.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var profile = await db.LocalProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.Id == profileId, ct)
            ?? throw new NotFoundException("LocalProfile", profileId);

        var owner = await db.LockRequiredUserAsync(profile.UserId, ct);
        var previousLimit = owner.FileCountLimit;
        owner.FileCountLimit = maxFiles;

        // Đồng bộ MaxFiles xuống toàn bộ hồ sơ của cùng nhân viên trên các máy.
        await db.LocalProfiles
            .Where(p => p.UserId == owner.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.MaxFiles, maxFiles), ct);

        auditRecorder.Record(
            current.UserId,
            AuditActions.ProfileQuotaUpdated,
            profile.Id,
            $"{owner.Username} · {owner.FullName}",
            $"Hạn mức: {previousLimit} → {maxFiles} file",
            clock.GetUtcNow().UtcDateTime);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
