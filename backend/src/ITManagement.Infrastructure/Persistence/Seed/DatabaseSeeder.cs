using ITManagement.Domain.Entities.Storage;
using ITManagement.Domain.Entities.User;
using ITManagement.Domain.Enums;
using ITManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ITManagement.Infrastructure.Persistence.Seed;

/// <summary>
/// Khởi tạo dữ liệu nền (idempotent): các vai trò hệ thống và tài khoản Admin gốc.
/// Chỉ tạo mới khi chưa tồn tại; nếu tiến trình seed cũ bị gián đoạn giữa chừng sẽ tự hoàn thiện mà không ghi đè mật khẩu.
/// </summary>
public static class DatabaseSeeder
{
    private const string BootstrapAdminUsername = "admin";
    private const string BootstrapAdminEmail = "admin@itmanagement.local";

    /// <summary>Thực thi seed dữ liệu khởi tạo trong một giao dịch duy nhất.</summary>
    public static async Task SeedAsync(IServiceProvider services)
    {
        var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var db = services.GetRequiredService<AppDbContext>();
        var config = services.GetRequiredService<IConfiguration>();

        var adminPassword = string.IsNullOrWhiteSpace(config["SeedAdmin:Password"])
            ? config["SEED_ADMIN_PASSWORD"]
            : config["SeedAdmin:Password"];

        await using var transaction = await db.Database.BeginTransactionAsync();

        await EnsureRolesAsync(roleManager);
        var identityAdmin = await EnsureIdentityAdminAsync(userManager, adminPassword);
        await EnsureAppAdminAsync(db, identityAdmin);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in Enum.GetNames<UserRole>())
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                (await roleManager.CreateAsync(new IdentityRole(role))).EnsureSeedSucceeded();
            }
        }
    }

    private static async Task<IdentityUser> EnsureIdentityAdminAsync(
        UserManager<IdentityUser> userManager,
        string? adminPassword)
    {
        var identityAdmin = await userManager.FindByEmailAsync(BootstrapAdminEmail);
        if (identityAdmin is null)
        {
            if (string.IsNullOrWhiteSpace(adminPassword))
            {
                throw new InvalidOperationException("SeedAdmin:Password must be set before initializing a database.");
            }

            identityAdmin = new IdentityUser
            {
                UserName = BootstrapAdminUsername,
                Email = BootstrapAdminEmail,
                EmailConfirmed = true
            };
            (await userManager.CreateAsync(identityAdmin, adminPassword)).EnsureSeedSucceeded();
        }

        if (!await userManager.IsInRoleAsync(identityAdmin, nameof(UserRole.Admin)))
        {
            (await userManager.AddToRoleAsync(identityAdmin, nameof(UserRole.Admin))).EnsureSeedSucceeded();
        }

        return identityAdmin;
    }

    private static async Task EnsureAppAdminAsync(AppDbContext db, IdentityUser identityAdmin)
    {
        // Sửa chữa bản ghi AppUser/StorageQuota nếu lần seed trước bị ngắt giữa chừng mà không đổi mật khẩu.
        var appAdmin = await db.AppUsers
            .IgnoreQueryFilters()
            .Include(u => u.StorageQuota)
            .SingleOrDefaultAsync(u => u.IdentityUserId == identityAdmin.Id);

        if (appAdmin is null)
        {
            appAdmin = new AppUser
            {
                IdentityUserId = identityAdmin.Id,
                Username = identityAdmin.UserName!,
                Email = BootstrapAdminEmail,
                FullName = "System Administrator",
                Department = "IT",
                Role = UserRole.Admin,
                Status = UserStatus.Active
            };
            db.AppUsers.Add(appAdmin);
        }

        appAdmin.StorageQuota ??= new StorageQuota { UserId = appAdmin.Id };
    }
}
