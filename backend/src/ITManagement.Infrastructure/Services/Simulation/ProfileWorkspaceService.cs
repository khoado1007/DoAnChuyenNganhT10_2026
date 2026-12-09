using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Common.Models;
using ITManagement.Application.Common.Options;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Triển khai <see cref="IProfileWorkspaceService"/> cho không gian làm việc của người dùng trên máy mô phỏng.
/// Tách từ God class <c>ProfileOperationService</c> để đảm bảo SRP và ISP.
/// </summary>
internal sealed class ProfileWorkspaceService(
    AppDbContext db,
    IDeviceSessionValidator sessionValidator,
    IAccountQuotaCalculator quotaCalculator,
    IServerProfileFileExecutor serverExecutor,
    IAgentOperationDispatcher dispatcher,
    TimeProvider clock,
    IOptionsMonitor<SimulationOptions> options) : IProfileWorkspaceService
{
    private const int MachineDetailsPageSize = 10;
    private static readonly TimeSpan AgentWaitTimeout = TimeSpan.FromSeconds(10);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool UseAgent => options.CurrentValue.UseAgent;

    /// <inheritdoc />
    public async Task<ProfileSnapshot> GetProfileSnapshotAsync(Guid assetId, Guid sessionId, CancellationToken ct)
    {
        var (session, profile, user, asset) = await sessionValidator.ValidateAsync(assetId, sessionId, ct);
        return await quotaCalculator.BuildSnapshotAsync(session, profile, user, asset, contentBase64: null, ct);
    }

    /// <inheritdoc />
    public async Task<MachineFileDetails> GetMachineFileDetailsAsync(
        Guid assetId,
        Guid sessionId,
        int filesPage,
        int historyPage,
        CancellationToken ct)
    {
        var (_, _, user, _) = await sessionValidator.ValidateAsync(assetId, sessionId, ct);

        // Employee chỉ xem metadata và lịch sử của chính mình trên máy; Admin/Technician xem toàn bộ máy.
        var owners = from profile in db.LocalProfiles.AsNoTracking()
                     join u in db.AppUsers.AsNoTracking() on profile.UserId equals u.Id
                     where profile.AssetId == assetId
                           && (user.Role != Domain.Enums.UserRole.Employee || profile.UserId == user.Id)
                     select new { profile.Id, u.Username };

        var filesQuery = from file in db.ProfileFiles.AsNoTracking()
                         join owner in owners on file.ProfileId equals owner.Id
                         orderby file.Name, owner.Username, file.Id
                         select new MachineFileInfo(file.Name, file.Extension, file.Folder, file.SizeBytes, owner.Username);

        var historyQuery = from op in db.ProfileOperations.AsNoTracking()
                           join owner in owners on op.ProfileId equals owner.Id
                           where op.State == ProfileOperationStates.Completed
                                 && op.CompletedAt.HasValue
                                 && ProfileOperationKinds.FileChangeKinds.Contains(op.Kind)
                           orderby op.CompletedAt descending, op.Id descending
                           select new MachineFileEvent(op.FileName, op.Kind, op.CompletedAt!.Value, owner.Username);

        return new MachineFileDetails(
            await ReadPageAsync(filesQuery, filesPage, ct),
            await ReadPageAsync(historyQuery, historyPage, ct));
    }

    /// <inheritdoc />
    public async Task<ProfileSnapshot> ExecuteOperationAsync(
        Guid assetId,
        Guid sessionId,
        FileActionRequest request,
        CancellationToken ct)
    {
        if (!UseAgent)
        {
            return await serverExecutor.ExecuteAsync(assetId, sessionId, request, ct);
        }

        return await ExecuteViaAgentAsync(assetId, sessionId, request, ct);
    }

    private async Task<ProfileSnapshot> ExecuteViaAgentAsync(
        Guid assetId,
        Guid sessionId,
        FileActionRequest request,
        CancellationToken ct)
    {
        var (session, profile, user, asset) = await sessionValidator.ValidateAsync(assetId, sessionId, ct);

        if (request.Kind == ProfileOperationKinds.Reconcile)
        {
            throw SimulationAccessRules.Forbidden("Đối soát phải được Quản trị viên yêu cầu qua luồng riêng.");
        }

        if (request.RequestId == Guid.Empty)
        {
            throw new SimulationException(400, "INVALID_REQUEST_ID", "Request ID phải là GUID hợp lệ.");
        }

        var requestHash = SimulationAccessRules.ComputeRequestHash(request);
        var consumesQuota = ProfileOperationKinds.ConsumesQuota(request.Kind);
        var reservedDelta = consumesQuota ? 1 : 0;

        ProfileOperation operation;
        LocalProfile lockedProfile;
        Guid agentId;

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await db.LockRequiredUserAsync(user.Id, ct);
            lockedProfile = await db.LockRequiredProfileAsync(profile.Id, ct);

            var existingOp = await db.ProfileOperations.SingleOrDefaultAsync(
                o => o.ProfileId == profile.Id && o.RequestId == request.RequestId,
                ct);

            if (existingOp is not null)
            {
                var replaySnapshot = await HandleAgentReplayAsync(session, lockedProfile, user, asset, existingOp, requestHash, ct);
                await tx.CommitAsync(ct);
                return replaySnapshot;
            }

            if (consumesQuota && (await quotaCalculator.GetQuotaAsync(user.Id, ct)).RemainingFiles == 0)
            {
                throw new SimulationException(409, "FILE_COUNT_QUOTA_EXCEEDED", "Đã đạt giới hạn số lượng tệp (Quota).");
            }

            // Một profile chỉ được có tối đa một thao tác chưa xác nhận (kể cả list/read).
            if (await db.ProfileOperations.AnyAsync(o => o.ProfileId == profile.Id && o.CompletedAt == null, ct))
            {
                throw new SimulationException(
                    409,
                    "OPERATION_IN_PROGRESS",
                    "Thao tác trước đó chưa được Agent xác nhận. Vui lòng kiểm tra trạng thái trước khi thao tác tiếp.");
            }

            var agent = await db.Agents.AsNoTracking()
                .SingleOrDefaultAsync(a => a.AssetId == assetId && a.RevokedAt == null && a.DisabledAt == null, ct)
                ?? throw new SimulationException(503, "AGENT_UNAVAILABLE", "Agent trên thiết bị chưa sẵn sàng.");

            agentId = agent.Id;
            var historyFileName = await ResolveHistoryFileNameAsync(profile.Id, request, ct);
            var now = Now;

            operation = new ProfileOperation
            {
                Id = Guid.NewGuid(),
                RequestId = request.RequestId,
                ProfileId = profile.Id,
                SessionId = session.Id,
                AgentId = agentId,
                Kind = request.Kind,
                FileName = historyFileName,
                State = ProfileOperationStates.Pending,
                RequestHash = requestHash,
                ReservedFiles = reservedDelta,
                ExpiresAt = now.AddMinutes(5),
                CreatedAt = now
            };

            db.ProfileOperations.Add(operation);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var result = await DispatchAndWaitAsync(agentId, operation, asset.Id, user.Id, lockedProfile, request, ct);
        if (!result.Success)
        {
            throw SimulationAccessRules.MapAgentFileError(result.ErrorCode);
        }

        var reloadedProfile = await db.LocalProfiles.AsNoTracking().SingleAsync(p => p.Id == profile.Id, ct);
        return await quotaCalculator.BuildSnapshotAsync(session, reloadedProfile, user, asset, result.ContentBase64, ct);
    }

    private async Task<ProfileSnapshot> HandleAgentReplayAsync(
        DeviceSession session,
        LocalProfile lockedProfile,
        Domain.Entities.User.AppUser user,
        Domain.Entities.Asset.Asset asset,
        ProfileOperation existingOp,
        string requestHash,
        CancellationToken ct)
    {
        if (!SimulationAccessRules.FixedTimeHashEquals(existingOp.RequestHash, requestHash))
        {
            throw new SimulationException(409, "IDEMPOTENCY_KEY_REUSED", "Request ID đã được dùng cho nội dung thao tác khác.");
        }

        switch (existingOp.State)
        {
            case ProfileOperationStates.Completed:
                if (existingOp.Kind == ProfileOperationKinds.Read)
                {
                    throw new SimulationException(409, "READ_RESULT_EXPIRED", "Kết quả đọc không còn trong bộ nhớ. Hãy mở file lại.");
                }

                return await quotaCalculator.BuildSnapshotAsync(session, lockedProfile, user, asset, contentBase64: null, ct);

            case ProfileOperationStates.Reconciled:
                throw new SimulationException(
                    409,
                    "OPERATION_RECONCILED",
                    "Đã đối soát vùng lưu trữ. Kiểm tra danh sách file trước khi tạo thao tác mới.");

            case ProfileOperationStates.Pending:
            case ProfileOperationStates.Unknown:
            case ProfileOperationStates.Reconciling:
                throw new SimulationException(
                    409,
                    "OPERATION_IN_PROGRESS",
                    "Thao tác trước đó đang chờ Agent xác nhận; hãy thử lại bằng cùng Request ID.");

            case ProfileOperationStates.Failed:
                throw SimulationAccessRules.MapAgentFileError(existingOp.ErrorCode);

            default:
                throw new SimulationException(409, "OPERATION_IN_PROGRESS", "Trạng thái thao tác không hợp lệ.");
        }
    }

    private async Task<string?> ResolveHistoryFileNameAsync(Guid profileId, FileActionRequest request, CancellationToken ct)
    {
        if (!ProfileOperationKinds.FileChangeKinds.Contains(request.Kind))
        {
            return null;
        }

        var rawName = request.NewName
            ?? request.Name
            ?? await db.ProfileFiles
                .Where(f => f.ProfileId == profileId && f.Id == request.FileId)
                .Select(f => f.Name)
                .FirstOrDefaultAsync(ct);

        return rawName is { Length: <= 512 } ? Path.GetFileName(rawName) : null;
    }

    private async Task<AgentFileResult> DispatchAndWaitAsync(
        Guid agentId,
        ProfileOperation operation,
        Guid assetId,
        Guid userId,
        LocalProfile lockedProfile,
        FileActionRequest request,
        CancellationToken ct)
    {
        var command = new AgentFileCommand(
            operation.Id,
            assetId,
            userId,
            lockedProfile.Id,
            request.Kind,
            request.Folder,
            request.Name,
            request.NewName,
            request.TargetFolder,
            request.FileId,
            request.ContentBase64,
            lockedProfile.MaxFiles,
            operation.ExpiresAt);

        var tcs = new TaskCompletionSource<AgentFileResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.RegisterWaiting(operation.Id, tcs);
        dispatcher.Enqueue(agentId, command);

        try
        {
            using var timeoutCts = new CancellationTokenSource(AgentWaitTimeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
            return await tcs.Task.WaitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            dispatcher.Cancel(operation.Id);
            // Giữ trạng thái Unknown và giữ nguyên Quota Reservation cho tới khi Admin đối soát.
            await db.ProfileOperations
                .Where(o => o.Id == operation.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.State, ProfileOperationStates.Unknown), CancellationToken.None);

            throw new SimulationException(
                504,
                "AGENT_TIMEOUT",
                "Agent không phản hồi kịp thời. Thao tác ở trạng thái chưa rõ kết quả.");
        }
    }

    private static async Task<PagedResult<T>> ReadPageAsync<T>(IQueryable<T> query, int requestedPage, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var maxPage = Math.Max(1, (int)Math.Ceiling(count / (double)MachineDetailsPageSize));
        var page = Math.Clamp(requestedPage, 1, maxPage);
        var items = await query
            .Skip((page - 1) * MachineDetailsPageSize)
            .Take(MachineDetailsPageSize)
            .ToListAsync(ct);

        return PagedResult<T>.Create(items, page, MachineDetailsPageSize, count);
    }
}
