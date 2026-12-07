using ITManagement.Infrastructure.Persistence;

namespace ITManagement.API.Extensions;

/// <summary>
/// Các phương thức mở rộng cho pipeline khởi động <see cref="WebApplication"/>.
/// </summary>
public static class ApplicationExtensions
{
    /// <summary>
    /// Ủy quyền cho <see cref="DatabaseInitializer"/> chạy PostgreSQL migration và seed dữ liệu khởi tạo.
    /// Chỉ được gọi khi <c>Database:InitializeOnStartup = true</c>.
    /// </summary>
    public static async Task SeedDatabaseAsync(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        try
        {
            logger.LogInformation("Đang khởi tạo (migrate & seed) cơ sở dữ liệu PostgreSQL...");
            await DatabaseInitializer.InitializeAsync(app.Services);
            logger.LogInformation("Cơ sở dữ liệu sẵn sàng.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi khởi tạo cơ sở dữ liệu.");
            throw;
        }
    }
}
