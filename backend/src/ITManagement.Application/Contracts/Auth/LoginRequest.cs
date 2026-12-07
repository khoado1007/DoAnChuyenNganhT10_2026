using System.ComponentModel.DataAnnotations;

namespace ITManagement.Application.Contracts.Auth;

/// <summary>Thông tin đăng nhập (chấp nhận cả <c>username</c> và <c>COMPANY\username</c>).</summary>
public sealed record LoginRequest(
    [Required, StringLength(100)] string Username,
    [Required, StringLength(256)] string Password);
