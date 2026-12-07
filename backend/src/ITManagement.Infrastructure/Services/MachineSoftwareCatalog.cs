using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ITManagement.Application.Contracts.Assets;
using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Exceptions;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Tiện ích tuần tự hóa danh sách phần mềm mô phỏng, tính mã phiên bản lạc quan (SHA-256 revision)
/// và ẩn trường đường dẫn cài đặt nhạy cảm cho giao diện Employee (SRP).
/// </summary>
internal static class MachineSoftwareCatalog
{
    /// <summary>Số lượng App/Service tối đa được phép khai báo trên một máy.</summary>
    public const int MaxItemsPerMachine = 200;

    /// <summary>Ẩn <c>FilePath</c> cài đặt trước khi trả cấu hình máy cho phiên Employee.</summary>
    public static MachineInformationResponse RedactForEmployee(MachineInformationResponse response) =>
        response with
        {
            Software = response.Software.Select(item => item with { FilePath = null }).ToList()
        };

    /// <summary>Tính chuỗi băm SHA-256 đại diện cho phiên bản cấu hình hiện tại (hoặc <c>"0"</c> nếu chưa khai báo).</summary>
    public static string ComputeRevision(MachineSpecification? spec) =>
        spec is null
            ? "0"
            : Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(spec)));

    /// <summary>Kiểm tra optimistic concurrency revision trước khi ghi đè cấu hình hoặc gỡ phần mềm.</summary>
    public static void EnsureRevisionMatches(MachineSpecification? spec, string? expectedRevision, bool allowNew = false)
    {
        if (allowNew && spec is null && expectedRevision is null)
        {
            return;
        }

        if (!string.Equals(expectedRevision, ComputeRevision(spec), StringComparison.Ordinal))
        {
            throw new SimulationException(
                409,
                "SPECIFICATION_CHANGED",
                "Cấu hình máy đã thay đổi. Vui lòng tải lại trước khi thực hiện.");
        }
    }

    /// <summary>
    /// Đọc danh sách phần mềm từ <c>SoftwareJson</c> mà KHÔNG ghi ngược xuống DB khi GET.
    /// Các dòng dữ liệu cũ chưa có <c>Id</c> được suy dẫn GUID tất định theo <c>(assetId, index)</c>.
    /// </summary>
    public static List<MachineSoftwareDto> ReadSoftware(Guid assetId, MachineSpecification? spec)
    {
        if (spec is null)
        {
            return [];
        }

        var values = JsonSerializer.Deserialize<MachineSoftwareDto[]>(spec.SoftwareJson) ?? [];
        return values.Select((item, index) => item with
        {
            Id = item.Id is Guid id && id != Guid.Empty
                ? id
                : DeriveLegacyId(assetId, index),
            LastUsedAt = item.LastUsedAt.EnsureUtc()
        }).ToList();
    }

    /// <summary>Tuần tự hóa danh sách phần mềm sang JSON để lưu vào <c>MachineSpecification.SoftwareJson</c>.</summary>
    public static string Serialize(IReadOnlyCollection<MachineSoftwareDto> software) =>
        JsonSerializer.Serialize(software);

    private static Guid DeriveLegacyId(Guid assetId, int index)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{assetId:N}:legacy-software:{index}"));
        return new Guid(hash[..16]);
    }
}
