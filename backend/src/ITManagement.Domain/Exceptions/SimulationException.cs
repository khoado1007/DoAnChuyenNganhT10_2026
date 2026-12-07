namespace ITManagement.Domain.Exceptions;

/// <summary>
/// Ngoại lệ nghiệp vụ mang kèm mã lỗi máy đọc được (<see cref="Code"/>) và mã HTTP tương ứng (<see cref="StatusCode"/>)
/// để middleware trả về <c>errors.code</c> nhất quán cho frontend và kiểm thử tích hợp.
/// </summary>
public sealed class SimulationException(int statusCode, string code, string message) : DomainException(message)
{
    /// <summary>Mã trạng thái HTTP (ví dụ: 400, 401, 403, 409, 423...).</summary>
    public int StatusCode { get; } = statusCode;

    /// <summary>Mã lỗi định danh dạng hằng chuỗi (ví dụ: <c>DEVICE_LOCKED</c>, <c>TICKET_FORBIDDEN</c>).</summary>
    public string Code { get; } = code;
}
