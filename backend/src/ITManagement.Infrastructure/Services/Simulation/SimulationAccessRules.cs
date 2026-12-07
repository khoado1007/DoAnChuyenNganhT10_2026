using System.Security.Cryptography;
using System.Text.Json;
using ITManagement.Application.Contracts.Simulation;
using ITManagement.Domain.Enums;
using ITManagement.Domain.Exceptions;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Các quy tắc kiểm tra quyền dùng chung, hàm băm idempotency và ánh xạ mã lỗi cho phân hệ mô phỏng máy.
/// </summary>
internal static class SimulationAccessRules
{
    /// <summary>Kiểm tra vai trò được phép mở phiên làm việc trên máy mô phỏng.</summary>
    public static bool CanUseMachine(UserRole? role) =>
        role is UserRole.Employee or UserRole.Admin or UserRole.Technician;

    /// <summary>Tạo ngoại lệ từ chối quyền truy cập máy hoặc phiên (<c>403 DEVICE_ACCESS_DENIED</c>).</summary>
    public static SimulationException Forbidden(string message = "Bạn không có quyền hoặc phiên sử dụng máy này.") =>
        new(403, "DEVICE_ACCESS_DENIED", message);

    /// <summary>Tạo ngoại lệ báo máy đang khóa bảo mật đối với nhân viên (<c>423 DEVICE_LOCKED</c>).</summary>
    public static SimulationException DeviceLocked(
        string message = "Máy đang bị khóa bởi Quản trị viên. Chỉ tài khoản quản trị mới được sử dụng.") =>
        new(423, "DEVICE_LOCKED", message);

    /// <summary>Tính mã băm SHA-256 (hex in hoa) của payload thao tác tệp để bảo vệ idempotency.</summary>
    public static string ComputeRequestHash(FileActionRequest request) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));

    /// <summary>So sánh hai chuỗi băm hex theo thời gian hằng số (chống timing attack).</summary>
    public static bool FixedTimeHashEquals(string? storedHex, string computedHex)
    {
        if (string.IsNullOrEmpty(storedHex) || storedHex.Length != computedHex.Length)
        {
            return false;
        }

        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(storedHex),
                Convert.FromHexString(computedHex));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Ánh xạ mã lỗi Agent trả về sang ngoại lệ <see cref="SimulationException"/> tương ứng.</summary>
    public static SimulationException MapAgentFileError(string? errorCode) => errorCode switch
    {
        "FILE_OPERATION_UNKNOWN" => new(504, errorCode, "Kết quả trên Agent chưa rõ; Quota Reservation vẫn được giữ để đối soát."),
        "FILE_COUNT_QUOTA_EXCEEDED" => new(409, errorCode, "Quota file đã đạt giới hạn; không có file mới được tạo."),
        "INVALID_RELATIVE_PATH" => new(422, errorCode, "Đường dẫn hoặc tên file không hợp lệ."),
        _ => new(400, errorCode ?? "FILE_OPERATION_FAILED", "Thao tác trên Agent thất bại.")
    };
}
