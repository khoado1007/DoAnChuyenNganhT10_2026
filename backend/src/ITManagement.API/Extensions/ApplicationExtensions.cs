using ITManagement.Infrastructure.Persistence;
using Npgsql;

namespace ITManagement.API.Extensions;

/// <summary>
/// Các phương thức mở rộng cho pipeline khởi động <see cref="WebApplication"/> (tách khỏi <c>Program.cs</c> theo SRP).
/// </summary>
public static class ApplicationExtensions
{
    private static readonly HashSet<string> LocalDatabaseHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost",
        "127.0.0.1",
        "postgres"
    };

    /// <summary>
    /// Cảnh báo rõ khi chạy môi trường Development nhưng chuỗi kết nối đang trỏ tới PostgreSQL từ xa (ví dụ Neon trong <c>.env.local</c>).
    /// </summary>
    public static WebApplication WarnIfRemoteDatabaseInDevelopment(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            return app;
        }

        try
        {
            var resolvedConn = PostgresConnectionString.Resolve(app.Configuration);
            var connInfo = new NpgsqlConnectionStringBuilder(resolvedConn);
            var host = connInfo.Host ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(host) && !LocalDatabaseHosts.Contains(host))
            {
                var logger = app.Services.GetRequiredService<ILogger<Program>>();
                logger.LogWarning(
                    "CẢNH BÁO MÔI TRƯỜNG DEV: Ứng dụng đang kết nối tới PostgreSQL từ xa ({Host}/{Database}) qua biến môi trường hoặc .env.local.",
                    host,
                    connInfo.Database);
            }
        }
        catch
        {
            // Bỏ qua cảnh báo nếu chuỗi kết nối chưa phải định dạng Npgsql chuẩn.
        }

        return app;
    }

    /// <summary>
    /// Đăng ký endpoint <c>/health</c> có kiểm tra kết nối thật tới PostgreSQL (trả 200 OK hoặc 503 Service Unavailable).
    /// </summary>
    public static WebApplication MapHealthEndpoint(this WebApplication app)
    {
        app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
        {
            try
            {
                var canConnect = await db.Database.CanConnectAsync(ct);
                return canConnect
                    ? Results.Ok(new { status = "ok", database = "connected" })
                    : Results.Json(
                        new { status = "degraded", database = "unreachable" },
                        statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch
            {
                return Results.Json(
                    new { status = "degraded", database = "unreachable" },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        }).AllowAnonymous();

        return app;
    }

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
