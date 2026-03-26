namespace Rezervacie.Api.Models.DTOs;

public class OtpSetupResponse
{
    public string SecretKey { get; set; } = string.Empty;
    public string QrCodeUri { get; set; } = string.Empty;
    public string QrCodeBase64 { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}