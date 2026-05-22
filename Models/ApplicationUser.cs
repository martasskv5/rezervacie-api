using Microsoft.AspNetCore.Identity;

namespace Rezervacie.Api.Models;

public class ApplicationUser : IdentityUser
{
    public string Name { get; set; } = string.Empty;
    
    /// <summary>
    /// Stores the TOTP secret key for 2FA - should be encrypted in production
    /// </summary>
    public string? TwoFactorSecretKey { get; set; }

    /// <summary>
    /// User account creation timestamp in UTC
    /// </summary>
    public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;
}