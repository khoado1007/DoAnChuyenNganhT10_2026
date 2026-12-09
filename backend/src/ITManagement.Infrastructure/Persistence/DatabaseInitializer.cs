using ITManagement.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ITManagement.Infrastructure.Persistence;

/// <summary>
/// Đóng gói quy trình chạy migration và seed dữ liệu khởi tạo ở tầng Infrastructure
/// để tầng API không phải tự khởi tạo <c>new AppDbContext(...)</c> (DIP).
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>
    /// Áp dụng các PostgreSQL migration đang chờ (ưu tiên kết nối direct/unpooled cho DDL trên Neon)
    /// và seed vai trò + tài khoản Admin gốc nếu chưa tồn tại.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider rootServices)
    {
        using var scope = rootServices.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AppDbContext>();
        var configuration = services.GetRequiredService<IConfiguration>();

        if (db.Database.IsRelational())
        {
            await MigrateRelationalAsync(db, configuration);
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        await DatabaseSeeder.SeedAsync(services);
    }

    private static async Task MigrateRelationalAsync(AppDbContext db, IConfiguration configuration)
    {
        var currentConn = db.Database.GetConnectionString();
        var directUrl = configuration["DATABASE_URL_UNPOOLED"];
        var pooledUrl = configuration["DATABASE_URL"];

        // Chỉ chuyển sang kết nối direct/unpooled khi AppDbContext hiện tại thực sự đang dùng chuỗi pooled DATABASE_URL
        // (tránh migrate nhầm sang Neon khi test hoặc chạy cục bộ đã cấu hình rõ database riêng tại 127.0.0.1).
        if (!string.IsNullOrWhiteSpace(directUrl)
            && !string.IsNullOrWhiteSpace(pooledUrl)
            && string.Equals(
                NormalizeOrEmpty(currentConn),
                NormalizeOrEmpty(pooledUrl),
                StringComparison.Ordinal))
        {
            var directConn = PostgresConnectionString.Normalize(directUrl);
            if (!string.Equals(directConn, currentConn, StringComparison.Ordinal))
            {
                var directOptions = new DbContextOptionsBuilder<AppDbContext>()
                    .UseNpgsql(directConn, b => b.MigrationsAssembly("ITManagement.Infrastructure"))
                    .Options;

                await using var migrationDb = new AppDbContext(directOptions);
                await migrationDb.Database.MigrateAsync();
                return;
            }
        }

        await db.Database.MigrateAsync();
    }

    private static string NormalizeOrEmpty(string? connectionString) =>
        string.IsNullOrWhiteSpace(connectionString)
            ? string.Empty
            : PostgresConnectionString.Normalize(connectionString);
}
