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
/// Triển khai <see cref="IAgentOperationCallbackService"/> xử lý 3 callback từ Agent máy trạm:
/// thăm dò lệnh (<c>poll</c>), xin xác nhận thực thi (<c>authorize</c>) và nộp kết quả (<c>result</c>).
/// </summary>
internal sealed class AgentOperationCallbackService(
    AppDbContext db,
    IAgentAuthenticator agentAuth,
    IAgentOperationDispatcher dispatcher,
    TimeProvider clock) : IAgentOperationCallbackService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task<AgentPollResponse> PollOperationAsync(string agentCredential, CancellationToken ct)
    {
        var agent = await agentAuth.AuthenticateActiveAsync(agentCredential, ct);
        var command = dispatcher.Dequeue(agent.Id);

        if (command is not null)
        {
            await db.ProfileOperations
                .Where(o => o.Id == command.OperationId)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.DispatchedAt, Now), ct);
        }

        return new AgentPollResponse(command);
    }

    /// <inheritdoc />
    public async Task<AgentAuthorizeResponse> AuthorizeOperationAsync(
        string agentCredential,
        Guid operationId,
        CancellationToken ct,
        Guid? reconciliationId = null)
    {
        var agent = await agentAuth.AuthenticateActiveAsync(agentCredential, ct);
        var operation = await db.ProfileOperations.AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == operationId, ct);

        if (operation is null || operation.AgentId != agent.Id || operation.CompletedAt is not null)
        {
            return new AgentAuthorizeResponse(false, "OPERATION_NOT_FOUND");
        }

        if (ProfileInventoryHelper.ReadAttempt(operation) is not null || reconciliationId is not null)
        {
            var canReconcile = await CanReconcileAsync(operation, reconciliationId, ct);
            return new AgentAuthorizeResponse(canReconcile, "RECONCILIATION_AUTHORIZATION");
        }

        var session = await db.DeviceSessions.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == operation.SessionId, ct);

        if (session is null || session.EndedAt is not null || session.IsExpired(Now))
        {
            return new AgentAuthorizeResponse(false, "SESSION_EXPIRED");
        }

        var user = await db.AppUsers.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == session.UserId, ct);

        if (user is null || user.Status != UserStatus.Active || user.SecurityVersion != session.SecurityVersion)
        {
            return new AgentAuthorizeResponse(false, "USER_INVALID");
        }

        var asset = await db.Assets.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == session.AssetId, ct);

        if (asset is null || (asset.IsLocked && user.Role == UserRole.Employee))
        {
            return new AgentAuthorizeResponse(false, "DEVICE_LOCKED");
        }

        var hasGrant = await db.DeviceAccessGrants.AnyAsync(
            g => g.AssetId == session.AssetId && g.UserId == session.UserId && g.RevokedAt == null,
            ct);

        return hasGrant
            ? new AgentAuthorizeResponse(true)
            : new AgentAuthorizeResponse(false, "DEVICE_ACCESS_DENIED");
    }

    /// <inheritdoc />
    public async Task HandleAgentResultAsync(
        string agentCredential,
        Guid operationId,
        AgentFileResult result,
        CancellationToken ct)
    {
        var agent = await agentAuth.AuthenticateActiveAsync(agentCredential, ct);
        var known = await db.ProfileOperations.AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == operationId, ct);

        if (known is null || known.AgentId != agent.Id)
        {
            throw new NotFoundException("ProfileOperation", operationId);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Giữ nguyên thứ tự khóa: user -> profile -> operation.
        var ownerId = await db.LocalProfiles
            .Where(p => p.Id == known.ProfileId)
            .Select(p => p.UserId)
            .SingleAsync(ct);

        await db.LockRequiredUserAsync(ownerId, ct);
        var profile = await db.LockRequiredProfileAsync(known.ProfileId, ct);
        var operation = await db.LockOperationAsync(operationId, ct);

        if (operation is null || operation.AgentId != agent.Id)
        {
            throw new NotFoundException("ProfileOperation", operationId);
        }

        // Nhánh 1: kết quả của một lệnh đối soát (reconciliation).
        if (result.ReconciliationId is Guid attemptId)
        {
            var attempt = ProfileInventoryHelper.ReadAttempt(operation);
            if (operation.CompletedAt is not null
                || operation.State != ProfileOperationStates.Reconciling
                || attempt?.Id != attemptId)
            {
                return;
            }

            await ApplyReconciliationResultAsync(operation, profile, result, attempt, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            dispatcher.TryComplete(attemptId, result);
            return;
        }

        // Bỏ qua kết quả thường nếu lệnh đã chuyển sang đối soát.
        if (ProfileInventoryHelper.ReadAttempt(operation) is not null
            || operation.State is ProfileOperationStates.Reconciling or ProfileOperationStates.Reconciled)
        {
            return;
        }

        // Idempotent acknowledgement nếu lệnh đã hoàn tất trước đó.
        if (operation.CompletedAt is not null)
        {
            dispatcher.TryComplete(operationId, result);
            return;
        }

        await ApplyRegularOperationResultAsync(operation, profile, result, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        dispatcher.TryComplete(operationId, result);
    }

    private async Task<bool> CanReconcileAsync(ProfileOperation operation, Guid? attemptId, CancellationToken ct)
    {
        var attempt = ProfileInventoryHelper.ReadAttempt(operation);
        return operation.State == ProfileOperationStates.Reconciling
            && attemptId is not null
            && attempt?.Id == attemptId
            && attempt.RequestedAt.AddMinutes(5) > Now
            && await db.AppUsers.AnyAsync(
                u => u.Id == attempt.ActorId && u.Status == UserStatus.Active && u.Role == UserRole.Admin,
                ct);
    }

    private async Task ApplyReconciliationResultAsync(
        ProfileOperation operation,
        LocalProfile profile,
        AgentFileResult result,
        ReconciliationAttempt attempt,
        CancellationToken ct)
    {
        if (result.ContentBase64 is not null || (result.Success && !ProfileInventoryHelper.IsValidInventory(result.Files)))
        {
            throw new SimulationException(
                422,
                "INVALID_AGENT_INVENTORY",
                "Đối soát chỉ chấp nhận metadata hợp lệ, không nhận nội dung file.");
        }

        var now = Now;
        if (result.Success)
        {
            await ProfileInventoryHelper.ReplaceInventoryAsync(db, profile, result.Files, ct);
            operation.State = ProfileOperationStates.Reconciled;
            operation.ReservedFiles = 0;
            operation.CompletedAt = now;
            operation.ErrorCode = "OPERATION_RECONCILED";
        }
        else
        {
            // Giữ nguyên thao tác chưa rõ kết quả và suất quota đang giữ chỗ.
            operation.State = ProfileOperationStates.Unknown;
        }

        db.AppAuditEvents.Add(new AppAuditEvent
        {
            ActorId = attempt.ActorId,
            ResourceId = profile.Id,
            Action = result.Success ? "ProfileReconciliationCompleted" : "ProfileReconciliationFailed",
            CreatedAt = now
        });
    }

    private async Task ApplyRegularOperationResultAsync(
        ProfileOperation operation,
        LocalProfile profile,
        AgentFileResult result,
        CancellationToken ct)
    {
        var now = Now;

        if (result.Success)
        {
            if (!ProfileInventoryHelper.IsValidInventory(result.Files))
            {
                throw new SimulationException(
                    422,
                    "INVALID_AGENT_INVENTORY",
                    "Agent trả về metadata file không hợp lệ.");
            }

            await ProfileInventoryHelper.ReplaceInventoryAsync(db, profile, result.Files, ct);
            operation.ReservedFiles = 0;
            operation.State = ProfileOperationStates.Completed;
            operation.CompletedAt = now;

            db.AppAuditEvents.Add(new AppAuditEvent
            {
                ActorId = null,
                Action = "ProfileOperationCompleted",
                ResourceId = operation.Id,
                CreatedAt = now
            });
            return;
        }

        if (result.ErrorCode == "FILE_OPERATION_UNKNOWN")
        {
            // Giữ reservation và đánh dấu Unknown để Admin đối soát sau.
            operation.State = ProfileOperationStates.Unknown;
        }
        else
        {
            operation.ReservedFiles = 0;
            operation.State = ProfileOperationStates.Failed;
            operation.ErrorCode = result.ErrorCode;
            operation.CompletedAt = now;
        }
    }
}
