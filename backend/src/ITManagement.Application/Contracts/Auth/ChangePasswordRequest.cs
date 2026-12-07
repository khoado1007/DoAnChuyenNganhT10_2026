using System.ComponentModel.DataAnnotations;

namespace ITManagement.Application.Contracts.Auth;

/// <summary>Yêu cầu nhân viên tự đổi mật khẩu tài khoản hiện tại.</summary>
public sealed class ChangePasswordRequest
{
    [Required, StringLength(256)]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required, StringLength(256, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;

    [Required, StringLength(256), Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
    public string ConfirmPassword { get; init; } = string.Empty;
}
