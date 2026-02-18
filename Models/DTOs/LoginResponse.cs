namespace Rezervacie.Api.Models.DTOs;

/// <summary>
/// Response from login endpoint indicating if 2FA setup is needed
/// </summary>
public class LoginResponse
{
    public string Message { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public bool TwoFactorEnabled { get; set; }
    public bool RequiresTwoFactorSetup { get; set; }
    public DateTime? ExpiresAt { get; set; }
}
