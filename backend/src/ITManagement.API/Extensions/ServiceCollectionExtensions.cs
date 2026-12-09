using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using ITManagement.API.Responses;
using ITManagement.Application.Common.Interfaces;
using ITManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ITManagement.API.Extensions;

/// <summary>
/// Các phương thức mở rộng đăng ký dịch vụ tầng Web API (Controllers, Swagger, JWT, Authorization, CORS, Rate Limiting)
/// giúp <c>Program.cs</c> gọn gàng, dễ đọc (SRP).
/// </summary>
public static class ServiceCollectionExtensions
{
    private const int MinJwtSecretBytes = 32;

    /// <summary>Đăng ký MVC Controllers với enum dạng chuỗi và định dạng lỗi validation theo <see cref="ApiResponse"/>.</summary>
    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(item => item.Value?.Errors.Count > 0)
                    .ToDictionary(
                        item => JsonNamingPolicy.CamelCase.ConvertName(item.Key),
                        item => item.Value!.Errors
                            .Select(error => string.IsNullOrEmpty(error.ErrorMessage)
                                ? "Giá trị không hợp lệ."
                                : error.ErrorMessage)
                            .ToArray());

                return new BadRequestObjectResult(ApiResponse.Fail("Vui lòng kiểm tra dữ liệu nhập.", errors));
            });

        return services;
    }

    /// <summary>Đăng ký tài liệu OpenAPI/Swagger v1 hỗ trợ cả Bearer JWT và Agent credential.</summary>
    public static IServiceCollection AddApiSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "IT Management API", Version = "v1" });
            options.AddBearerSecurityDefinition();
            options.AddSecurityDefinition("Agent", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey,
                Description = "Agent credential only. Format: Agent {credential}; user JWT is not accepted."
            });
            options.OperationFilter<AgentSecurityOperationFilter>();
        });

        return services;
    }

    /// <summary>Đăng ký xác thực JWT Bearer và kiểm tra thu hồi phiên thông qua <see cref="ITokenSessionValidator"/> (DIP).</summary>
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var secret = JwtSecretResolver.Resolve(configuration);
        if (string.IsNullOrWhiteSpace(secret)
            || Encoding.UTF8.GetByteCount(secret) < MinJwtSecretBytes
            || secret.StartsWith("CHANGE_", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Jwt:Secret must be configured with at least 32 bytes of non-placeholder secret material.");
        }

        services.AddAuthentication(opts =>
        {
            opts.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            opts.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(opts =>
        {
            opts.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var principal = context.Principal;
                    if (!Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                        || !int.TryParse(principal.FindFirstValue("security_version"), out var version))
                    {
                        context.Fail("Invalid user session.");
                        return;
                    }

                    var validator = context.HttpContext.RequestServices.GetRequiredService<ITokenSessionValidator>();
                    var claimedRole = principal.FindFirstValue(ClaimTypes.Role);
                    var active = await validator.IsTokenActiveAsync(
                        userId,
                        version,
                        claimedRole,
                        context.HttpContext.RequestAborted);

                    if (!active)
                    {
                        context.Fail("User session was revoked.");
                    }
                },
                OnChallenge = async context =>
                {
                    context.HandleResponse();
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.Headers.WWWAuthenticate = "Bearer";
                    await context.Response.WriteAsJsonAsync(ApiResponse.Fail("Vui lòng đăng nhập."));
                },
                OnForbidden = async context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsJsonAsync(ApiResponse.Fail("Bạn không có quyền thực hiện thao tác này."));
                }
            };

            opts.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                ValidateIssuer = true,
                ValidIssuer = configuration["Jwt:Issuer"],
                ValidateAudience = true,
                ValidAudience = configuration["Jwt:Audience"],
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };
        });

        return services;
    }

    /// <summary>Đăng ký các chính sách phân quyền theo vai trò của hệ thống.</summary>
    public static IServiceCollection AddAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddAuthorization(opts =>
        {
            opts.AddPolicy("AdminOnly", p => p.RequireRole("Admin"));
            opts.AddPolicy("TechnicianOrAdmin", p => p.RequireRole("Admin", "Technician"));
            opts.AddPolicy("AnyAuthenticated", p => p.RequireAuthenticatedUser());
        });

        return services;
    }

    /// <summary>Đăng ký chính sách CORS hợp nhất từ <c>Cors:Origins</c>, <c>Cors:AllowedOrigins</c> và <c>FRONTEND_URL</c>.</summary>
    public static IServiceCollection AddApiCors(this IServiceCollection services, IConfiguration configuration)
    {
        var configuredOrigins = configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
        var extraOrigins = string.Join(',',
                configuration["FRONTEND_URL"] ?? string.Empty,
                configuration["Cors:AllowedOrigins"] ?? string.Empty)
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var allowedOrigins = configuredOrigins
            .Concat(extraOrigins)
            .Select(o => o.Trim().TrimEnd('/'))
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (allowedOrigins.Length == 0)
        {
            allowedOrigins = ["http://localhost:5173"];
        }

        services.AddCors(opts =>
            opts.AddDefaultPolicy(policy =>
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()));

        return services;
    }

    /// <summary>Đăng ký giới hạn tần suất (rate limit) cho đăng nhập, đăng ký Agent, heartbeat và xác nhận gỡ phần mềm.</summary>
    public static IServiceCollection AddApiRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        _ = configuration;

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
                await context.HttpContext.Response.WriteAsJsonAsync(
                    ApiResponse.Fail("Quá nhiều yêu cầu; vui lòng thử lại sau."),
                    ct);

            // Đọc cấu hình động từ RequestServices để tôn trọng override của môi trường kiểm thử/WebApplicationFactory.
            options.AddPolicy("auth-login", context =>
            {
                var runtimeConfig = context.RequestServices.GetRequiredService<IConfiguration>();
                var loginPermitLimit = Math.Max(1, runtimeConfig.GetValue<int?>("RateLimiting:LoginPermitLimit") ?? 15);
                return BuildFixedWindow(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", permitLimit: loginPermitLimit);
            });

            options.AddPolicy("agent-enrollment", context =>
                BuildFixedWindow(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", permitLimit: 20));

            options.AddPolicy("agent-heartbeat", context =>
                BuildFixedWindow(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", permitLimit: 120));

            options.AddPolicy("software-approval", context =>
                BuildFixedWindow(
                    context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? $"anonymous:{context.Connection.RemoteIpAddress}",
                    permitLimit: 5));
        });

        return services;
    }

    /// <summary>Khai báo cơ chế xác thực Bearer JWT mặc định cho tài liệu OpenAPI.</summary>
    public static void AddBearerSecurityDefinition(this SwaggerGenOptions options)
    {
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Description = "JWT Authorization header. Format: Bearer {token}",
            Name = "Authorization",
            In = ParameterLocation.Header,
            Type = SecuritySchemeType.ApiKey,
            Scheme = "Bearer"
        });

        options.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                },
                Array.Empty<string>()
            }
        });
    }

    private static RateLimitPartition<string> BuildFixedWindow(string partitionKey, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
}
