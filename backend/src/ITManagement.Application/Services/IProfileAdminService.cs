using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Application.Services;

/// <summary>
/// Dịch vụ quản trị danh sách hồ sơ và hạn mức số lượng tệp dùng chung theo tài khoản (ISP).
/// </summary>
public interface IProfileAdminService
{
    /// <summary>Liệt kê toàn bộ hồ sơ cục bộ trên các máy kèm số tệp đã dùng và hạn mức chung.</summary>
    Task<IReadOnlyList<ProfileSummaryResponse>> ListProfilesAsync(CancellationToken ct);

    /// <summary>Cập nhật hạn mức số lượng tệp chung cho tài khoản sở hữu hồ sơ <paramref name="profileId"/>.</summary>
    Task SetProfileQuotaAsync(Guid profileId, int maxFiles, CancellationToken ct);
}
