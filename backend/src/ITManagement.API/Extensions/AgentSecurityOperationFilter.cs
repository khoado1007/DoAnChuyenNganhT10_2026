using System.Reflection;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ITManagement.API.Extensions;

/// <summary>
/// Bộ lọc OpenAPI gắn mô tả bảo mật <c>Agent</c> hoặc ẩn danh dựa trên attribute metadata của endpoint (OCP).
/// </summary>
public sealed class AgentSecurityOperationFilter : IOperationFilter
{
    private static readonly OpenApiSecurityRequirement AgentSchemeRequirement = new()
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Agent" }
        }] = []
    };

    /// <summary>Áp dụng cấu hình security scheme tương ứng cho các endpoint giao tiếp với Agent.</summary>
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.GetCustomAttribute<AgentAnonymousEnrollmentAttribute>() is not null)
        {
            operation.Security = [new OpenApiSecurityRequirement()];
            return;
        }

        if (context.MethodInfo.GetCustomAttribute<AgentCredentialAuthAttribute>() is not null)
        {
            operation.Security = [AgentSchemeRequirement];
        }
    }
}
