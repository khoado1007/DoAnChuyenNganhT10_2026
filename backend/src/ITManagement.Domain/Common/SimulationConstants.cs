namespace ITManagement.Domain.Common;

/// <summary>
/// Hằng số chuẩn hóa dùng chung cho phân hệ xác thực và mô phỏng hồ sơ máy.
/// Giữ nguyên giá trị chuỗi gốc để tương thích 100% với dữ liệu PostgreSQL hiện hành.
/// </summary>
public static class AuthConstants
{
    /// <summary>Tiền tố tên miền nội bộ khi người dùng đăng nhập dạng <c>COMPANY\username</c>.</summary>
    public const string CompanyDomainPrefix = "COMPANY\\";

    /// <summary>Chuẩn hóa tên đăng nhập bằng cách bỏ khoảng trắng thừa và tiền tố miền nội bộ.</summary>
    public static string NormalizeUsername(string raw)
    {
        var trimmed = raw.Trim();
        return trimmed.StartsWith(CompanyDomainPrefix, StringComparison.OrdinalIgnoreCase)
            ? trimmed[CompanyDomainPrefix.Length..]
            : trimmed;
    }

    /// <summary>Tạo tên hiển thị đăng nhập kèm tiền tố miền nội bộ.</summary>
    public static string FormatDomainUsername(string username) => $"{CompanyDomainPrefix}{username}";
}

/// <summary>Tên các loại thao tác tệp trong hồ sơ mô phỏng.</summary>
public static class ProfileOperationKinds
{
    public const string Ensure = "ensure";
    public const string List = "list";
    public const string Create = "create";
    public const string Read = "read";
    public const string Write = "write";
    public const string Rename = "rename";
    public const string Move = "move";
    public const string Copy = "copy";
    public const string Delete = "delete";
    public const string Restore = "restore";
    public const string Reconcile = "reconcile";

    /// <summary>Tập các thao tác hợp lệ từ phía người dùng trên máy mô phỏng.</summary>
    public static readonly HashSet<string> AllClientOperations = new(StringComparer.Ordinal)
    {
        Ensure, List, Create, Read, Write, Rename, Move, Copy, Delete, Restore
    };

    /// <summary>Các thao tác làm thay đổi tệp và được hiển thị trong lịch sử chi tiết máy.</summary>
    public static readonly string[] FileChangeKinds =
    [
        Create, Write, Rename, Move, Copy, Delete, Restore
    ];

    /// <summary>Các thao tác tiêu thụ thêm 1 suất quota số lượng tệp.</summary>
    public static bool ConsumesQuota(string kind) =>
        kind is Create or Copy or Restore;
}

/// <summary>Trạng thái vòng đời của một lệnh <c>ProfileOperation</c> (khớp nguyên trạng dữ liệu PostgreSQL).</summary>
public static class ProfileOperationStates
{
    public const string Pending = "Pending";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Unknown = "Unknown";
    public const string Reconciling = "Reconciling";
    public const string Reconciled = "Reconciled";
}

/// <summary>Tên các thư mục chuẩn trong hồ sơ người dùng trên máy mô phỏng.</summary>
public static class ProfileFolders
{
    public const string Desktop = "Desktop";
    public const string Documents = "Documents";
    public const string RecycleBin = "RecycleBin";

    /// <summary>Kiểm tra thư mục làm việc hợp lệ (Desktop hoặc Documents).</summary>
    public static bool IsWorkspaceFolder(string? folder) =>
        folder is Desktop or Documents;

    /// <summary>Kiểm tra thư mục tồn tại trong hồ sơ (bao gồm Thùng rác).</summary>
    public static bool IsAnyKnownFolder(string? folder) =>
        folder is Desktop or Documents or RecycleBin;
}

/// <summary>Tên kho lưu trữ hồ sơ mô phỏng (<c>LocalProfile.StorageBackend</c>).</summary>
public static class StorageBackends
{
    public const string Server = "Server";
    public const string Agent = "Agent";
}

/// <summary>Tên sự kiện nhật ký thao tác tệp ở chế độ Server.</summary>
public static class AuditActions
{
    public const string ServerFileCreate = "ServerFileCreate";
    public const string ServerFileWrite = "ServerFileWrite";
    public const string ServerFileRename = "ServerFileRename";
    public const string ServerFileMove = "ServerFileMove";
    public const string ServerFileCopy = "ServerFileCopy";
    public const string ServerFileDelete = "ServerFileDelete";
    public const string ServerFileRestore = "ServerFileRestore";

    /// <summary>Danh sách 7 sự kiện thay đổi tệp được tra cứu tại trang Nhật ký Admin.</summary>
    public static readonly string[] ServerFileActions =
    [
        ServerFileCreate,
        ServerFileWrite,
        ServerFileRename,
        ServerFileMove,
        ServerFileCopy,
        ServerFileDelete,
        ServerFileRestore
    ];

    /// <summary>Ánh xạ từ loại thao tác tệp sang mã sự kiện nhật ký tương ứng.</summary>
    public static string? FromFileOperationKind(string kind) => kind switch
    {
        ProfileOperationKinds.Create => ServerFileCreate,
        ProfileOperationKinds.Write => ServerFileWrite,
        ProfileOperationKinds.Rename => ServerFileRename,
        ProfileOperationKinds.Move => ServerFileMove,
        ProfileOperationKinds.Copy => ServerFileCopy,
        ProfileOperationKinds.Delete => ServerFileDelete,
        ProfileOperationKinds.Restore => ServerFileRestore,
        _ => null
    };
}
