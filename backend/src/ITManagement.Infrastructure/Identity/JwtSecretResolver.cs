using Microsoft.Extensions.Configuration;

namespace ITManagement.Infrastructure.Identity;

/// <summary>
/// Nguồn đọc duy nhất cho khóa ký JWT (<c>Jwt:Secret</c>, dự phòng <c>JWT_SECRET</c>).
/// Tránh lặp lại logic fallback giữa <c>JwtService</c> và cấu hình middleware JWT ở tầng API.
/// </summary>
public static class JwtSecretResolver
{
    /// <summary>Đọc chuỗi khóa ký JWT từ cấu hình (có thể rỗng nếu chưa thiết lập).</summary>
    public static string? Resolve(IConfiguration configuration) =>
        string.IsNullOrWhiteSpace(configuration["Jwt:Secret"])
            ? configuration["JWT_SECRET"]
            : configuration["Jwt:Secret"];
}
