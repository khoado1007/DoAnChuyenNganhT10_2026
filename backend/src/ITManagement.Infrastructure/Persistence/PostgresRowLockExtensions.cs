using ITManagement.Domain.Entities.Agents;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Entities.Storage;
using ITManagement.Domain.Entities.Ticket;
using ITManagement.Domain.Entities.User;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ITManagement.Infrastructure.Persistence;

/// <summary>
/// Tập trung toàn bộ truy vấn khóa dòng bi quan (<c>SELECT ... FOR UPDATE</c>) và nhận diện lỗi ràng buộc PostgreSQL.
/// Tránh lặp lại SQL thô rải rác khắp các service (DRY/DIP).
/// <para>
/// <b>Quy ước thứ tự khóa chống deadlock:</b> luôn khóa theo thứ tự <c>asset → user → profile → operation</c>.
/// </para>
/// </summary>
internal static class PostgresRowLockExtensions
{
    /// <summary>Khóa dòng tài sản theo <paramref name="assetId"/> (có tracking EF Core).</summary>
    public static Task<Asset?> LockAssetAsync(this AppDbContext db, Guid assetId, CancellationToken ct) =>
        db.Assets
            .FromSqlInterpolated($"SELECT * FROM assets WHERE \"Id\" = {assetId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    /// <summary>Khóa dòng tài sản theo <paramref name="assetId"/> ở chế độ không tracking.</summary>
    public static Task<Asset?> LockAssetNoTrackingAsync(this AppDbContext db, Guid assetId, CancellationToken ct) =>
        db.Assets
            .FromSqlInterpolated($"SELECT * FROM assets WHERE \"Id\" = {assetId} FOR UPDATE")
            .AsNoTracking()
            .SingleOrDefaultAsync(ct);

    /// <summary>Khóa dòng người dùng theo <paramref name="userId"/> (trả <c>null</c> nếu không tìm thấy).</summary>
    public static Task<AppUser?> LockUserAsync(this AppDbContext db, Guid userId, CancellationToken ct) =>
        db.AppUsers
            .FromSqlInterpolated($"SELECT * FROM app_users WHERE \"Id\" = {userId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    /// <summary>Khóa dòng người dùng bắt buộc tồn tại theo <paramref name="userId"/> (phục vụ bảo vệ quota chung).</summary>
    public static Task<AppUser> LockRequiredUserAsync(this AppDbContext db, Guid userId, CancellationToken ct) =>
        db.AppUsers
            .FromSqlInterpolated($"SELECT * FROM app_users WHERE \"Id\" = {userId} FOR UPDATE")
            .SingleAsync(ct);

    /// <summary>Khóa dòng người dùng theo <paramref name="identityUserId"/> (ASP.NET Identity).</summary>
    public static Task<AppUser?> LockUserByIdentityIdAsync(this AppDbContext db, string identityUserId, CancellationToken ct) =>
        db.AppUsers
            .FromSqlInterpolated($"SELECT * FROM app_users WHERE \"IdentityUserId\" = {identityUserId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    /// <summary>Khóa dòng hồ sơ máy cục bộ theo <paramref name="profileId"/>.</summary>
    public static Task<LocalProfile?> LockProfileAsync(this AppDbContext db, Guid profileId, CancellationToken ct) =>
        db.LocalProfiles
            .FromSqlInterpolated($"SELECT * FROM local_profiles WHERE \"Id\" = {profileId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    /// <summary>Khóa dòng hồ sơ máy bắt buộc tồn tại theo <paramref name="profileId"/>.</summary>
    public static Task<LocalProfile> LockRequiredProfileAsync(this AppDbContext db, Guid profileId, CancellationToken ct) =>
        db.LocalProfiles
            .FromSqlInterpolated($"SELECT * FROM local_profiles WHERE \"Id\" = {profileId} FOR UPDATE")
            .SingleAsync(ct);

    /// <summary>Khóa dòng lệnh thao tác hồ sơ theo <paramref name="operationId"/>.</summary>
    public static Task<ProfileOperation?> LockOperationAsync(this AppDbContext db, Guid operationId, CancellationToken ct) =>
        db.ProfileOperations
            .FromSqlInterpolated($"SELECT * FROM profile_operations WHERE \"Id\" = {operationId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    /// <summary>Khóa dòng agent theo mã băm credential (đồng bộ heartbeat với disable/revoke).</summary>
    public static Task<RegisteredAgent?> LockAgentByCredentialHashAsync(this AppDbContext db, string credentialHash, CancellationToken ct) =>
        db.Agents
            .FromSqlInterpolated($"SELECT * FROM agents WHERE \"CredentialHash\" = {credentialHash} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    /// <summary>Khóa dòng hạn mức lưu trữ dung lượng theo <paramref name="userId"/> (loại bản ghi đã xóa mềm).</summary>
    public static Task<StorageQuota?> LockStorageQuotaAsync(this AppDbContext db, Guid? userId, CancellationToken ct) =>
        db.StorageQuotas
            .FromSqlInterpolated($"SELECT * FROM \"StorageQuotas\" WHERE \"UserId\" = {userId} FOR UPDATE")
            .SingleOrDefaultAsync(q => !q.IsDeleted, ct);

    /// <summary>Khóa dòng ticket theo <paramref name="ticketId"/>.</summary>
    public static Task<Ticket?> LockTicketAsync(this AppDbContext db, Guid ticketId, CancellationToken ct) =>
        db.Tickets
            .FromSqlInterpolated($"SELECT * FROM tickets WHERE \"Id\" = {ticketId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    /// <summary>Kiểm tra ngoại lệ EF Core có phải lỗi vi phạm ràng buộc duy nhất PostgreSQL (<c>23505</c>) hay không.</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
