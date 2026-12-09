using ITManagement.API.Extensions;
using ITManagement.API.Middleware;
using ITManagement.Application;
using ITManagement.Infrastructure;
using ITManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.HttpOverrides;
using Serilog;

// Nạp biến môi trường phát triển cục bộ (.env / .env.local) trước khi dựng cấu hình ASP.NET Core.
DotEnvLoader.LoadFromAncestors();

var builder = WebApplication.CreateBuilder(args);

// Cấu hình ghi log tập trung bằng Serilog.
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();
builder.Host.UseSerilog();

// Tin cậy header X-Forwarded-For / X-Forwarded-Proto từ Reverse Proxy (Nginx / Render) để Rate Limiter đọc đúng IP thật.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Đăng ký các tầng kiến trúc (Application & Infrastructure).
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Đăng ký các thành phần Web API (Controllers, OpenAPI, JWT, RBAC, CORS, Rate Limiting).
builder.Services
    .AddApiControllers()
    .AddApiSwagger()
    .AddJwtAuthentication(builder.Configuration)
    .AddAuthorizationPolicies()
    .AddApiCors(builder.Configuration)
    .AddApiRateLimiting(builder.Configuration);

var app = builder.Build();
app.WarnIfRemoteDatabaseInDevelopment();

// Cấu hình chuỗi middleware HTTP.
app.UseForwardedHeaders();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseCors();
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapHealthEndpoint();
app.MapControllers();

// Chỉ tự động migrate & seed khi được bật rõ ràng qua cấu hình Database:InitializeOnStartup.
if (app.Configuration.GetValue<bool>("Database:InitializeOnStartup"))
{
    await app.SeedDatabaseAsync();
}

app.Run();

/// <summary>Khai báo partial class phục vụ <c>WebApplicationFactory&lt;Program&gt;</c> trong bộ kiểm thử tích hợp.</summary>
public partial class Program { }
