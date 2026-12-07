using ITManagement.Application.Common.Exceptions;
using ITManagement.Application.Contracts.Agents;
using ITManagement.Application.Services;
using ITManagement.Domain.Entities.Agents;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using ITManagement.Infrastructure.Services.Simulation;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Quản lý vòng đời Agent máy trạm cho cả Admin (<see cref="IAgentAdminService"/>)
/// và giao thức enroll/heartbeat (<see cref="IAgentProtocolService"/>).
/// </summary>
internal sealed class AgentService(
    AppDbContext db,
    IAgentAuthenticator agentAuth,
    TimeProvider clock) : IAgentAdminService, IAgentProtocolService
{
    private const int EnrollmentTokenMinutes = 15;
    private const int OnlineHeartbeatThresholdSeconds = 90;
    private const int CredentialHexLength = 64;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static AuthenticationRequiredException InvalidCredential() =>
        new("Thông tin đăng ký hoặc credential Agent không hợp lệ.");

    /// <inheritdoc />
    public async Task<EnrollmentIssued> IssueAsync(IssueEnrollmentRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await LockActiveAssetAsync(request.AssetId, ct);

        var activeAgent = await db.Agents.SingleOrDefaultAsync(
            a => a.AssetId == request.AssetId && a.RevokedAt == null,
            ct);

        if (activeAgent is not null)
        {
            if (!request.ReplaceExisting)
            {
                throw new BusinessRuleException("Tài sản đã có Agent; không tự động thay credential.");
            }

            var revokedAt = Now;
            activeAgent.RevokedAt = revokedAt;
            activeAgent.RevokedReason = string.IsNullOrWhiteSpace(request.Reason)
                ? "Thay thế bởi quản trị viên"
                : request.Reason;
            activeAgent.DisabledAt ??= revokedAt;
        }

        var now = Now;
        // Hủy hiệu lực mọi token đăng ký chưa dùng trước đó của cùng thiết bị.
        await db.EnrollmentTokens
            .Where(t => t.AssetId == request.AssetId && t.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, now), ct);

        var secret = agentAuth.GenerateSecret();
        var token = new EnrollmentToken
        {
            AssetId = request.AssetId,
            Mode = request.Mode,
            TokenHash = agentAuth.HashSecret(secret),
            ExpiresAt = now.AddMinutes(EnrollmentTokenMinutes)
        };

        db.EnrollmentTokens.Add(token);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new EnrollmentIssued(secret, token.ExpiresAt);
    }

    /// <inheritdoc />
    public Task<EnrollmentIssued> IssueRecoveryAsync(IssueRecoveryRequest request, CancellationToken ct) =>
        IssueAsync(new IssueEnrollmentRequest(request.AssetId, request.Mode, ReplaceExisting: true, Reason: request.Reason), ct);

    /// <inheritdoc />
    public async Task<AgentEnrolled> EnrollAsync(EnrollRequest request, CancellationToken ct)
    {
        if (request.InstanceId == Guid.Empty)
        {
            throw new BusinessRuleException("Instance ID không hợp lệ.");
        }

        var hash = agentAuth.HashSecret(request.Token);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var token = await db.EnrollmentTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, ct)
            ?? throw InvalidCredential();

        await LockActiveAssetAsync(token.AssetId, ct);

        var now = Now;
        // Đánh dấu tiêu thụ token nguyên tử (chống hai tiến trình enroll cùng dùng một token).
        var consumed = await db.EnrollmentTokens
            .Where(t => t.Id == token.Id && t.ConsumedAt == null && t.ExpiresAt > now && t.Mode == request.Mode)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), ct);

        if (consumed != 1)
        {
            throw InvalidCredential();
        }

        var alreadyRegistered = await db.Agents.AnyAsync(
            a => (a.AssetId == token.AssetId && a.RevokedAt == null)
                 || (a.InstanceId == request.InstanceId && a.RevokedAt == null),
            ct);

        if (alreadyRegistered)
        {
            throw new BusinessRuleException("Tài sản hoặc instance đã có Agent đang hoạt động.");
        }

        var credential = agentAuth.GenerateSecret();
        var agent = new RegisteredAgent
        {
            AssetId = token.AssetId,
            InstanceId = request.InstanceId,
            Mode = token.Mode,
            CredentialHash = agentAuth.HashSecret(credential),
            CreatedAt = now
        };

        db.Agents.Add(agent);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new BusinessRuleException("Tài sản hoặc instance đã được đăng ký.");
        }

        await tx.CommitAsync(ct);
        return new AgentEnrolled(agent.Id, credential);
    }

    /// <inheritdoc />
    public async Task<HeartbeatAccepted> HeartbeatAsync(string credential, HeartbeatRequest request, CancellationToken ct)
    {
        if (credential.Length != CredentialHexLength)
        {
            throw InvalidCredential();
        }

        var hash = agentAuth.HashSecret(credential);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var agent = await db.LockAgentByCredentialHashAsync(hash, ct) ?? throw InvalidCredential();
        if (agent.RevokedAt is not null)
        {
            throw new UnauthorizedException("Agent đã bị thu hồi hoặc thay thế.");
        }

        if (agent.DisabledAt is not null)
        {
            throw new UnauthorizedException("Agent đã bị vô hiệu hóa.");
        }

        var assetAllowsHeartbeat = await db.Assets.AnyAsync(
            a => a.Id == agent.AssetId && a.Status != AssetStatus.Disabled && a.Status != AssetStatus.Retired,
            ct);

        if (!assetAllowsHeartbeat)
        {
            throw new UnauthorizedException("Tài sản không cho phép heartbeat.");
        }

        // Chống phát lại (replay): gói tin có sequence cũ không cập nhật LastSeenAt hay ghi đè thông số mới hơn.
        if (request.Sequence > agent.LastSequence)
        {
            agent.LastSequence = request.Sequence;
            agent.LastSeenAt = Now;
            agent.Hostname = request.Hostname;
            agent.Os = request.Os;
            agent.Cpu = request.Cpu;
            agent.RamBytes = request.RamBytes;
            agent.AgentVersion = request.AgentVersion;
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return new HeartbeatAccepted(agent.LastSeenAt, agent.LastSequence);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentResponse>> ListAsync(CancellationToken ct)
    {
        var onlineThreshold = Now.AddSeconds(-OnlineHeartbeatThresholdSeconds);
        return await (from a in db.Agents.AsNoTracking()
                      join asset in db.Assets.IgnoreQueryFilters() on a.AssetId equals asset.Id
                      orderby a.CreatedAt descending
                      select new AgentResponse(
                          a.Id,
                          a.AssetId,
                          a.InstanceId,
                          asset.AssetCode,
                          asset.Status.ToString(),
                          a.Mode,
                          a.RevokedAt != null ? "revoked" : (a.DisabledAt == null ? "active" : "disabled"),
                          a.RevokedAt == null && a.LastSeenAt != null && a.LastSeenAt > onlineThreshold ? "online" : "offline",
                          a.LastSeenAt,
                          a.Hostname,
                          a.Os,
                          a.Cpu,
                          a.RamBytes,
                          a.AgentVersion,
                          a.RevokedAt,
                          a.RevokedReason))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task DisableAsync(Guid id, CancellationToken ct)
    {
        var now = Now;
        // Lệnh UPDATE dùng chung khóa dòng với heartbeat nên không heartbeat nào commit được sau khi disable hoàn tất.
        var affected = await db.Agents
            .Where(a => a.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.DisabledAt, a => a.DisabledAt ?? now), ct);

        if (affected == 0)
        {
            throw new NotFoundException("Agent", id);
        }
    }

    private async Task<Asset> LockActiveAssetAsync(Guid assetId, CancellationToken ct)
    {
        var asset = await db.LockAssetAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);
        if (asset.Status is AssetStatus.Disabled or AssetStatus.Retired)
        {
            throw new UnauthorizedException("Tài sản đã vô hiệu hóa hoặc ngừng sử dụng.");
        }

        return asset;
    }
}
