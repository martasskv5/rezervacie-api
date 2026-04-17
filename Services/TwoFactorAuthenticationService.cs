using QRCoder.Core;
using OtpNet;
using Microsoft.Extensions.Logging;

namespace Rezervacie.Api.Services
{
    public class TwoFactorAuthenticationService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<TwoFactorAuthenticationService> _logger;

        public TwoFactorAuthenticationService(IConfiguration configuration, ILogger<TwoFactorAuthenticationService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }
        public string GenerateSecretKey()
        {
            // Generate a 160-bit (20-byte) secret key for TOTP
            // This is the standard recommended by RFC 4226
            var key = KeyGeneration.GenerateRandomKey(160);
            var base32Secret = Base32Encoding.ToString(key);
            
            _logger.LogInformation("Generated TOTP secret key (length: {Length} characters)", base32Secret.Length);
            
            return base32Secret;
        }

        public string GenerateQrCodeUri(string secretKey, string userEmail, string? issuer = null)
        {
            issuer ??= _configuration["MFA:Issuer"] ?? "Rezervacie";
            // Generate the QR code URI for Google Authenticator
            var totp = new Totp(Base32Encoding.ToBytes(secretKey));
            var uri = $"otpauth://totp/{issuer}:{userEmail}?secret={secretKey}&issuer={issuer}";
            
            _logger.LogInformation("Generated QR code URI for user {Email} with issuer {Issuer}", userEmail, issuer);
            
            return uri;
        }

        public string GenerateQrCodeBase64(string qrCodeUri)
        {
            // Generate QR code PNG bytes to avoid System.Drawing/Bitmap usage on Linux.
            var qrGenerator = new QRCodeGenerator();
            var qrCodeData = qrGenerator.CreateQrCode(qrCodeUri, QRCodeGenerator.ECCLevel.Q);
            var qrCode = new PngByteQRCode(qrCodeData);
            var qrCodeBytes = qrCode.GetGraphic(20);
            
            _logger.LogInformation("Generated QR code PNG bytes");
            
            return Convert.ToBase64String(qrCodeBytes);
        }

        public bool ValidateOtpCode(string secretKey, string code)
        {
            try
            {
                _logger.LogInformation("Validating TOTP code. Code length: {CodeLength}, SecretKey length: {SecretKeyLength}",
                    code?.Length ?? 0, secretKey?.Length ?? 0);
                
                if (string.IsNullOrEmpty(secretKey))
                {
                    _logger.LogError("Secret key is null or empty");
                    return false;
                }

                if (string.IsNullOrEmpty(code))
                {
                    _logger.LogError("OTP code is null or empty");
                    return false;
                }
                
                try
                {
                    // Validate the provided OTP code
                    // VerifyTotp includes built-in tolerance for time drift
                    var totp = new Totp(Base32Encoding.ToBytes(secretKey), totpSize: 6, mode: OtpHashMode.Sha1, step: 30);
                    var result = totp.VerifyTotp(code, out long window);
                    
                    _logger.LogInformation("TOTP validation result: {Result}, Window: {Window}", result, window);
                    
                    return result;
                }
                catch (ArgumentException ex)
                {
                    _logger.LogError(ex, "Invalid secret key format or OTP code format");
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating TOTP code");
                return false;
            }
        }
    }
}