using ITManagement.Infrastructure.Persistence;
using ITManagement.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.API.Extensions;

public static class ApplicationExtensions
{
    /// <summary>
    /// Tự động migrate DB và seed dữ liệu khởi tạo khi ứng dụng khởi động.
    /// </summary>
    public static async Task SeedDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

        try
        {
            logger.LogInformation("Đang migrate database...");
            var directConn = PostgresConnectionString.Resolve(app.Configuration, preferDirect: true);
            if (!string.Equals(directConn, db.Database.GetConnectionString(), StringComparison.Ordinal))
            {
                await using var migrationDb = new AppDbContext(
                    new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(directConn).Options);
                await migrationDb.Database.MigrateAsync();
            }
            else
            {
                await db.Database.MigrateAsync();
            }

            logger.LogInformation("Đang seed dữ liệu khởi tạo...");
            await DatabaseSeeder.SeedAsync(scope.ServiceProvider);

            logger.LogInformation("Database sẵn sàng.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi khởi tạo database.");
            throw;
        }
    }
}
