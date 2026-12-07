using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Application.Services;

/// <summary>
/// Dịch vụ đối soát lại danh sách tệp thực tế giữa máy chủ và Agent máy trạm (ISP).
/// </summary>
public interface IProfileReconciliationService
{
    /// <summary>Kích hoạt lệnh đối soát hồ sơ với Agent và đồng bộ lại metadata/quota.</summary>
    Task ReconcileAsync(Guid profileId, CancellationToken ct);

    /// <summary>Lấy lịch sử các lần đối soát của hồ sơ.</summary>
    Task<IReadOnlyList<ProfileReconciliationEvent>> ReconciliationHistoryAsync(Guid profileId, CancellationToken ct);
}
