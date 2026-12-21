using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class ForgotPasswordForm
{
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
}

public sealed class ResetPasswordForm
{
    [Required, StringLength(4096)] public string Token { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password))] public string ConfirmPassword { get; set; } = "";
}
