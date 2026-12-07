using System.Security.Cryptography;
using System.Text;
using ITManagement.Application.Common.Exceptions;
using ITManagement.Domain.Entities.Agents;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <summary>
/// Abstraction sinh/băm bí mật và xác thực credential của Agent máy trạm (dùng chung cho AgentService và AgentOperationCallbackService).
/// </summary>
internal interface IAgentAuthenticator
{
    /// <summary>Sinh chuỗi bí mật ngẫu nhiên 256-bit (64 ký tự hex).</summary>
    string GenerateSecret();

    /// <summary>Tính mã băm SHA-256 (64 ký tự hex) để lưu trữ hoặc tra cứu trong cơ sở dữ liệu.</summary>
    string HashSecret(string secret);

    /// <summary>Xác thực credential Agent còn hiệu lực (chưa bị thu hồi và chưa bị vô hiệu hóa).</summary>
    Task<RegisteredAgent> AuthenticateActiveAsync(string credential, CancellationToken ct);
}

/// <inheritdoc />
internal sealed class AgentAuthenticator(AppDbContext db) : IAgentAuthenticator
{
    private const int CredentialHexLength = 64;

    /// <inheritdoc />
    public string GenerateSecret() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <inheritdoc />
    public string HashSecret(string secret) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <inheritdoc />
    public async Task<RegisteredAgent> AuthenticateActiveAsync(string credential, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(credential) || credential.Length != CredentialHexLength)
        {
            throw new AuthenticationRequiredException("Credential Agent không hợp lệ.");
        }

        var hash = HashSecret(credential);
        var agent = await db.Agents.AsNoTracking().SingleOrDefaultAsync(
            a => a.CredentialHash == hash && a.RevokedAt == null && a.DisabledAt == null,
            ct);

        return agent ?? throw new AuthenticationRequiredException("Agent không được cấp quyền hoặc đã bị vô hiệu hóa.");
    }
}
