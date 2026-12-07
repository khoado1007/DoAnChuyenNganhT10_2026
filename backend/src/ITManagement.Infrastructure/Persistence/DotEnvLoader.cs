namespace ITManagement.Infrastructure.Persistence;

/// <summary>
/// Tiện ích nạp biến môi trường từ các tệp <c>.env</c> và <c>.env.local</c> tìm ngược lên thư mục gốc repository.
/// Tách riêng khỏi <see cref="PostgresConnectionString"/> để đảm bảo Single Responsibility (SRP).
/// </summary>
public static class DotEnvLoader
{
    private static readonly string[] EnvFileNames = [".env", ".env.local"];

    /// <summary>
    /// Nạp các biến môi trường chưa tồn tại trong tiến trình từ <c>.env</c> (mặc định) và <c>.env.local</c> (ghi đè cục bộ).
    /// Biến môi trường đã đặt sẵn ở cấp hệ điều hành luôn được ưu tiên giữ nguyên.
    /// </summary>
    public static void LoadFromAncestors(string? startDirectory = null)
    {
        var root = FindRootDirectory(startDirectory ?? Directory.GetCurrentDirectory());
        if (root is null)
        {
            return;
        }

        var processVars = new HashSet<string>(
            Environment.GetEnvironmentVariables().Keys.Cast<string>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var fileName in EnvFileNames)
        {
            var path = Path.Combine(root.FullName, fileName);
            if (!File.Exists(path))
            {
                continue;
            }

            LoadFile(path, processVars);
        }
    }

    private static DirectoryInfo? FindRootDirectory(string startPath)
    {
        var dir = new DirectoryInfo(startPath);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, ".env.local"))
                || File.Exists(Path.Combine(dir.FullName, ".env")))
            {
                return dir;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private static void LoadFile(string path, HashSet<string> processVars)
    {
        foreach (var rawLine in File.ReadAllLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var key = line[..separatorIndex].Trim();
            if (processVars.Contains(key))
            {
                continue;
            }

            var value = Unquote(line[(separatorIndex + 1)..].Trim());
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 &&
            ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }

        return value;
    }
}
