using Microsoft.Extensions.DependencyInjection;

namespace ITManagement.Application;

public static class DependencyInjection
{
    /// <summary>Điểm đăng ký mở rộng cho tầng Application (các dịch vụ nghiệp vụ hiện được triển khai trực tiếp ở tầng Infrastructure).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services) => services;
}
