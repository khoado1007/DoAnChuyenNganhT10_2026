using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ITManagement.Infrastructure.Persistence;

// Migration tooling must not start the web host or run database seeding.
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    /// <summary>Tạo DbContext phục vụ công cụ thiết kế và migration.</summary>
    public AppDbContext CreateDbContext(string[] args)
    {
        PostgresConnectionString.LoadDotEnvFromAncestors();
        // Migration ưu tiên direct connection (DATABASE_URL_UNPOOLED) theo khuyến nghị Neon.
        var raw = Environment.GetEnvironmentVariable("DATABASE_URL_UNPOOLED")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? "Host=127.0.0.1;Port=5432;Database=itmanagement;Username=postgres;Password=postgres";
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(PostgresConnectionString.Normalize(raw)).Options);
    }
}
