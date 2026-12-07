using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ITManagement.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ITManagement.Infrastructure.Identity;

/// <summary>
/// Triển khai phát hành và xác thực JWT access token (HMAC-SHA256).
/// Sử dụng <see cref="TimeProvider"/> để nhất quán thời gian UTC và hỗ trợ kiểm thử.
/// </summary>
public class JwtService(IConfiguration config, TimeProvider? clock = null) : IJwtService
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    private string Secret => JwtSecretResolver.Resolve(config)!;

    /// <inheritdoc />
    public string GenerateAccessToken(
        Guid userId,
        string username,
        string role,
        string email,
        int securityVersion = 0)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, username),
            new Claim(ClaimTypes.Role, role),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim("security_version", securityVersion.ToString(CultureInfo.InvariantCulture)),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var expiryMinutes = double.Parse(
            config["Jwt:ExpiryMinutes"] ?? "60",
            CultureInfo.InvariantCulture);

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: _clock.GetUtcNow().UtcDateTime.AddMinutes(expiryMinutes),
            signingCredentials: credentials);

        // Khởi tạo handler cục bộ vì JwtSecurityTokenHandler không đảm bảo thread-safe khi cấu hình đồng thời.
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <inheritdoc />
    public string GenerateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes);
    }

    /// <inheritdoc />
    public (Guid userId, string username, string role) ValidateToken(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(Secret);

        handler.ValidateToken(token, new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = true,
            ValidIssuer = config["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = config["Jwt:Audience"],
            ValidateLifetime = true
        }, out var validatedToken);

        var jwt = (JwtSecurityToken)validatedToken;
        var userId = Guid.Parse(jwt.Subject);
        var username = jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.UniqueName).Value;
        var role = jwt.Claims.First(c => c.Type == ClaimTypes.Role).Value;

        return (userId, username, role);
    }
}
