namespace Rezervacie.Api.Models.DTOs;

/// <summary>
/// Request model for refreshing access token using refresh token
/// </summary>
public class RefreshTokenRequest
{
    /// <summary>
    /// The expired access token
    /// </summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>
    /// The refresh token received during login
    /// </summary>
    public string RefreshToken { get; set; } = string.Empty;
}
