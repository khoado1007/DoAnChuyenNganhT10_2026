using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Common.Options;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Entities.User;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Ngữ cảnh phiên thiết bị đã được xác thực đầy đủ quyền, trạng thái tài khoản, máy, khóa bảo mật và kho lưu trữ.
/// </summary>
internal sealed record ValidatedDeviceSession(
    DeviceSession Session,
    LocalProfile Profile,
    AppUser User,
    Asset Asset);

/// <summary>
/// Xác thực tập trung phiên làm việc hiện tại trên máy mô phỏng (dùng chung cho hồ sơ tệp và cấu hình máy,
/// tránh tải thừa danh sách tệp/quota như khi gọi gián tiếp <c>GetProfileSnapshotAsync</c>).
/// </summary>
internal interface IDeviceSessionValidator
{
    /// <summary>Kiểm tra tính hợp lệ của phiên <paramref name="sessionId"/> trên máy <paramref name="assetId"/>.</summary>
    Task<ValidatedDeviceSession> ValidateAsync(Guid assetId, Guid sessionId, CancellationToken ct);
}

/// <inheritdoc />
internal sealed class DeviceSessionValidator(
    AppDbContext db,
    ICurrentUserService current,
    TimeProvider clock,
    IOptionsMonitor<SimulationOptions> options) : IDeviceSessionValidator
{
    /// <inheritdoc />
    public async Task<ValidatedDeviceSession> ValidateAsync(Guid assetId, Guid sessionId, CancellationToken ct)
    {
        if (!SimulationAccessRules.CanUseMachine(current.Role) || current.UserId is not Guid userId)
        {
            throw SimulationAccessRules.Forbidden();
        }

        var session = await db.DeviceSessions.SingleOrDefaultAsync(
            s => s.Id == sessionId && s.AssetId == assetId && s.UserId == userId && s.EndedAt == null,
            ct)
            ?? throw SimulationAccessRules.Forbidden("Phiên làm việc không tồn tại hoặc đã kết thúc.");

        if (session.IsExpired(clock.GetUtcNow().UtcDateTime))
        {
            throw SimulationAccessRules.Forbidden("Phiên làm việc đã hết hạn.");
        }

        var user = await db.AppUsers.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw SimulationAccessRules.Forbidden();

        if (user.Status != UserStatus.Active || user.SecurityVersion != session.SecurityVersion)
        {
            throw SimulationAccessRules.Forbidden("Tài khoản đã thay đổi trạng thái hoặc phiên bản bảo mật.");
        }

        var asset = await db.Assets.AsNoTracking().SingleOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new NotFoundException("Asset", assetId);

        if (!asset.Status.IsUsableForSession())
        {
            throw SimulationAccessRules.Forbidden("Thiết bị không khả dụng.");
        }

        if (asset.IsLocked && user.Role == UserRole.Employee)
        {
            throw SimulationAccessRules.DeviceLocked();
        }

        var useAgent = options.CurrentValue.UseAgent;
        if (useAgent)
        {
            var hasGrant = await db.DeviceAccessGrants.AnyAsync(
                g => g.AssetId == assetId && g.UserId == userId && g.RevokedAt == null,
                ct);
            if (!hasGrant)
            {
                throw SimulationAccessRules.Forbidden("Quyền truy cập thiết bị đã bị thu hồi.");
            }
        }

        var profile = await db.LocalProfiles.SingleOrDefaultAsync(p => p.Id == session.ProfileId, ct)
            ?? throw new NotFoundException("LocalProfile", session.ProfileId);

        var expectedBackend = useAgent ? StorageBackends.Agent : StorageBackends.Server;
        if (profile.UserId != userId || profile.AssetId != assetId || profile.StorageBackend != expectedBackend)
        {
            throw SimulationAccessRules.Forbidden("Vùng lưu trữ không thuộc phiên hiện tại hoặc cần chuyển dữ liệu Agent cũ.");
        }

        if (!useAgent && !asset.IsSimulatable)
        {
            throw SimulationAccessRules.Forbidden();
        }

        return new ValidatedDeviceSession(session, profile, user, asset);
    }
}
