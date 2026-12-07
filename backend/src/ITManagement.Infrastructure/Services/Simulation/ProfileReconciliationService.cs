using System.Text.Json;
using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Triển khai <see cref="IProfileReconciliationService"/> điều phối lệnh đối soát hồ sơ với Agent và truy vấn lịch sử đối soát.
/// </summary>
internal sealed class ProfileReconciliationService(
    AppDbContext db,
    ICurrentUserService current,
    IAgentOperationDispatcher dispatcher,
    TimeProvider clock) : IProfileReconciliationService
{
    private const int CooldownSeconds = 15;
    private static readonly TimeSpan AgentWaitTimeout = TimeSpan.FromSeconds(10);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task ReconcileAsync(Guid profileId, CancellationToken ct)
    {
        if (current.Role != UserRole.Admin || current.UserId is not Guid actorId)
        {
            throw SimulationAccessRules.Forbidden("Chỉ Quản trị viên mới có quyền yêu cầu đối soát.");
        }

        LocalProfile profile;
        ProfileOperation operation;
        Guid agentId;
        ReconciliationAttempt attempt;

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            profile = await db.LockProfileAsync(profileId, ct)
                ?? throw new NotFoundException("LocalProfile", profileId);

            operation = await db.ProfileOperations
                .SingleOrDefaultAsync(o => o.ProfileId == profileId && o.CompletedAt == null, ct)
                ?? throw new SimulationException(409, "NO_PENDING_OPERATION", "Profile không có thao tác cần đối soát.");

            var now = Now;
            var previousAttempt = ProfileInventoryHelper.ReadAttempt(operation);
            var inCooldown =
                (operation.State == ProfileOperationStates.Pending && operation.CreatedAt > now.AddSeconds(-CooldownSeconds))
                || (operation.State == ProfileOperationStates.Reconciling && previousAttempt?.RequestedAt > now.AddSeconds(-CooldownSeconds));

            if (inCooldown)
            {
                throw new SimulationException(
                    409,
                    "OPERATION_IN_PROGRESS",
                    "Đang chờ Agent; vui lòng thử lại sau ít nhất 15 giây.");
            }

            var agent = await db.Agents.AsNoTracking().SingleOrDefaultAsync(
                a => a.Id == operation.AgentId
                     && a.AssetId == profile.AssetId
                     && a.DisabledAt == null
                     && a.RevokedAt == null,
                ct)
                ?? throw new SimulationException(503, "AGENT_UNAVAILABLE", "Agent gốc chưa sẵn sàng để đối soát profile.");

            agentId = agent.Id;
            attempt = new ReconciliationAttempt(Guid.NewGuid(), actorId, now);
            operation.CommandJson = JsonSerializer.Serialize(attempt);
            operation.State = ProfileOperationStates.Reconciling;

            db.AppAuditEvents.Add(new AppAuditEvent
            {
                ActorId = actorId,
                Action = "ProfileReconciliationRequested",
                ResourceId = profileId,
                CreatedAt = now
            });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var waiting = new TaskCompletionSource<AgentFileResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.RegisterWaiting(attempt.Id, waiting);
        dispatcher.Enqueue(agentId, new AgentFileCommand(
            operation.Id,
            profile.AssetId,
            profile.UserId,
            profile.Id,
            ProfileOperationKinds.Reconcile,
            Folder: null,
            Name: null,
            NewName: null,
            TargetFolder: null,
            FileId: null,
            ContentBase64: null,
            profile.MaxFiles,
            Now.AddMinutes(5),
            RecoveryOnly: true,
            ReconciliationId: attempt.Id));

        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(AgentWaitTimeout);
            var result = await waiting.Task.WaitAsync(deadline.Token);

            if (!result.Success)
            {
                throw new SimulationException(
                    502,
                    "RECONCILIATION_FAILED",
                    "Agent chưa đối soát được vùng lưu trữ. Quota đang giữ chỗ được giữ nguyên.");
            }
        }
        catch (OperationCanceledException)
        {
            dispatcher.Cancel(attempt.Id);
            // Phản hồi đến muộn từ Agent vẫn có thể hoàn tất đúng lần đối soát này một cách an toàn.
            throw new SimulationException(
                504,
                "RECONCILIATION_TIMEOUT",
                "Chưa nhận kết quả đối soát. Quota vẫn được giữ chỗ; có thể thử lại sau 15 giây.");
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProfileReconciliationEvent>> ReconciliationHistoryAsync(Guid profileId, CancellationToken ct)
    {
        if (current.Role != UserRole.Admin)
        {
            throw SimulationAccessRules.Forbidden("Chỉ Quản trị viên được xem nhật ký đối soát.");
        }

        if (!await db.LocalProfiles.AnyAsync(p => p.Id == profileId, ct))
        {
            throw new NotFoundException("LocalProfile", profileId);
        }

        return await (from audit in db.AppAuditEvents.AsNoTracking()
                      join user in db.AppUsers.AsNoTracking() on audit.ActorId equals (Guid?)user.Id into actors
                      from user in actors.DefaultIfEmpty()
                      where audit.ResourceId == profileId && audit.Action.StartsWith("ProfileReconciliation")
                      orderby audit.CreatedAt descending
                      select new ProfileReconciliationEvent(audit.CreatedAt, audit.Action, user == null ? null : user.Username))
            .Take(20)
            .ToListAsync(ct);
    }
}
