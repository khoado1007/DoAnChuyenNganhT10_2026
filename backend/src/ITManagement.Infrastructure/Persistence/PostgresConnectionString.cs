using Microsoft.Extensions.Configuration;
using Npgsql;

namespace ITManagement.Infrastructure.Persistence;

/// <summary>
/// Chuẩn hóa chuỗi kết nối PostgreSQL từ định dạng ADO.NET hoặc URI chuẩn Cloud (Neon/Render: <c>postgresql://...</c>).
/// </summary>
public static class PostgresConnectionString
{
    /// <summary>
    /// Chuyển tiếp sang <see cref="DotEnvLoader.LoadFromAncestors"/> để tương thích với các điểm gọi hiện có.
    /// </summary>
    public static void LoadDotEnvFromAncestors(string? startDirectory = null) =>
        DotEnvLoader.LoadFromAncestors(startDirectory);

    /// <summary>
    /// Chọn chuỗi kết nối PostgreSQL phù hợp theo ngữ cảnh runtime (pooled) hoặc migration (direct/unpooled).
    /// </summary>
    public static string Resolve(IConfiguration configuration, bool preferDirect = false)
    {
        // Theo khuyến nghị Neon: runtime dùng DATABASE_URL (pooled), migration dùng DATABASE_URL_UNPOOLED (direct).
        var defaultConn = configuration.GetConnectionString("DefaultConnection");
        var directUrl = configuration["DATABASE_URL_UNPOOLED"];
        var pooledUrl = configuration["DATABASE_URL"];

        var cloudUrl = preferDirect && !string.IsNullOrWhiteSpace(directUrl)
            ? directUrl
            : (!string.IsNullOrWhiteSpace(pooledUrl) ? pooledUrl : directUrl);

        var useCloudUrl = !string.IsNullOrWhiteSpace(cloudUrl) && IsEmptyOrLocalhost(defaultConn);
        var raw = useCloudUrl ? cloudUrl : defaultConn;

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                "Chưa cấu hình chuỗi kết nối PostgreSQL (ConnectionStrings:DefaultConnection hoặc DATABASE_URL).");
        }

        return Normalize(raw);
    }

    /// <summary>
    /// Chuyển URI <c>postgres://</c> / <c>postgresql://</c> sang chuỗi kết nối ADO.NET chuẩn của Npgsql.
    /// Nếu đầu vào đã ở dạng <c>Host=...;</c> thì giữ nguyên.
    /// </summary>
    public static string Normalize(string connectionString)
    {
        var trimmed = connectionString.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        var uri = new Uri(trimmed);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'))
        };

        ApplyCredentials(builder, uri.UserInfo);
        var sslExplicit = ApplyQueryOptions(builder, uri.Query);

        // Bật SSL Require mặc định cho các host bên ngoài (Cloud/Neon) trừ localhost và service Docker "postgres".
        if (!sslExplicit && !uri.IsLoopback && !string.Equals(uri.Host, "postgres", StringComparison.OrdinalIgnoreCase))
        {
            builder.SslMode = SslMode.Require;
        }

        return builder.ConnectionString;
    }

    private static bool IsEmptyOrLocalhost(string? connectionString) =>
        string.IsNullOrWhiteSpace(connectionString)
        || connectionString.Contains("Host=localhost", StringComparison.OrdinalIgnoreCase)
        || connectionString.Contains("Host=127.0.0.1", StringComparison.OrdinalIgnoreCase);

    private static void ApplyCredentials(NpgsqlConnectionStringBuilder builder, string userInfo)
    {
        if (string.IsNullOrEmpty(userInfo))
        {
            return;
        }

        var separatorIndex = userInfo.IndexOf(':');
        if (separatorIndex >= 0)
        {
            builder.Username = Uri.UnescapeDataString(userInfo[..separatorIndex]);
            builder.Password = Uri.UnescapeDataString(userInfo[(separatorIndex + 1)..]);
        }
        else
        {
            builder.Username = Uri.UnescapeDataString(userInfo);
        }
    }

    private static bool ApplyQueryOptions(NpgsqlConnectionStringBuilder builder, string query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return false;
        }

        var sslExplicit = false;
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            var key = Uri.UnescapeDataString(kv[0]).Trim().ToLowerInvariant();
            var value = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]).Trim() : string.Empty;

            if (key == "sslmode" && !string.IsNullOrEmpty(value))
            {
                sslExplicit = true;
                builder.SslMode = value.ToLowerInvariant() switch
                {
                    "disable" => SslMode.Disable,
                    "allow" => SslMode.Allow,
                    "prefer" => SslMode.Prefer,
                    "require" => SslMode.Require,
                    "verify-ca" => SslMode.VerifyCA,
                    "verify-full" => SslMode.VerifyFull,
                    _ => SslMode.Require
                };
            }
        }

        return sslExplicit;
    }
}
