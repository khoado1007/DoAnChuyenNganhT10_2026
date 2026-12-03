using Microsoft.Extensions.Configuration;
using Npgsql;

namespace ITManagement.Infrastructure.Persistence;

/// <summary>
/// Chuẩn hóa chuỗi kết nối PostgreSQL từ định dạng ADO.NET hoặc URI chuẩn Cloud (Neon/Render: postgresql://...).
/// </summary>
public static class PostgresConnectionString
{
    /// <summary>
    /// Nạp biến môi trường từ .env và .env.local (tìm ngược lên thư mục gốc repo) nếu biến chưa tồn tại trong tiến trình.
    /// </summary>
    public static void LoadDotEnvFromAncestors(string? startDirectory = null)
    {
        var dir = new DirectoryInfo(startDirectory ?? Directory.GetCurrentDirectory());
        DirectoryInfo? root = null;
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, ".env.local"))
                || File.Exists(Path.Combine(dir.FullName, ".env")))
            {
                root = dir;
                break;
            }
            dir = dir.Parent;
        }
        if (root is null) return;

        // .env.local ưu tiên ghi đè giá trị mặc định trong .env, nhưng không ghi đè biến môi trường OS đã đặt sẵn.
        var processVars = new HashSet<string>(
            Environment.GetEnvironmentVariables().Keys.Cast<string>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var fileName in new[] { ".env", ".env.local" })
        {
            var path = Path.Combine(root.FullName, fileName);
            if (!File.Exists(path)) continue;
            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line[..eq].Trim();
                if (processVars.Contains(key)) continue;
                var val = line[(eq + 1)..].Trim();
                if (val.Length >= 2 && ((val[0] == '"' && val[^1] == '"') || (val[0] == '\'' && val[^1] == '\'')))
                    val = val[1..^1];
                Environment.SetEnvironmentVariable(key, val);
            }
        }
    }

    public static string Resolve(IConfiguration configuration, bool preferDirect = false)
    {
        // Theo khuyến nghị Neon: runtime dùng DATABASE_URL (pooled), migration dùng DATABASE_URL_UNPOOLED (direct).
        var defaultConn = configuration.GetConnectionString("DefaultConnection");
        var directUrl = configuration["DATABASE_URL_UNPOOLED"];
        var pooledUrl = configuration["DATABASE_URL"];
        var neonUrl = preferDirect && !string.IsNullOrWhiteSpace(directUrl)
            ? directUrl
            : (!string.IsNullOrWhiteSpace(pooledUrl) ? pooledUrl : directUrl);

        var raw = !string.IsNullOrWhiteSpace(neonUrl)
            && (string.IsNullOrWhiteSpace(defaultConn)
                || defaultConn.Contains("Host=localhost", StringComparison.OrdinalIgnoreCase)
                || defaultConn.Contains("Host=127.0.0.1", StringComparison.OrdinalIgnoreCase))
            ? neonUrl
            : defaultConn;

        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("Chưa cấu hình chuỗi kết nối PostgreSQL (ConnectionStrings:DefaultConnection hoặc DATABASE_URL).");

        return Normalize(raw);
    }

    public static string Normalize(string connectionString)
    {
        var trimmed = connectionString.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var uri = new Uri(trimmed);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var sep = uri.UserInfo.IndexOf(':');
            if (sep >= 0)
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo[..sep]);
                builder.Password = Uri.UnescapeDataString(uri.UserInfo[(sep + 1)..]);
            }
            else
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo);
            }
        }

        var sslExplicit = false;
        if (!string.IsNullOrEmpty(uri.Query))
        {
            foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                var key = Uri.UnescapeDataString(kv[0]).Trim().ToLowerInvariant();
                var value = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]).Trim() : "";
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
                        _ => SslMode.Require,
                    };
                }
            }
        }

        if (!sslExplicit && !uri.IsLoopback && !string.Equals(uri.Host, "postgres", StringComparison.OrdinalIgnoreCase))
            builder.SslMode = SslMode.Require;

        return builder.ConnectionString;
    }
}
