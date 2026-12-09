using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Common.Options;
using ITManagement.Application.Services;
using ITManagement.Domain.Common;
using ITManagement.Domain.Interfaces.Repositories;
using ITManagement.Infrastructure.FileStorage;
using ITManagement.Infrastructure.Identity;
using ITManagement.Infrastructure.Persistence;
using ITManagement.Infrastructure.Persistence.Repositories;
using ITManagement.Infrastructure.Services;
using ITManagement.Infrastructure.Services.Simulation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ITManagement.Infrastructure;

/// <summary>
/// Điểm đăng ký DI cho toàn bộ tầng Infrastructure: PostgreSQL/EF Core, ASP.NET Identity,
/// lưu trữ tệp, mã hóa khóa máy, điều phối mô phỏng và các dịch vụ nghiệp vụ.
/// </summary>
public static class DependencyInjection
{
    /// <summary>Đăng ký các dịch vụ hạ tầng, kho dữ liệu, tùy chọn cấu hình và dịch vụ ứng dụng.</summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // 1. Tùy chọn cấu hình (IOptions)
        services.Configure<SimulationOptions>(configuration.GetSection(SimulationOptions.SectionName));

        // 2. Cơ sở dữ liệu PostgreSQL & EF Core
        services.AddDbContext<AppDbContext>(opts =>
            opts.UseNpgsql(
                PostgresConnectionString.Resolve(configuration),
                b => b.MigrationsAssembly("ITManagement.Infrastructure")));

        // 3. Xác thực ASP.NET Core Identity (kèm khóa tạm thời chống brute-force kiểu Windows/Linux cho non-Admin)
        services.AddIdentity<IdentityUser, IdentityRole>(opts =>
        {
            opts.Password.RequireDigit = true;
            opts.Password.RequiredLength = 8;
            opts.Password.RequireUppercase = false;
            opts.Password.RequireNonAlphanumeric = false;
            opts.Lockout.AllowedForNewUsers = true;
            opts.Lockout.MaxFailedAccessAttempts = 5;
            opts.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders();

        // 4. Repositories & Unit of Work
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAssetRepository, AssetRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IStorageRepository, StorageRepository>();

        // 5. Hạ tầng dùng chung (Clock, HTTP context, JWT, Crypto, File Storage)
        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<ITokenSessionValidator, TokenSessionValidator>();

        // Giữ đăng ký singleton cụ thể MachineCrypto (test tích hợp resolve trực tiếp) và forward IMachineCrypto tới cùng instance.
        services.AddSingleton<MachineCrypto>();
        services.AddSingleton<IMachineCrypto>(sp => sp.GetRequiredService<MachineCrypto>());
        // Kho lưu trữ blob mô phỏng: đăng ký theo key (OCP — thêm provider mới không cần sửa nhánh điều kiện).
        services.AddKeyedScoped<IServerProfileStorage, DatabaseProfileStorage>(BlobStorageModes.Database.ToLowerInvariant());
        services.AddKeyedSingleton<IServerProfileStorage, ServerProfileStorage>(BlobStorageModes.Disk.ToLowerInvariant());
        services.AddScoped<IServerProfileStorage>(sp =>
        {
            var mode = sp.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<SimulationOptions>>()
                .CurrentValue.BlobStorage?.Trim().ToLowerInvariant()
                ?? BlobStorageModes.Database.ToLowerInvariant();
            return sp.GetKeyedService<IServerProfileStorage>(mode)
                ?? sp.GetRequiredKeyedService<IServerProfileStorage>(BlobStorageModes.Database.ToLowerInvariant());
        });
        services.AddScoped<IFileStorageService, LocalFileStorageService>();

        // 6. Thành phần nội bộ cho phân hệ mô phỏng hồ sơ máy (tách theo SRP/DIP)
        services.AddSingleton<IAgentOperationDispatcher, AgentOperationDispatcher>();
        services.AddScoped<IAgentAuthenticator, AgentAuthenticator>();
        services.AddScoped<IDeviceSessionValidator, DeviceSessionValidator>();
        services.AddScoped<IDeviceSessionTerminator, DeviceSessionTerminator>();
        services.AddScoped<IAccountQuotaCalculator, AccountQuotaCalculator>();
        services.AddScoped<IServerProfileFileExecutor, ServerProfileFileExecutor>();

        // 7. Dịch vụ nghiệp vụ (ISP: mỗi interface phục vụ đúng nhóm caller)
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPasswordPolicyService, PasswordPolicyService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAssetService, AssetService>();
        services.AddScoped<IAssignmentService, AssignmentService>();
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<IStorageAdminService, StorageAdminService>();
        services.AddScoped<IAuditRecorder, AuditRecorder>();
        services.AddScoped<IAuditTargetResolver, AuditTargetResolver>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<IMachineLockService, MachineLockService>();

        // Phiên máy & quyền truy cập thiết bị
        services.AddScoped<IDeviceSessionService, DeviceSessionService>();
        services.AddScoped<IDeviceAccessService, DeviceAccessService>();

        // Hồ sơ máy mô phỏng (tách từ IProfileOperationService thành 4 interface chuyên biệt)
        services.AddScoped<IProfileWorkspaceService, ProfileWorkspaceService>();
        services.AddScoped<IProfileAdminService, ProfileAdminService>();
        services.AddScoped<IProfileReconciliationService, ProfileReconciliationService>();
        services.AddScoped<IAgentOperationCallbackService, AgentOperationCallbackService>();

        // Agent (tách giao diện quản trị và giao thức kết nối)
        services.AddScoped<AgentService>();
        services.AddScoped<IAgentAdminService>(sp => sp.GetRequiredService<AgentService>());
        services.AddScoped<IAgentProtocolService>(sp => sp.GetRequiredService<AgentService>());

        // Cấu hình & phần mềm mô phỏng (tách giao diện Admin và phiên người dùng)
        services.AddScoped<MachineInformationService>();
        services.AddScoped<IMachineInventoryAdminService>(sp => sp.GetRequiredService<MachineInformationService>());
        services.AddScoped<IMachineWorkspaceInfoService>(sp => sp.GetRequiredService<MachineInformationService>());

        // 8. Background Workers
        services.AddHostedService<PasswordExpiryWorker>();

        return services;
    }
}
