namespace ITManagement.Domain.Enums;

/// <summary>Vai trò phân quyền trong hệ thống.</summary>
public enum UserRole
{
    Admin = 1,
    Technician = 2,
    Employee = 3
}

/// <summary>Trạng thái hoạt động của tài khoản người dùng.</summary>
public enum UserStatus
{
    Active = 1,
    Locked = 2,
    Inactive = 3
}

/// <summary>Trạng thái vòng đời thiết bị CNTT.</summary>
public enum AssetStatus
{
    /// <summary>Sẵn sàng cấp phát và sử dụng.</summary>
    Available = 1,

    /// <summary>Đang được bàn giao cho nhân viên.</summary>
    Assigned = 2,

    /// <summary>Đang bảo trì, không cho đăng nhập mô phỏng.</summary>
    UnderMaintenance = 3,

    /// <summary>Đã thanh lý / ngừng sử dụng.</summary>
    Retired = 4,

    /// <summary>Bị vô hiệu hóa.</summary>
    Disabled = 5
}

/// <summary>Phân loại thiết bị CNTT.</summary>
public enum AssetType
{
    Desktop = 1,
    Laptop = 2,
    Server = 3,
    Printer = 4,
    NetworkDevice = 5,
    Other = 6
}

/// <summary>Trạng thái bản ghi bàn giao thiết bị.</summary>
public enum AssignmentStatus
{
    /// <summary>Đang sử dụng.</summary>
    Active = 1,

    /// <summary>Nhân viên đã trả lại máy.</summary>
    Returned = 2,

    /// <summary>Admin đã thu hồi máy.</summary>
    Revoked = 3
}

/// <summary>
/// Trạng thái phiếu yêu cầu hỗ trợ (ITSM Ticket).
/// Quy trình vận hành hiện hành đi qua: Open → InProgress → Resolved → Closed.
/// </summary>
public enum TicketStatus
{
    Open = 1,
    Assigned = 2,
    InProgress = 3,
    Resolved = 4,
    Closed = 5,
    Cancelled = 6
}

/// <summary>Mức độ ưu tiên của phiếu hỗ trợ.</summary>
public enum TicketPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

/// <summary>Danh mục phân loại sự cố của phiếu hỗ trợ.</summary>
public enum TicketCategory
{
    Hardware = 1,
    Software = 2,
    Network = 3,
    Account = 4,
    Storage = 5,
    Other = 6
}

/// <summary>
/// Máy trạng thái khóa bảo mật và mã hóa dữ liệu hai chiều của máy mô phỏng.
/// </summary>
public enum MachineLockState
{
    Unlocked = 0,
    Locking = 1,
    Locked = 2,
    Unlocking = 3
}
