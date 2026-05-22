using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Services;
using Npgsql;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<AuthController> _logger;
    private readonly IConfiguration _configuration;
    private readonly TwoFactorAuthenticationService _twoFactorAuthService;
    private readonly ITokenService _tokenService;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        ILogger<AuthController> logger,
        IConfiguration configuration,
        TwoFactorAuthenticationService twoFactorAuthService,
        ITokenService tokenService)
    {
        _userManager = userManager;
        _logger = logger;
        _configuration = configuration;
        _twoFactorAuthService = twoFactorAuthService;
        _tokenService = tokenService;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
        {
            return BadRequest(new { message = "Používateľ s týmto e-mailom už existuje." });
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            Name = request.Name,
            EmailConfirmed = false
        };

        var result = await _userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(e => e.Description).ToList();
            return BadRequest(new { message = "Registrácia zlyhala.", errors });
        }

        _logger.LogInformation("User {Email} registered successfully with name {Name}", request.Email, request.Name);

        // Send confirmation email
        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var baseUrl = _configuration["Email:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";

        // Create confirmation link
        var confirmationLink = $"{baseUrl}/api/EmailConfirmation/confirm?userId={Uri.EscapeDataString(user.Id)}&code={Uri.EscapeDataString(code)}";

        // Send email via the IEmailSender service
        var emailSender = HttpContext.RequestServices.GetRequiredService<IEmailSender<ApplicationUser>>();
        await emailSender.SendConfirmationLinkAsync(user, user.Email, confirmationLink);

        return Ok(new
        {
            message = "Registrácia úspešná. Skontrolujte svoj e-mail pre potvrdenie účtu.",
            userId = user.Id,
            email = user.Email,
            name = user.Name,
            requiresTwoFactorSetup = true,
            nextStep = "Confirm your email, then sign in and complete 2FA setup"
        });
    }

    [HttpPost("login")]
    [ServiceFilter(typeof(TurnstileFilter))]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult> Login([FromBody] LoginRequest request)
    {
        try
        {
            _logger.LogInformation("Login attempt for email: {Email}, has 2FA code: {Has2FACode}",
                request.Email, !string.IsNullOrEmpty(request.TwoFactorCode));

            if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
            {
                _logger.LogWarning("Login attempt with missing email or password");
                return BadRequest(new { message = "Email and password are required" });
            }

            // Find user by email
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                _logger.LogWarning("Login attempt for non-existent user: {Email}", request.Email);
                return Unauthorized(new { message = "Invalid email or password" });
            }

            _logger.LogInformation("Found user {UserId}: EmailConfirmed={EmailConfirmed}, TwoFactorEnabled={TwoFactorEnabled}, Has2FASecret={HasSecret}",
                user.Id, user.EmailConfirmed, user.TwoFactorEnabled, !string.IsNullOrEmpty(user.TwoFactorSecretKey));

            // Check if email is confirmed
            if (!user.EmailConfirmed)
            {
                _logger.LogWarning("Login attempt with unconfirmed email for user: {Email}", request.Email);
                return Unauthorized(new { message = "Email not confirmed. Please check your email for the confirmation link." });
            }

            // Validate password
            if (!await _userManager.CheckPasswordAsync(user, request.Password))
            {
                _logger.LogWarning("Invalid password attempt for user: {Email}", request.Email);
                return Unauthorized(new { message = "Invalid email or password" });
            }

            _logger.LogInformation("Password validated for user: {Email}", request.Email);

            // Validate Turnstile token
            // if (string.IsNullOrEmpty(request.TurnstileToken))
            // {
            //     _logger.LogWarning("Login attempt without Turnstile token for user: {Email}", request.Email);
            //     return BadRequest(new { message = "Turnstile token is required" });
            // }

            // Check if user has 2FA enabled
            if (user.TwoFactorEnabled)
            {
                _logger.LogInformation("User {Email} has 2FA enabled", request.Email);

                // 2FA is enabled, check if code was provided
                if (string.IsNullOrEmpty(request.TwoFactorCode))
                {
                    _logger.LogInformation("User {Email} provided no 2FA code, requesting it", request.Email);
                    // No code provided, return 401 to prompt for code
                    return Unauthorized(new
                    {
                        message = "Two-factor code required",
                        requiresTwoFactor = true,
                        email = user.Email
                    });
                }

                // Validate the 2FA code
                if (user.TwoFactorSecretKey == null)
                {
                    _logger.LogError("User {UserId} ({Email}) has 2FA enabled but no secret key stored", user.Id, user.Email);
                    return BadRequest(new { message = "2FA configuration error. Please contact support." });
                }

                _logger.LogInformation("Validating 2FA code for user {Email}. Code length: {CodeLength}",
                    request.Email, request.TwoFactorCode?.Length);

                // Validate TOTP code
                var isValid = _twoFactorAuthService.ValidateOtpCode(user.TwoFactorSecretKey, request.TwoFactorCode);
                _logger.LogInformation("2FA code validation result for {Email}: {Valid}", request.Email, isValid);

                if (!isValid)
                {
                    _logger.LogWarning("Invalid 2FA code provided by user: {Email}", request.Email);
                    return Unauthorized(new { message = "Invalid two-factor code" });
                }
            }

            // Create JWT token
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Email, user.Email!),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim("TwoFactorEnabled", user.TwoFactorEnabled.ToString())
            };

            var roles = await _userManager.GetRolesAsync(user);
            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            _logger.LogInformation("Creating JWT token for user {UserId} ({Email}) with claims: NameIdentifier={NameIdentifier}",
                user.Id, user.Email, user.Id);

            var accessToken = _tokenService.GenerateAccessToken(claims);
            var refreshToken = _tokenService.GenerateRefreshToken();

            _logger.LogInformation("JWT token generated successfully for user {Email}. Token length: {TokenLength}",
                user.Email, accessToken?.Length ?? 0);

            // Store refresh token in database
            await _userManager.SetAuthenticationTokenAsync(
                user,
                "ReservacieAPI",
                "RefreshToken",
                refreshToken);

            _logger.LogInformation("Refresh token stored for user {Email}", user.Email);

            var response = new
            {
                message = "Login successful",
                accessToken,
                refreshToken,
                email = user.Email,
                name = user.Name,
                twoFactorEnabled = user.TwoFactorEnabled,
                requiresTwoFactorSetup = !user.TwoFactorEnabled,
                expiresIn = Math.Max(5, _configuration.GetValue<int?>("JWT:AccessTokenMinutes") ?? 120) * 60
            };

            _logger.LogInformation("Login successful for user {Email}", user.Email);
            return Ok(response);
        }
        catch (Exception ex) when (IsDatabaseUnavailableException(ex))
        {
            _logger.LogError(ex, "Database unavailable during login for {Email}", request.Email);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "The database is temporarily unavailable. Please try again shortly."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during login for {Email}", request.Email);
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                message = "Error during login. Please try again."
            });
        }
    }

    [HttpPost("refresh")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        _logger.LogInformation("Refresh token request from user");

        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            _logger.LogWarning("Refresh token request with empty refresh token");
            return BadRequest(new { message = "Refresh token is required" });
        }

        try
        {
            var principal = _tokenService.GetPrincipalFromExpiredToken(request.AccessToken);
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new { message = "Invalid token" });
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                _logger.LogWarning("User {UserId} not found for refresh token request", userId);
                return Unauthorized(new { message = "User not found" });
            }

            // Verify the refresh token matches what's stored
            var storedRefreshToken = await _userManager.GetAuthenticationTokenAsync(
                user,
                "ReservacieAPI",
                "RefreshToken");

            if (storedRefreshToken != request.RefreshToken)
            {
                _logger.LogWarning("Invalid refresh token for user {UserId}", userId);
                return Unauthorized(new { message = "Invalid refresh token" });
            }

            // Generate new access token
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Email, user.Email!),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim("TwoFactorEnabled", user.TwoFactorEnabled.ToString())
            };

            var newAccessToken = _tokenService.GenerateAccessToken(claims);
            var newRefreshToken = _tokenService.GenerateRefreshToken();

            // Update refresh token
            await _userManager.SetAuthenticationTokenAsync(
                user,
                "ReservacieAPI",
                "RefreshToken",
                newRefreshToken);

            _logger.LogInformation("Refresh token refreshed for user {Email}", user.Email);

            return Ok(new
            {
                message = "Token refreshed successfully",
                accessToken = newAccessToken,
                refreshToken = newRefreshToken,
                expiresIn = Math.Max(5, _configuration.GetValue<int?>("JWT:AccessTokenMinutes") ?? 120) * 60
            });
        }
        catch (SecurityTokenException ex)
        {
            _logger.LogError(ex, "Invalid token in refresh request");
            return Unauthorized(new { message = "Invalid token. Please login again." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error refreshing token");
            return BadRequest(new { message = "Error refreshing token. Please try again." });
        }
    }

    private static bool IsDatabaseUnavailableException(Exception exception)
    {
        if (exception is TimeoutException or NpgsqlException)
        {
            return true;
        }

        if (exception is InvalidOperationException invalidOperationException &&
            invalidOperationException.Message.Contains("transient failure", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return exception.InnerException is not null && IsDatabaseUnavailableException(exception.InnerException);
    }

    [HttpPost("forgotPassword")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var user = await _userManager.FindByEmailAsync(request.Email);
        
        // Don't reveal if user exists or not for security reasons
        if (user == null)
        {
            _logger.LogWarning("Password reset requested for non-existent email: {Email}", request.Email);
            return Ok(new { message = "Ak účet existuje, e-mail s inštrukciami na resetovanie hesla bol odoslaný." });
        }

        // Check if email is confirmed
        if (!user.EmailConfirmed)
        {
            _logger.LogWarning("Password reset requested for unconfirmed email: {Email}", request.Email);
            return Ok(new { message = "Ak účet existuje, e-mail s inštrukciami na resetovanie hesla bol odoslaný." });
        }

        // Generate password reset token
        var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        var baseUrl = _configuration["Email:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";

        // Create reset link
        var resetLink = $"{baseUrl}/reset-password?code={Uri.EscapeDataString(resetToken)}&email={Uri.EscapeDataString(user.Email!)}";

        // Send email via the IEmailSender service
        var emailSender = HttpContext.RequestServices.GetRequiredService<IEmailSender<ApplicationUser>>();
        await emailSender.SendPasswordResetCodeAsync(user, user.Email!, resetToken);

        _logger.LogInformation("Password reset email sent to {Email}", request.Email);

        return Ok(new { message = "Ak účet existuje, e-mail s inštrukciami na resetovanie hesla bol odoslaný." });
    }

    [HttpPost("resetPassword")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        // Find user by email if provided, otherwise we need to decode the token to get the user
        ApplicationUser? user = null;
        
        if (!string.IsNullOrEmpty(request.Email))
        {
            user = await _userManager.FindByEmailAsync(request.Email);
        }

        if (user == null)
        {
            _logger.LogWarning("Password reset attempted with invalid email or token");
            return BadRequest(new { message = "Neplatný token alebo e-mail." });
        }

        // Reset the password using the token
        var result = await _userManager.ResetPasswordAsync(user, request.ResetCode, request.NewPassword);

        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(e => e.Description).ToList();
            _logger.LogWarning("Password reset failed for user {Email}: {Errors}", user.Email, string.Join(", ", errors));
            return BadRequest(new { message = "Resetovanie hesla zlyhalo.", errors });
        }

        _logger.LogInformation("Password successfully reset for user {Email}", user.Email);

        return Ok(new { message = "Heslo bolo úspešne zmenené. Môžete sa teraz prihlásiť s novým heslom." });
    }

    [HttpPost("resendVerificationEmail")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ResendVerificationEmail([FromBody] ResendVerificationEmailRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var user = await _userManager.FindByEmailAsync(request.Email);

        // Don't reveal if user exists or not for security reasons
        if (user == null)
        {
            _logger.LogWarning("Verification email resend requested for non-existent email: {Email}", request.Email);
            return Ok(new { message = "Ak účet existuje a nie je overený, overovací e-mail bol odoslaný." });
        }

        // Check if email is already confirmed
        if (user.EmailConfirmed)
        {
            _logger.LogInformation("Verification email resend requested for already confirmed email: {Email}", request.Email);
            return Ok(new { message = "Ak účet existuje a nie je overený, overovací e-mail bol odoslaný." });
        }

        // Generate new confirmation token
        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var baseUrl = _configuration["Email:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";

        // Create confirmation link
        var confirmationLink = $"{baseUrl}/api/EmailConfirmation/confirm?userId={Uri.EscapeDataString(user.Id)}&code={Uri.EscapeDataString(code)}";

        // Send email via the IEmailSender service
        var emailSender = HttpContext.RequestServices.GetRequiredService<IEmailSender<ApplicationUser>>();
        await emailSender.SendConfirmationLinkAsync(user, user.Email!, confirmationLink);

        _logger.LogInformation("Verification email resent to {Email}", request.Email);

        return Ok(new { message = "Ak účet existuje a nie je overený, overovací e-mail bol odoslaný." });
    }

    [Authorize(Policy = "AuthenticatedOnly")]
    [HttpGet("2fa/setup")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<OtpSetupResponse>> Setup()
    {
        // Get the currently authenticated user
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = await _userManager.FindByIdAsync(userId);
        
        if (user == null)
        {
            return Unauthorized(new { message = "User not found" });
        }

        // Generate a new secret key
        var secretKey = _twoFactorAuthService.GenerateSecretKey();

        // Generate QR code URI and Base64 PNG (cross-platform)
        var qrCodeUri = _twoFactorAuthService.GenerateQrCodeUri(secretKey, user.Email!);
        var qrCodeBase64 = _twoFactorAuthService.GenerateQrCodeBase64(qrCodeUri);

        // Return the setup details to the client (temporary, not yet saved)
        return Ok(new OtpSetupResponse
        {
            SecretKey = secretKey,
            QrCodeUri = qrCodeUri,
            QrCodeBase64 = qrCodeBase64,
            Message = "Scan the QR code with your authenticator app, then verify with the 6-digit code"
        });
    }

    [Authorize(Policy = "AuthenticatedOnly")]
    [HttpPost("2fa/validate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> ValidateOtp([FromBody] OtpValidationRequest request)
    {
        // Get the currently authenticated user
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = await _userManager.FindByIdAsync(userId);
        
        if (user == null)
        {
            return Unauthorized(new { message = "User not found" });
        }

        // Validate the provided OTP code against the secret key the user provided
        var isValid = _twoFactorAuthService.ValidateOtpCode(request.SecretKey, request.Code);
        
        if (!isValid)
        {
            return BadRequest(new { message = "Invalid verification code. Please try again." });
        }

        // Save the secret key to the user account
        user.TwoFactorSecretKey = request.SecretKey;
        user.TwoFactorEnabled = true;
        
        var result = await _userManager.UpdateAsync(user);
        
        if (!result.Succeeded)
        {
            _logger.LogError("Failed to enable 2FA for user {UserId}", user.Id);
            return BadRequest(new { message = "Failed to enable 2FA. Please try again." });
        }

        _logger.LogInformation("2FA enabled for user {UserId}", user.Id);

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Email, user.Email!),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim("TwoFactorEnabled", bool.TrueString)
        };

        var roles = await _userManager.GetRolesAsync(user);
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var accessToken = _tokenService.GenerateAccessToken(claims);
        var refreshToken = _tokenService.GenerateRefreshToken();

        await _userManager.SetAuthenticationTokenAsync(
            user,
            "ReservacieAPI",
            "RefreshToken",
            refreshToken);

        return Ok(new
        {
            message = "Two-factor authentication enabled successfully!",
            twoFactorEnabled = true,
            accessToken,
            refreshToken,
            expiresIn = Math.Max(5, _configuration.GetValue<int?>("JWT:AccessTokenMinutes") ?? 120) * 60
        });
    }

    [Authorize]
    [HttpPost("2fa/disable")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult DisableTwoFactor()
    {
        return BadRequest(new
        {
            message = "Disabling two-factor authentication is not allowed. 2FA is required for all protected endpoints."
        });
    }

    [Authorize(Policy = "AuthenticatedOnly")]
    [HttpGet("2fa/status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> GetTwoFactorStatus()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = await _userManager.FindByIdAsync(userId);
        
        if (user == null)
        {
            return Unauthorized(new { message = "User not found" });
        }

        return Ok(new 
        { 
            twoFactorEnabled = user.TwoFactorEnabled,
            requiresSetup = !user.TwoFactorEnabled,
            message = user.TwoFactorEnabled 
                ? "Two-factor authentication is enabled" 
                : "Two-factor authentication not yet set up"
        });
    }
}