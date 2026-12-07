namespace ITManagement.API.Extensions;

/// <summary>
/// Đánh dấu endpoint sử dụng header <c>Authorization: Agent {credential}</c> thay cho JWT Bearer.
/// Cho phép <see cref="AgentSecurityOperationFilter"/> mở rộng theo metadata (OCP) thay vì hardcode tên controller/method.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AgentCredentialAuthAttribute : Attribute;

/// <summary>
/// Đánh dấu endpoint đăng ký Agent ẩn danh (không gắn yêu cầu Bearer mặc định trong tài liệu OpenAPI).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AgentAnonymousEnrollmentAttribute : Attribute;
