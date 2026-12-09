using System.Collections.Frozen;
using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Thực thi các thao tác tệp trực tiếp trên kho lưu trữ Server (<c>Simulation:UseAgent = false</c>)
/// với bảo vệ idempotency, khóa dòng chống deadlock và kiểm soát quota chung giữa nhiều máy.
/// </summary>
internal interface IServerProfileFileExecutor
{
    /// <summary>Thực thi một lệnh thao tác tệp trong giao dịch PostgreSQL và trả về ảnh chụp hồ sơ mới nhất.</summary>
    Task<ProfileSnapshot> ExecuteAsync(Guid assetId, Guid sessionId, FileActionRequest request, CancellationToken ct);
}

/// <inheritdoc />
internal sealed class ServerProfileFileExecutor(
    AppDbContext db,
    ICurrentUserService current,
    IDeviceSessionValidator sessionValidator,
    IAccountQuotaCalculator quotaCalculator,
    IServerProfileStorage storage,
    IAuditRecorder auditRecorder,
    TimeProvider clock) : IServerProfileFileExecutor
{
    private const int MaxRecycleBinFiles = 10;

    private delegate Task<FileActionOutcome> FileActionHandler(
        ServerProfileFileExecutor executor,
        FileActionContext context,
        CancellationToken ct);

    private static readonly FrozenDictionary<string, FileActionHandler> Handlers =
        new Dictionary<string, FileActionHandler>(StringComparer.Ordinal)
        {
            [ProfileOperationKinds.Ensure] = static (_, ctx, ct) => NoOpAsync(ctx, ct),
            [ProfileOperationKinds.List] = static (_, ctx, ct) => NoOpAsync(ctx, ct),
            [ProfileOperationKinds.Create] = static (self, ctx, ct) => self.CreateAsync(ctx, ct),
            [ProfileOperationKinds.Read] = static (self, ctx, ct) => self.ReadAsync(ctx, ct),
            [ProfileOperationKinds.Write] = static (self, ctx, ct) => self.WriteAsync(ctx, ct),
            [ProfileOperationKinds.Rename] = static (_, ctx, ct) => RenameAsync(ctx, ct),
            [ProfileOperationKinds.Move] = static (_, ctx, ct) => MoveOrRestoreAsync(ctx, ct),
            [ProfileOperationKinds.Restore] = static (_, ctx, ct) => MoveOrRestoreAsync(ctx, ct),
            [ProfileOperationKinds.Copy] = static (self, ctx, ct) => self.CopyAsync(ctx, ct),
            [ProfileOperationKinds.Delete] = static (self, ctx, ct) => self.DeleteAsync(ctx, ct),
            [ProfileOperationKinds.Purge] = static (self, ctx, ct) => self.PurgeAsync(ctx, ct)
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private sealed record FileActionOutcome(
        ProfileFile? TargetFile,
        string? ContentBase64 = null,
        string? ReplacedStorageKey = null);

    private sealed class FileActionContext(
        Guid assetId,
        Guid userId,
        LocalProfile profile,
        List<ProfileFile> files,
        FileActionRequest request,
        ProfileFile? existingFile)
    {
        public Guid AssetId { get; } = assetId;
        public Guid UserId { get; } = userId;
        public LocalProfile Profile { get; } = profile;
        public List<ProfileFile> Files { get; } = files;
        public FileActionRequest Request { get; } = request;
        public ProfileFile? ExistingFile { get; } = existingFile;

        /// <summary>Kiểm tra không trùng tên tệp (không phân biệt hoa/thường) trong cùng thư mục.</summary>
        public void EnsureUniqueName(string folder, string name, Guid? exceptFileId = null)
        {
            var duplicate = Files.Any(f =>
                f.Id != exceptFileId
                && f.Folder == folder
                && f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

            if (duplicate)
            {
                throw new SimulationException(409, "FILE_EXISTS", "Tên file đã tồn tại trong thư mục.");
            }
        }
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public async Task<ProfileSnapshot> ExecuteAsync(
        Guid assetId,
        Guid sessionId,
        FileActionRequest request,
        CancellationToken ct)
    {
        if (!SimulationAccessRules.CanUseMachine(current.Role) || current.UserId is not Guid userId)
        {
            throw SimulationAccessRules.Forbidden();
        }

        if (request.RequestId == Guid.Empty)
        {
            throw ServerFileValidator.InvalidFile("Thiếu mã thao tác.");
        }

        if (!Handlers.TryGetValue(request.Kind, out var handler))
        {
            throw ServerFileValidator.InvalidFile("Thao tác không được hỗ trợ.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Giữ nguyên thứ tự khóa như khi đăng nhập phiên: asset -> user -> profile.
        // Ngăn việc thu hồi quyền/khóa máy chạy đua với thao tác ghi tệp đang commit.
        await db.LockAssetNoTrackingAsync(assetId, ct);
        await db.LockRequiredUserAsync(userId, ct);

        var (session, profile, user, asset) = await sessionValidator.ValidateAsync(assetId, sessionId, ct);
        await db.LockRequiredProfileAsync(profile.Id, ct);
        await db.Entry(profile).ReloadAsync(ct);

        var requestHash = SimulationAccessRules.ComputeRequestHash(request);
        var replay = await TryHandleReplayAsync(session, profile, user, asset, request, requestHash, ct);
        if (replay is not null)
        {
            await tx.CommitAsync(ct);
            return replay;
        }

        if (await db.ProfileOperations.AnyAsync(o => o.ProfileId == profile.Id && o.CompletedAt == null, ct))
        {
            throw new SimulationException(409, "OPERATION_IN_PROGRESS", "Có thao tác lưu trữ cũ chưa được xác nhận.");
        }

        var files = await db.ProfileFiles.Where(f => f.ProfileId == profile.Id).ToListAsync(ct);
        if (ProfileOperationKinds.ConsumesQuota(request.Kind)
            && (await quotaCalculator.GetQuotaAsync(userId, ct)).RemainingFiles == 0)
        {
            throw new SimulationException(409, "FILE_COUNT_QUOTA_EXCEEDED", "Đã đạt giới hạn số file.");
        }

        var existingFile = ResolveAndGuardTargetFile(files, request);
        var context = new FileActionContext(assetId, userId, profile, files, request, existingFile);
        var outcome = await handler(this, context, ct);

        RecordCompletedOperation(profile, session, userId, asset, request, requestHash, outcome.TargetFile, files);
        await db.SaveChangesAsync(ct);

        // Dọn blob cũ (khi sửa nội dung TXT/CSV hoặc xóa vĩnh viễn từ Thùng rác) nếu không còn bản ghi nào tham chiếu.
        if (outcome.ReplacedStorageKey is not null
            && !await db.ProfileFiles.AnyAsync(
                f => f.ProfileId == profile.Id && f.StorageKey == outcome.ReplacedStorageKey,
                ct))
        {
            await storage.DeleteIfExistsAsync(assetId, userId, profile.Id, outcome.ReplacedStorageKey, ct);
        }

        var snapshot = await quotaCalculator.BuildSnapshotAsync(session, profile, user, asset, outcome.ContentBase64, ct);
        await tx.CommitAsync(ct);
        return snapshot;
    }

    private async Task<ProfileSnapshot?> TryHandleReplayAsync(
        DeviceSession session,
        LocalProfile profile,
        Domain.Entities.User.AppUser user,
        Domain.Entities.Asset.Asset asset,
        FileActionRequest request,
        string requestHash,
        CancellationToken ct)
    {
        var replay = await db.ProfileOperations.AsNoTracking()
            .SingleOrDefaultAsync(o => o.ProfileId == profile.Id && o.RequestId == request.RequestId, ct);

        if (replay is null)
        {
            return null;
        }

        if (!SimulationAccessRules.FixedTimeHashEquals(replay.RequestHash, requestHash))
        {
            throw new SimulationException(409, "IDEMPOTENCY_KEY_REUSED", "Mã thao tác đã dùng cho nội dung khác.");
        }

        if (replay.State != ProfileOperationStates.Completed)
        {
            throw new SimulationException(409, "OPERATION_IN_PROGRESS", "Thao tác cũ chưa hoàn tất.");
        }

        if (request.Kind == ProfileOperationKinds.Read)
        {
            throw new SimulationException(409, "READ_RESULT_EXPIRED", "Hãy mở lại file bằng yêu cầu mới.");
        }

        return await quotaCalculator.BuildSnapshotAsync(session, profile, user, asset, contentBase64: null, ct);
    }

    private static ProfileFile? ResolveAndGuardTargetFile(List<ProfileFile> files, FileActionRequest request)
    {
        if (request.Kind is ProfileOperationKinds.Ensure or ProfileOperationKinds.List or ProfileOperationKinds.Create)
        {
            return null;
        }

        var file = files.SingleOrDefault(f => f.Id == request.FileId)
            ?? throw new SimulationException(404, "FILE_NOT_FOUND", "Không tìm thấy file trong profile hiện tại.");

        var requiresRecycleBin = request.Kind is ProfileOperationKinds.Restore or ProfileOperationKinds.Purge;
        if (requiresRecycleBin != (file.Folder == ProfileFolders.RecycleBin))
        {
            throw ServerFileValidator.InvalidFile("Trạng thái file không phù hợp thao tác.");
        }

        // Chặn mọi thao tác (kể cả đổi tên, di chuyển, xóa, khôi phục) khi tệp đang mang cờ mã hóa khóa máy.
        if (file.Encrypted)
        {
            throw new SimulationException(
                423,
                "FILE_ENCRYPTED",
                "Nội dung file đang ở trạng thái mã hóa khóa máy; cần mở khóa máy trước.");
        }

        return file;
    }

    private static Task<FileActionOutcome> NoOpAsync(FileActionContext context, CancellationToken ct) =>
        Task.FromResult(new FileActionOutcome(TargetFile: null));

    private async Task<FileActionOutcome> CreateAsync(FileActionContext context, CancellationToken ct)
    {
        var folder = ServerFileValidator.ValidateWorkspaceFolder(context.Request.Folder);
        var name = ServerFileValidator.ValidateFileName(context.Request.Name);
        context.EnsureUniqueName(folder, name);

        var bytes = ServerFileValidator.DecodeBase64Content(context.Request.ContentBase64, storage.MaxPlaintextBytes);
        var key = await storage.WriteAsync(context.AssetId, context.UserId, context.Profile.Id, bytes, ct);

        var created = new ProfileFile
        {
            Id = Guid.NewGuid(),
            ProfileId = context.Profile.Id,
            Name = name,
            Folder = folder,
            Extension = Path.GetExtension(name).ToLowerInvariant(),
            SizeBytes = bytes.Length,
            StorageKey = key
        };

        db.ProfileFiles.Add(created);
        context.Files.Add(created);
        return new FileActionOutcome(created);
    }

    private async Task<FileActionOutcome> ReadAsync(FileActionContext context, CancellationToken ct)
    {
        var file = context.ExistingFile!;
        var bytes = await storage.ReadAsync(context.AssetId, context.UserId, context.Profile.Id, file.StorageKey, ct);
        return new FileActionOutcome(file, Convert.ToBase64String(bytes));
    }

    private async Task<FileActionOutcome> WriteAsync(FileActionContext context, CancellationToken ct)
    {
        var file = context.ExistingFile!;
        if (!ServerFileValidator.IsEditableTextExtension(file.Extension))
        {
            throw ServerFileValidator.InvalidFile("Chỉ sửa nội dung TXT/CSV trực tiếp.");
        }

        var bytes = ServerFileValidator.DecodeBase64Content(context.Request.ContentBase64, storage.MaxPlaintextBytes);
        var oldKey = file.StorageKey;
        file.StorageKey = await storage.WriteAsync(context.AssetId, context.UserId, context.Profile.Id, bytes, ct);
        file.SizeBytes = bytes.Length;
        return new FileActionOutcome(file, ReplacedStorageKey: oldKey);
    }

    private static Task<FileActionOutcome> RenameAsync(FileActionContext context, CancellationToken ct)
    {
        var file = context.ExistingFile!;
        var newName = ServerFileValidator.ValidateFileName(context.Request.NewName);
        context.EnsureUniqueName(file.Folder, newName, file.Id);

        file.Name = newName;
        file.Extension = Path.GetExtension(newName).ToLowerInvariant();
        return Task.FromResult(new FileActionOutcome(file));
    }

    private static Task<FileActionOutcome> MoveOrRestoreAsync(FileActionContext context, CancellationToken ct)
    {
        var file = context.ExistingFile!;
        var targetFolder = ServerFileValidator.ValidateWorkspaceFolder(context.Request.TargetFolder);
        context.EnsureUniqueName(targetFolder, file.Name, file.Id);

        file.Folder = targetFolder;
        return Task.FromResult(new FileActionOutcome(file));
    }

    private async Task<FileActionOutcome> CopyAsync(FileActionContext context, CancellationToken ct)
    {
        var source = context.ExistingFile!;
        var targetFolder = ServerFileValidator.ValidateWorkspaceFolder(context.Request.TargetFolder);
        var copyName = ServerFileValidator.ValidateFileName(context.Request.NewName ?? source.Name);
        context.EnsureUniqueName(targetFolder, copyName);

        // Xác minh blob gốc tồn tại và hợp lệ; hai bản ghi metadata có thể dùng chung blob bất biến cho tới khi ghi mới.
        await storage.ReadAsync(context.AssetId, context.UserId, context.Profile.Id, source.StorageKey, ct);

        var copy = new ProfileFile
        {
            Id = Guid.NewGuid(),
            ProfileId = context.Profile.Id,
            Name = copyName,
            Folder = targetFolder,
            Extension = Path.GetExtension(copyName).ToLowerInvariant(),
            SizeBytes = source.SizeBytes,
            StorageKey = source.StorageKey
        };

        db.ProfileFiles.Add(copy);
        context.Files.Add(copy);
        return new FileActionOutcome(copy);
    }

    private async Task<FileActionOutcome> DeleteAsync(FileActionContext context, CancellationToken ct)
    {
        var file = context.ExistingFile!;

        // Giới hạn số tệp trong Thùng rác cho Employee nhằm tránh lách quota 10 tệp và làm đầy dung lượng PostgreSQL.
        if (current.Role == Domain.Enums.UserRole.Employee)
        {
            var trashCount = await (from f in db.ProfileFiles.AsNoTracking()
                                    join p in db.LocalProfiles.AsNoTracking() on f.ProfileId equals p.Id
                                    where p.UserId == context.UserId && f.Folder == ProfileFolders.RecycleBin
                                    select f.Id)
                .CountAsync(ct);

            if (trashCount >= MaxRecycleBinFiles)
            {
                throw new SimulationException(
                    409,
                    "RECYCLE_BIN_FULL",
                    $"Thùng rác đã đạt giới hạn ({MaxRecycleBinFiles} file). Vui lòng xóa vĩnh viễn hoặc khôi phục bớt file trước.");
            }
        }

        // Phân biệt khi hai tệp trùng tên từ Desktop và Documents cùng được đưa vào Thùng rác.
        var nameExistsInBin = context.Files.Any(f =>
            f.Id != file.Id
            && f.Folder == ProfileFolders.RecycleBin
            && f.Name.Equals(file.Name, StringComparison.OrdinalIgnoreCase));

        if (nameExistsInBin)
        {
            file.Name = $"{Path.GetFileNameWithoutExtension(file.Name)}-{file.Id:N}{file.Extension}";
        }

        file.Folder = ProfileFolders.RecycleBin;
        return new FileActionOutcome(file);
    }

    private Task<FileActionOutcome> PurgeAsync(FileActionContext context, CancellationToken ct)
    {
        var file = context.ExistingFile!;
        var oldKey = file.StorageKey;
        db.ProfileFiles.Remove(file);
        context.Files.Remove(file);
        return Task.FromResult(new FileActionOutcome(file, ReplacedStorageKey: oldKey));
    }

    private void RecordCompletedOperation(
        LocalProfile profile,
        DeviceSession session,
        Guid userId,
        Domain.Entities.Asset.Asset asset,
        FileActionRequest request,
        string requestHash,
        ProfileFile? targetFile,
        List<ProfileFile> files)
    {
        var now = Now;
        profile.Ready = true;
        profile.UsedFiles = files.Count(f => ProfileFolders.IsWorkspaceFolder(f.Folder));

        var operation = new ProfileOperation
        {
            Id = Guid.NewGuid(),
            RequestId = request.RequestId,
            ProfileId = profile.Id,
            SessionId = session.Id,
            AgentId = Guid.Empty,
            Kind = request.Kind,
            FileName = request.Kind == ProfileOperationKinds.Read ? null : targetFile?.Name,
            State = ProfileOperationStates.Completed,
            RequestHash = requestHash,
            CreatedAt = now,
            ExpiresAt = now,
            CompletedAt = now
        };
        db.ProfileOperations.Add(operation);

        var auditAction = AuditActions.FromFileOperationKind(request.Kind);
        if (auditAction is not null)
        {
            var fileName = targetFile?.Name;
            var targetLabel = string.IsNullOrWhiteSpace(fileName)
                ? $"{asset.AssetCode} · {asset.Name}"
                : $"{fileName} · {asset.AssetCode}";
            var folder = targetFile?.Folder ?? request.Folder;
            var details = string.IsNullOrWhiteSpace(folder) ? asset.Name : $"{asset.Name} ({folder})";

            auditRecorder.Record(userId, auditAction, operation.Id, targetLabel, details, now);
        }
    }
}
