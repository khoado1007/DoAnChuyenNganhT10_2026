using ITManagement.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Background worker quét mỗi 1 phút để khóa các tài khoản Employee quá hạn đổi mật khẩu 7 ngày.
/// </summary>
public sealed class PasswordExpiryWorker(
    IServiceScopeFactory scopes,
    ILogger<PasswordExpiryWorker> logger) : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(ScanInterval);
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
                logger.LogWarning(ex, "Quét quá hạn mật khẩu thất bại; sẽ thử lại sau 1 phút.");
            }
        }
    }
}
