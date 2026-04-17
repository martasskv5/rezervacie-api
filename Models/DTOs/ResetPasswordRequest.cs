using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.DTOs;

public class ResetPasswordRequest
{
    [EmailAddress(ErrorMessage = "Invalid email format")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Reset code is required")]
    public string ResetCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters long")]
    public string NewPassword { get; set; } = string.Empty;
}
