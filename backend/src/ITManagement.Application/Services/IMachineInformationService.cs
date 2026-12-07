using ITManagement.Application.Contracts.Assets;

namespace ITManagement.Application.Services;

/// <summary>Quản trị cấu hình phần cứng và danh sách phần mềm mô phỏng dành cho Admin (ISP).</summary>
public interface IMachineInventoryAdminService
{
    /// <summary>Lấy đầy đủ thông tin cấu hình và phần mềm (gồm cả đường dẫn cài đặt) của một máy.</summary>
    Task<MachineInformationResponse> GetAsync(Guid assetId, CancellationToken ct);

    /// <summary>Cập nhật cấu hình phần cứng và danh sách App/Service (kiểm soát xung đột đồng thời bằng revision).</summary>
    Task<MachineInformationResponse> UpdateAsync(Guid assetId, UpdateMachineSpecificationRequest request, CancellationToken ct);

    /// <summary>Khai báo hàng loạt cùng một danh sách phần mềm cho tối đa 50 máy (bỏ qua mục đã trùng).</summary>
    Task<BulkMachineSoftwareResponse> AddSoftwareBulkAsync(BulkMachineSoftwareRequest request, CancellationToken ct);
}

/// <summary>Truy vấn cấu hình máy và gửi yêu cầu gỡ phần mềm trong phiên làm việc của người dùng (ISP).</summary>
public interface IMachineWorkspaceInfoService
{
    /// <summary>Lấy thông tin cấu hình máy cho phiên hiện tại (ẩn đường dẫn cài đặt nhạy cảm với Employee).</summary>
    Task<MachineInformationResponse> GetForSessionAsync(Guid assetId, Guid sessionId, CancellationToken ct);

    /// <summary>Xóa một phần mềm khai báo khỏi máy sau khi Admin xác nhận tài khoản trực tiếp tại máy.</summary>
    Task<MachineInformationResponse> RemoveSoftwareAsync(Guid assetId, Guid sessionId, Guid softwareId, RemoveMachineSoftwareRequest request, CancellationToken ct);
}
