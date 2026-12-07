namespace ITManagement.Application.Common.Interfaces;

/// <summary>
/// Xác thực trạng thái tài khoản, vai trò, chu kỳ quá hạn mật khẩu và <c>SecurityVersion</c> của JWT trên mỗi request.
/// Giúp tầng API không phụ thuộc trực tiếp vào <c>AppDbContext</c> (tuân thủ DIP).
/// </summary>
public interface ITokenSessionValidator
{
    /// <summary>
    /// Kiểm tra khóa quá hạn mật khẩu rồi xác minh tài khoản <paramref name="userId"/> vẫn đang hoạt động,
    /// khớp <paramref name="securityVersion"/> và khớp vai trò <paramref name="claimedRole"/>.
    /// </summary>
    Task<bool> IsTokenActiveAsync(
        Guid userId,
        int securityVersion,
        string? claimedRole,
        CancellationToken ct = default);
}
