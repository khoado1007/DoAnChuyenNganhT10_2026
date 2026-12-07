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
        var hasUnpooledOverride = !string.IsNullOrWhiteSpace(configuration["DATABASE_URL_UNPOOLED"]);

        if (hasUnpooledOverride)
        {
            var directConn = PostgresConnectionString.Resolve(configuration, preferDirect: true);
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
}
