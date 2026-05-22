namespace Rezervacie.Api.Models.DTOs;

/// <summary>
/// Login request with optional 2FA code
/// </summary>
public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string TurnstileToken { get; set; } = string.Empty;
    
    /// <summary>
    /// Optional 2FA code (required if user has 2FA enabled)
    /// </summary>
    public string? TwoFactorCode { get; set; }
}
