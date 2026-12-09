using ITManagement.Application.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Background worker quét định kỳ để khóa các tài khoản Employee quá hạn đổi mật khẩu 7 ngày.
/// Chu kỳ mặc định 15 phút (cấu hình qua <c>PasswordPolicy:ExpiryScanMinutes</c>; đặt <c>0</c> khi chạy serverless/Neon
/// để cho phép DB tự scale-to-zero, vì quá hạn vẫn được cưỡng chế tức thì lúc đăng nhập và xác thực JWT).
/// </summary>
public sealed class PasswordExpiryWorker(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<PasswordExpiryWorker> logger) : BackgroundService
{
    private const int DefaultScanMinutes = 15;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scanMinutes = configuration.GetValue<int?>("PasswordPolicy:ExpiryScanMinutes") ?? DefaultScanMinutes;
        if (scanMinutes <= 0)
        {
            logger.LogInformation("PasswordExpiryWorker tạm tắt theo cấu hình (PasswordPolicy:ExpiryScanMinutes={Minutes}); kiểm tra quá hạn vẫn chạy tức thì khi đăng nhập/xác thực JWT.", scanMinutes);
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(scanMinutes));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var policyService = scope.ServiceProvider.GetRequiredService<IPasswordPolicyService>();
                await policyService.ExpireAsync(userId: null, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Quét quá hạn mật khẩu thất bại; sẽ thử lại sau {Minutes} phút.", scanMinutes);
            }
        }
    }
}
