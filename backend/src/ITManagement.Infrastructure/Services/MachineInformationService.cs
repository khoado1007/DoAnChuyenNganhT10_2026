using ITManagement.Application.Contracts.Assets;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;
using ITManagement.Infrastructure.Persistence;
using ITManagement.Infrastructure.Services.Simulation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Quản lý cấu hình phần cứng và danh sách App/Service mô phỏng cho cả Admin (<see cref="IMachineInventoryAdminService"/>)
/// và phiên làm việc người dùng (<see cref="IMachineWorkspaceInfoService"/>).
/// Dùng trực tiếp <see cref="IDeviceSessionValidator"/> thay vì gọi thừa <c>GetProfileSnapshotAsync</c>.
/// </summary>
internal sealed class MachineInformationService(
    AppDbContext db,
    IDeviceSessionValidator sessionValidator,
    TimeProvider clock,
    UserManager<IdentityUser> userManager)
    : IMachineInventoryAdminService, IMachineWorkspaceInfoService
{
    /// <inheritdoc />
    public async Task<MachineInformationResponse> GetForSessionAsync(Guid assetId, Guid sessionId, CancellationToken ct)
    {
        // Tái sử dụng đúng logic xác thực phiên/tài khoản/khóa máy như không gian tệp mà không tải thừa ProfileFiles/Quota.
        await sessionValidator.ValidateAsync(assetId, sessionId, ct);
        var info = await GetAsync(assetId, ct);
        return MachineSoftwareCatalog.RedactForEmployee(info);
    }

    /// <inheritdoc />
    public async Task<MachineInformationResponse> GetAsync(Guid assetId, CancellationToken ct)
    {
        var asset = await db.Assets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == assetId, ct)
            ?? throw new NotFoundException("Asset", assetId);
        var spec = await db.MachineSpecifications.AsNoTracking().SingleOrDefaultAsync(x => x.AssetId == assetId, ct);

        return new MachineInformationResponse(
            asset.Id,
            asset.AssetCode,
            asset.Name,
            "simulated",
            asset.SerialNumber,
            asset.Manufacturer,
            asset.Model,
            asset.CreatedAt.EnsureUtc(),
            (spec?.UpdatedAt ?? asset.UpdatedAt).EnsureUtc(),
            spec?.OperatingSystem,
            spec?.Processor,
            spec?.MemoryGb,
            spec?.DiskTotalGb,
            spec?.DiskFreeGb,
            spec?.DiskEncryption,
            spec?.CollectorVersion,
            spec?.PrivateIp,
            spec?.PublicIp,
            spec?.LastRestartedAt.EnsureUtc(),
            MachineSoftwareCatalog.ReadSoftware(assetId, spec),
            MachineSoftwareCatalog.ComputeRevision(spec));
    }

    /// <inheritdoc />
    public async Task<MachineInformationResponse> UpdateAsync(
        Guid assetId,
        UpdateMachineSpecificationRequest request,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var asset = await LockRequiredAssetAsync(assetId, ct);
        EnsureSimulatable(asset);

        var spec = await db.MachineSpecifications.SingleOrDefaultAsync(x => x.AssetId == assetId, ct);
        MachineSoftwareCatalog.EnsureRevisionMatches(spec, request.Revision, allowNew: true);

        ValidateSuppliedSoftwareIds(assetId, spec, request.Software);

        var normalizedSoftware = request.Software.Select(item => item with
        {
            Id = item.Id ?? Guid.NewGuid(),
            Name = item.Name.Trim(),
            LastUsedAt = item.LastUsedAt.EnsureUtc()
        }).ToList();

        if (spec is null)
        {
            spec = new MachineSpecification { AssetId = assetId };
            db.MachineSpecifications.Add(spec);
        }

        spec.OperatingSystem = request.OperatingSystem;
        spec.Processor = request.Processor;
        spec.MemoryGb = request.MemoryGb;
        spec.DiskTotalGb = request.DiskTotalGb;
        spec.DiskFreeGb = request.DiskFreeGb;
        spec.DiskEncryption = request.DiskEncryption;
        spec.CollectorVersion = request.CollectorVersion;
        spec.PrivateIp = request.PrivateIp;
        spec.PublicIp = request.PublicIp;
        spec.LastRestartedAt = request.LastRestartedAt.EnsureUtc();
        spec.SoftwareJson = MachineSoftwareCatalog.Serialize(normalizedSoftware);
        spec.UpdatedAt = clock.GetUtcNow().UtcDateTime;

        await db.SaveChangesAsync(ct);
        var response = await GetAsync(assetId, ct);
        await transaction.CommitAsync(ct);
        return response;
    }

    /// <inheritdoc />
    public async Task<MachineInformationResponse> RemoveSoftwareAsync(
        Guid assetId,
        Guid sessionId,
        Guid softwareId,
        RemoveMachineSoftwareRequest request,
        CancellationToken ct)
    {
        // Kiểm tra phiên làm việc còn hiệu lực trước khi xác thực mật khẩu Admin (giảm bề mặt brute-force).
        await sessionValidator.ValidateAsync(assetId, sessionId, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockRequiredAssetAsync(assetId, ct);
        await sessionValidator.ValidateAsync(assetId, sessionId, ct);
        await ValidateAdministratorApprovalAsync(request.AdminUsername, request.AdminPassword, ct);

        var spec = await db.MachineSpecifications.SingleOrDefaultAsync(x => x.AssetId == assetId, ct);
        MachineSoftwareCatalog.EnsureRevisionMatches(spec, request.Revision);

        var software = MachineSoftwareCatalog.ReadSoftware(assetId, spec);
        if (software.RemoveAll(item => item.Id == softwareId) != 1)
        {
            throw new NotFoundException("Software", softwareId);
        }

        spec!.SoftwareJson = MachineSoftwareCatalog.Serialize(software);
        spec.UpdatedAt = clock.GetUtcNow().UtcDateTime;

        await db.SaveChangesAsync(ct);
        var response = MachineSoftwareCatalog.RedactForEmployee(await GetAsync(assetId, ct));
        await transaction.CommitAsync(ct);
        return response;
    }

    /// <inheritdoc />
    public async Task<BulkMachineSoftwareResponse> AddSoftwareBulkAsync(
        BulkMachineSoftwareRequest request,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Khóa các tài sản theo thứ tự Id tăng dần để tránh deadlock giữa các yêu cầu hàng loạt đồng thời.
        var assets = new List<Asset>();
        foreach (var assetId in request.AssetIds.Order())
        {
            assets.Add(await LockRequiredAssetAsync(assetId, ct));
        }

        foreach (var asset in assets)
        {
            EnsureSimulatable(asset);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var results = new List<BulkMachineSoftwareResult>();

        foreach (var asset in assets)
        {
            var spec = await db.MachineSpecifications.SingleOrDefaultAsync(x => x.AssetId == asset.Id, ct);
            var software = MachineSoftwareCatalog.ReadSoftware(asset.Id, spec);
            var added = 0;
            var skipped = 0;

            foreach (var input in request.Software)
            {
                var name = input.Name.Trim();
                var exists = software.Any(item =>
                    item.Kind == input.Kind
                    && string.Equals(item.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));

                if (exists)
                {
                    skipped++;
                    continue;
                }

                software.Add(input with
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    LastUsedAt = input.LastUsedAt.EnsureUtc()
                });
                added++;
            }

            if (software.Count > MachineSoftwareCatalog.MaxItemsPerMachine)
            {
                throw new BusinessRuleException(
                    $"Máy {asset.Name} vượt giới hạn {MachineSoftwareCatalog.MaxItemsPerMachine} phần mềm. Chưa có máy nào được cập nhật.");
            }

            if (added > 0)
            {
                if (spec is null)
                {
                    spec = new MachineSpecification { AssetId = asset.Id };
                    db.MachineSpecifications.Add(spec);
                }

                spec.SoftwareJson = MachineSoftwareCatalog.Serialize(software);
                spec.UpdatedAt = now;
            }

            results.Add(new BulkMachineSoftwareResult(asset.Id, asset.Name, added, skipped));
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new BulkMachineSoftwareResponse(
            results,
            results.Sum(item => item.Added),
            results.Sum(item => item.Skipped));
    }

    private static void ValidateSuppliedSoftwareIds(
        Guid assetId,
        MachineSpecification? spec,
        IReadOnlyCollection<MachineSoftwareDto> incoming)
    {
        var existingIds = MachineSoftwareCatalog.ReadSoftware(assetId, spec)
            .Select(item => item.Id!.Value)
            .ToHashSet();

        var suppliedIds = incoming
            .Where(item => item.Id.HasValue)
            .Select(item => item.Id!.Value)
            .ToArray();

        if (suppliedIds.Any(id => id == Guid.Empty || !existingIds.Contains(id))
            || suppliedIds.Distinct().Count() != suppliedIds.Length)
        {
            throw new BusinessRuleException("Mã phần mềm không hợp lệ hoặc bị trùng. Vui lòng tải lại cấu hình.");
        }
    }

    private static void EnsureSimulatable(Asset asset)
    {
        if (!asset.IsSimulatable)
        {
            throw new BusinessRuleException("Chỉ hỗ trợ cấu hình mô phỏng và phần mềm cho máy tính bàn, laptop hoặc máy chủ.");
        }
    }

    private async Task<Asset> LockRequiredAssetAsync(Guid assetId, CancellationToken ct) =>
        await db.LockAssetNoTrackingAsync(assetId, ct) ?? throw new NotFoundException("Asset", assetId);

    private async Task ValidateAdministratorApprovalAsync(string username, string password, CancellationToken ct)
    {
        var login = AuthConstants.NormalizeUsername(username);
        var identity = await userManager.FindByNameAsync(login);
        if (identity is null)
        {
            throw InvalidApproval();
        }

        var administrator = await db.LockUserByIdentityIdAsync(identity.Id, ct);
        if (administrator is null || administrator.Status != UserStatus.Active || administrator.Role != UserRole.Admin)
        {
            throw InvalidApproval();
        }

        await db.Entry(identity).ReloadAsync(ct);
        if (await userManager.IsLockedOutAsync(identity) || !await userManager.CheckPasswordAsync(identity, password))
        {
            throw InvalidApproval();
        }
    }

    private static UnauthorizedException InvalidApproval() =>
        new("Không thể xác nhận tài khoản quản trị. Vui lòng kiểm tra thông tin và thử lại.");
}
